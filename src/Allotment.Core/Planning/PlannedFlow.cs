namespace Allotment.Core;

/// <summary>
/// Where the plan says a pool's money goes in the months of a month or of a year: what the Flow tab draws of
/// the plan.
/// </summary>
public static class PlannedFlow
{
    /// <summary>
    /// The flow of the months given, which are those of the period shown as far as the plan covers them, with
    /// the names from the pool's lines and rules.
    /// </summary>
    public static Flow Of(PoolProjection projection, IReadOnlyList<Monthly<ProjectedPool>> months, IReadOnlyList<LineSummary> lines, IReadOnlyList<RuleSummary> rules, Period shown)
    {
        ArgumentNullException.ThrowIfNull(projection);
        ArgumentNullException.ThrowIfNull(months);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(rules);

        return new Flow(ComesIn(projection, months, lines, shown), GoesTo(projection, months, rules), Summary(projection, months, shown));
    }

    // What comes into the pool in the months: each income, which leads to the pool's lines, what other pools
    // give to plots of this one, each leading to its own drawing of the same month or year, and, when the
    // plan allots more than comes in, what is taken from the remainder. An income that was changed from a
    // date is two lines of one name, and one part. The pools the user has no access to are one part with no
    // name, which leads nowhere and says only what arrives (D66).
    private static List<FlowPart> ComesIn(PoolProjection projection, IReadOnlyList<Monthly<ProjectedPool>> months, IReadOnlyList<LineSummary> lines, Period shown)
    {
        var pool = projection.Pool;
        var parts = new List<FlowPart>();

        // The incomes by name: one that was changed from a date is two lines of one name, and one part.
        foreach (var named in months.SelectMany(month => month.Sums.Incomes).GroupBy(fallen => lines.FirstOrDefault(line => line.Id == fallen.LineId)?.Name ?? "Income"))
        {
            parts.Add(new FlowPart($"line-{named.Key}", named.Key, named.Sum(fallen => fallen.Amount), FlowKind.Line, pool.Colour, Destination.ToPool(pool.Id, PoolTab.Lines)));
        }

        // What other pools gave. Those the user has no access to come with no id, and are one part.
        foreach (var given in GivenByOthers(pool, months).GroupBy(allotment => allotment.FromPoolId))
        {
            var from = given.Key is { } fromId ? projection.OtherPools.FirstOrDefault(other => other.Id == fromId) : null;
            Money? taken = from is null || from.Currency == pool.Currency || projection.IsConverted ? null : new Money(given.Sum(allotment => allotment.Taken), from.Currency);

            // The other pool's drawing of the same month or year, in the currency this one is shown in.
            var leadsTo = from is null
                ? null
                : Destination.To(new PoolAddress(from.Id, PoolTab.Flow) { Period = shown, In = projection.IsConverted ? projection.Currency : null });

            parts.Add(new FlowPart($"pool-{from?.Id}", $"From {from?.Name ?? "another pool"}", given.Sum(allotment => allotment.Given), FlowKind.Pool, from?.Colour, leadsTo, taken));
        }

        var income = months.Sum(month => month.Sums.Income);
        var allotted = months.Sum(month => month.Sums.Allotted);

        // The plan allots more than comes in: the rest is taken from what was not allotted before.
        if (allotted > income)
        {
            parts.Add(new FlowPart("remainder", "From what was not allotted", allotted - income, FlowKind.Plain));
        }

        // A part of nothing has no band.
        parts.RemoveAll(part => part.Amount <= 0);

        return parts;
    }

    // Where it goes: each plot of the pool with what it was given, by this pool and by others, the plots of
    // other pools this one gives to, and what no allotment took. A plot leads to its page. The plots of the
    // pools the user has no access to are one part with no name, which says only what leaves (D66).
    private static List<FlowPart> GoesTo(PoolProjection projection, IReadOnlyList<Monthly<ProjectedPool>> months, IReadOnlyList<RuleSummary> rules)
    {
        var pool = projection.Pool;
        var parts = new List<FlowPart>();

        // The pool's own plots, each with what it was given, by this pool and by others.
        foreach (var plot in pool.Plots)
        {
            parts.Add(new FlowPart($"plot-{plot.Id}", plot.Name, months.Sum(month => month.Sums.Of(plot.Id)?.Received ?? 0), FlowKind.Plot, plot.Colour, Destination.ToPlot(plot.Id)));
        }

        // The plots of other pools this one gives to. Those the user does not see come with no id, and are one part.
        foreach (var taken in months.SelectMany(month => month.Sums.Allotments).Where(allotment => allotment.ToPoolId != pool.Id).GroupBy(allotment => allotment.PlotId))
        {
            var rule = taken.Key is { } plotId ? rules.FirstOrDefault(rule => rule.Plot?.Id == plotId) : null;
            var plot = rule?.Plot;
            var to = rule?.To;
            Money? given = to is null || to.Currency == pool.Currency || projection.IsConverted ? null : new Money(taken.Sum(allotment => allotment.Given), to.Currency);

            parts.Add(new FlowPart($"plot-{taken.Key}", plot?.NameIn(pool.Id) ?? "A plot of another pool", taken.Sum(allotment => allotment.Taken), FlowKind.Plot, plot?.Colour, plot is null ? null : Destination.ToPlot(plot.Id), given));
        }

        var income = months.Sum(month => month.Sums.Income);
        var allotted = months.Sum(month => month.Sums.Allotted);

        // What comes in beyond what the allotments take stays in the pool.
        if (income > allotted)
        {
            parts.Add(new FlowPart("remainder", "Not allotted", income - allotted, FlowKind.Plain));
        }

        // A part of nothing has no band.
        parts.RemoveAll(part => part.Amount <= 0);

        return parts;
    }

    // What other pools gave to plots of this one in the months.
    private static IEnumerable<ProjectedAllotment> GivenByOthers(PoolSummary pool, IReadOnlyList<Monthly<ProjectedPool>> months) =>
        months.SelectMany(month => month.Sums.Plots).SelectMany(plot => plot.Allotments).Where(allotment => allotment.FromPoolId != pool.Id);

    // The sums of the months in words. A year that the plan covers in part says which of its months these are.
    private static string Summary(PoolProjection projection, IReadOnlyList<Monthly<ProjectedPool>> months, Period shown)
    {
        if (months.Count == 0) return $"The plan has no month in {shown.Name}.";

        string Text(decimal amount) => new Money(amount, projection.Currency).ToString();

        var income = months.Sum(month => month.Sums.Income);
        var allotted = months.Sum(month => month.Sums.Allotted);
        var fromOthers = GivenByOthers(projection.Pool, months).Sum(allotment => allotment.Given);
        var parts = new List<string> { $"{Text(income)} comes in" };

        if (fromOthers > 0)
        {
            parts.Add($"other pools give {Text(fromOthers)}");
        }

        parts.Add($"the pool allots {Text(allotted)}");

        var last = income >= allotted
            ? $"{Text(income - allotted)} of the {(shown.IsYear ? "year" : "month")} is not allotted"
            : $"{Text(allotted - income)} is taken from what was not allotted";

        var sums = $"{string.Join(", ", parts)} and {last}.";

        if (!shown.IsYear || months.Count == 12) return sums;

        return months.Count == 1 ? $"{months[0].Month.Name} alone: {sums}" : $"{months[0].Month.Name} to {months[^1].Month.Name}: {sums}";
    }
}