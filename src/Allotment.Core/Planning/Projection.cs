namespace Allotment.Core;

/// <summary>
/// The plan run forward, month by month. In each month the incomes come into their pools, the rules give the
/// plots their part out of the pools' remainders, the commitments go out of the plots, and what a plot holds
/// and what a pool has left are carried into the next month. It is pure: the same plan gives the same months.
/// </summary>
public static class Projection
{
    /// <summary>
    /// The months the plan asks for, each with the pools that have started by then and their plots.
    /// </summary>
    public static IReadOnlyList<ProjectedMonth> Run(Plan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentOutOfRangeException.ThrowIfNegative(plan.Months, nameof(plan));

        if (plan.Months == 0) return [];

        return new Ledger(plan).Run();
    }

    // The state of one run: what every pool and plot holds, carried from month to month.
    private sealed class Ledger
    {
        private readonly Plan _plan;
        private readonly List<PoolState> _pools;
        private readonly Dictionary<int, PoolState> _poolsById;
        private readonly List<PlotState> _plots;
        private readonly Dictionary<int, PlotState> _plotsById;
        private readonly List<PlanLine> _incomes;
        private readonly List<Commitment> _commitments;
        private readonly List<PlanRule> _rules;

        internal Ledger(Plan plan)
        {
            _plan = plan;
            _pools = [.. plan.Pools.Select(pool => new PoolState(pool))];
            _poolsById = _pools.ToDictionary(pool => pool.Pool.Id);
            _plots = [.. plan.Plots.Where(plot => _poolsById.ContainsKey(plot.PoolId)).Select(plot => new PlotState(plot, _poolsById[plot.PoolId]))];
            _plotsById = _plots.ToDictionary(plot => plot.Plot.Id);
            _incomes = [.. plan.Lines.Where(line => line.Kind == PlannedLineKind.Income && _poolsById.ContainsKey(line.PoolId))];

            _commitments = [.. plan.Lines
                .Where(line => line.Kind == PlannedLineKind.Commitment && line.Shares.Count > 0)
                .Select(line => new Commitment(line, plan.Rates))];

            foreach (var share in _commitments.SelectMany(commitment => commitment.Line.Shares))
            {
                if (_plotsById.TryGetValue(share.PlotId, out var plot) && plot.Currency != share.Currency)
                {
                    throw new ArgumentException($"A share of plot {share.PlotId} says {share.Currency}, and the plot's pool is in {plot.Currency}. A share comes with the currency of its plot's pool.", nameof(plan));
                }
            }

            _rules = [.. plan.Rules
                .Where(rule => _poolsById.ContainsKey(rule.PoolId) && _plotsById.ContainsKey(rule.PlotId))
                .OrderBy(rule => rule.Position)
                .ThenBy(rule => rule.Id)];
        }

        internal IReadOnlyList<ProjectedMonth> Run()
        {
            var months = new List<ProjectedMonth>(_plan.Months);
            var last = _plan.FirstMonth.AddMonths(_plan.Months - 1);
            var month = _plan.FirstMonth;

            // The months before the first one asked for are worked out too: they give the balances it starts from.
            if (_pools.Count > 0 && _pools.Min(pool => pool.Pool.StartsOn) is var earliest && earliest < month)
            {
                month = earliest;
            }

            for (; month <= last; month = month.AddMonths(1))
            {
                Open(month);
                TakeIncomes(month);
                ApplyRules(month);
                PayCommitments(month);

                if (month >= _plan.FirstMonth)
                {
                    months.Add(Result(month));
                }
            }

            return months;
        }

        // Starts the pools and plots whose first month this is, and clears what the month before listed.
        private void Open(Month month)
        {
            foreach (var pool in _pools)
            {
                if (!pool.IsOpen && month >= pool.Pool.StartsOn)
                {
                    pool.IsOpen = true;
                    pool.Remainder = pool.Pool.OpeningRemainder;
                }

                pool.Income = 0;
                pool.Incomes = [];
                pool.Allotments = [];
            }

            foreach (var plot in _plots)
            {
                if (!plot.IsOpen && month >= plot.StartsOn)
                {
                    plot.IsOpen = true;
                    plot.Balance = plot.Plot.OpeningBalance;
                }

                plot.Allotments = [];
                plot.Commitments = [];
            }
        }

        private void TakeIncomes(Month month)
        {
            foreach (var line in _incomes)
            {
                var pool = _poolsById[line.PoolId];

                if (!pool.IsOpen || line.Schedule.DateIn(month) is not { } date) continue;

                var amount = _plan.Rates.Convert(line.Amount.Amount, line.Amount.Currency, pool.Pool.Currency);
                pool.Income += amount;
                pool.Remainder += amount;
                pool.Incomes.Add(new ProjectedLine(line.Id, date, amount));
            }
        }

        private void ApplyRules(Month month)
        {
            foreach (var rule in _rules)
            {
                var pool = _poolsById[rule.PoolId];
                var plot = _plotsById[rule.PlotId];

                if (!pool.IsOpen || !plot.IsOpen || month < rule.From || (rule.Until is { } until && month > until)) continue;

                var (taken, given) = AmountsOf(rule, pool, plot, month);

                if (taken == 0 && given == 0) continue;

                pool.Remainder -= taken;
                plot.Balance += given;

                var allotment = new ProjectedAllotment(rule.Id, pool.Pool.Id, plot.Plot.Id, plot.Pool.Pool.Id, taken, given);
                pool.Allotments.Add(allotment);
                plot.Allotments.Add(allotment);
            }
        }

        // What the rule takes from its pool and what it gives its plot, each in its own pool's currency.
        private (decimal Taken, decimal Given) AmountsOf(PlanRule rule, PoolState pool, PlotState plot, Month month)
        {
            var from = pool.Pool.Currency;
            var to = plot.Currency;

            switch (rule.Kind)
            {
                case AllotmentRuleKind.Fixed when rule.Amount is { } amount:
                    return (_plan.Rates.Convert(amount.Amount, amount.Currency, from), _plan.Rates.Convert(amount.Amount, amount.Currency, to));

                case AllotmentRuleKind.Percentage when rule.Percentage is { } percentage:
                    var part = Currencies.Round(pool.Income * percentage / 100, from);

                    return (part, _plan.Rates.Convert(part, from, to));

                case AllotmentRuleKind.Needs:
                    var need = NeedOf(plot, rule, month);

                    return (_plan.Rates.Convert(need, to, from), need);

                case AllotmentRuleKind.Target:
                    var step = TargetStepOf(plot, month);

                    return (_plan.Rates.Convert(step, to, from), step);

                // A fixed rule with no amount and a percentage rule with no percentage give nothing.
                default:
                    return (0, 0);
            }
        }

        // What the plot's commitments need this month: each time a commitment falls is put by in equal steps
        // over the months of its interval that end with it, and one that falls once over the months from the
        // rule's start to its own. The steps are of the plot's part in the plot's own currency, so they add
        // up to what goes out of it.
        private decimal NeedOf(PlotState plot, PlanRule rule, Month month)
        {
            var need = 0m;

            foreach (var commitment in _commitments.Where(commitment => commitment.GoesOutOf(plot.Plot.Id)))
            {
                var schedule = commitment.Line.Schedule;

                if (schedule.NextFrom(month) is not { } next) continue;

                var falls = Month.Of(next);

                // What falls before its line's pool starts is not paid (PayCommitments), so nothing is put by for it.
                if (_poolsById.TryGetValue(commitment.Line.PoolId, out var pool) && falls < pool.Pool.StartsOn) continue;

                var start = rule.From > plot.StartsOn ? rule.From : plot.StartsOn;
                var steps = schedule.IsOnce ? start.MonthsUntil(falls) + 1 : schedule.IntervalMonths;
                var step = steps - month.MonthsUntil(falls);

                // Before the first step, the commitment is too far ahead to put anything by yet.
                if (step < 1) continue;

                need += Shares.Step(commitment.PartOf(plot.Plot.Id), step, steps, plot.Currency);
            }

            return need;
        }

        // The gap to the target divided by the months left, this one included; all of it once the month has passed.
        private static decimal TargetStepOf(PlotState plot, Month month)
        {
            if (plot.Plot.Target is not { } target || plot.Plot.TargetMonth is not { } targetMonth) return 0;

            var gap = target - plot.Balance;

            if (gap <= 0) return 0;

            var monthsLeft = Math.Max(1, month.MonthsUntil(targetMonth) + 1);

            return Currencies.Round(gap / monthsLeft, plot.Currency);
        }

        private void PayCommitments(Month month)
        {
            foreach (var commitment in _commitments)
            {
                var line = commitment.Line;

                // A line of a pool the plan holds waits for that pool to start; one of a pool it does not hold falls as it says.
                if (_poolsById.TryGetValue(line.PoolId, out var pool) && !pool.IsOpen) continue;

                if (line.Schedule.DateIn(month) is not { } date) continue;

                foreach (var part in commitment.Parts)
                {
                    if (!_plotsById.TryGetValue(part.Id, out var plot) || !plot.IsOpen) continue;

                    plot.Balance -= part.Amount.Amount;
                    plot.Commitments.Add(new ProjectedLine(line.Id, date, part.Amount.Amount));
                }
            }
        }

        private ProjectedMonth Result(Month month) =>
            new(month, [.. _pools.Where(pool => pool.IsOpen).Select(pool => new ProjectedPool(
                pool.Pool.Id,
                pool.Income,
                pool.Allotments.Sum(allotment => allotment.Taken),
                pool.Remainder,
                pool.Incomes,
                pool.Allotments,
                [.. _plots.Where(plot => plot.IsOpen && plot.Pool == pool).Select(plot => new ProjectedPlot(
                    plot.Plot.Id,
                    plot.Allotments.Sum(allotment => allotment.Given),
                    plot.Commitments.Sum(commitment => commitment.Amount),
                    plot.Balance,
                    plot.Allotments,
                    plot.Commitments))]))]);
    }

    private sealed class PoolState
    {
        internal PoolState(PlanPool pool)
        {
            Pool = pool;
        }

        internal PlanPool Pool { get; }

        internal bool IsOpen { get; set; }

        internal decimal Remainder { get; set; }

        internal decimal Income { get; set; }

        internal List<ProjectedLine> Incomes { get; set; } = [];

        internal List<ProjectedAllotment> Allotments { get; set; } = [];
    }

    private sealed class PlotState
    {
        internal PlotState(PlanPlot plot, PoolState pool)
        {
            Plot = plot;
            Pool = pool;
            StartsOn = plot.StartsOn > pool.Pool.StartsOn ? plot.StartsOn : pool.Pool.StartsOn;
        }

        internal PlanPlot Plot { get; }

        internal PoolState Pool { get; }

        /// <summary>
        /// The plot's first month, which is never before its pool's.
        /// </summary>
        internal Month StartsOn { get; }

        /// <summary>
        /// The currency of the plot's pool, which what the plot holds is in.
        /// </summary>
        internal string Currency => Pool.Pool.Currency;

        internal bool IsOpen { get; set; }

        internal decimal Balance { get; set; }

        internal List<ProjectedAllotment> Allotments { get; set; } = [];

        internal List<ProjectedLine> Commitments { get; set; } = [];
    }

    // A commitment with what each of its plots takes of it, in the plot's own currency (Shares.Split). The
    // parts are worked out when the commitment is first paid or put by for, so one that never falls in the
    // months of a run asks for no rate.
    private sealed class Commitment
    {
        private readonly ExchangeRates _rates;

        internal Commitment(PlanLine line, ExchangeRates rates)
        {
            Line = line;
            _rates = rates;
        }

        internal PlanLine Line { get; }

        internal IReadOnlyList<ById<Money>> Parts => field ??= Shares.Split(Line.Amount, Line.Shares, _rates);

        internal bool GoesOutOf(int plotId) => Line.Shares.Any(share => share.PlotId == plotId);

        internal decimal PartOf(int plotId) => Parts.Single(part => part.Id == plotId).Amount.Amount;
    }
}