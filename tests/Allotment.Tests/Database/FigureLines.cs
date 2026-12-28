using System.Globalization;

namespace Allotment.Tests.Database;

/// <summary>
/// Says a result of the sums as lines of text, with the household's names in the place of ids, so that it can
/// be compared with what is written down (<see cref="FiguresFile"/>). Every figure of a result is said as it
/// is handed out, in the order it is handed out in, and nothing is worked out here.
/// </summary>
public sealed class FigureLines(Household household)
{
    public IEnumerable<string> Of(PoolProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);

        yield return $"The months of {projection.Pool.Name} in {projection.Currency}{Missing(projection.MissingRate)}";

        foreach (var month in projection.Months)
        {
            var pool = month.Sums;

            yield return $"{month.Month}: income {Said(pool.Income)}, allotted {Said(pool.Allotted)}, remainder {Said(pool.Remainder)}";

            foreach (var income in pool.Incomes)
            {
                yield return $"  in {household.LineName(income.LineId)} on {Said(income.Date)}: {Said(income.Amount)}";
            }

            foreach (var allotment in pool.Allotments)
            {
                yield return $"  {Said(allotment)}";
            }

            foreach (var line in pool.Plots.SelectMany(plot => Of(plot, $"  {household.PlotName(plot.PlotId)}", "    ")))
            {
                yield return line;
            }
        }
    }

    public IEnumerable<string> Of(PlotProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);

        yield return $"The months of the plot {projection.Plot.Name}{Missing(projection.MissingRate)}";

        foreach (var line in projection.Months.SelectMany(month => Of(month.Sums, month.Month.ToString(), "  ")))
        {
            yield return line;
        }
    }

    public IEnumerable<string> Of(OverviewProjection overview)
    {
        ArgumentNullException.ThrowIfNull(overview);

        yield return $"All pools together in {overview.Currency}{Missing(overview.MissingRate)}";

        foreach (var month in overview.Months)
        {
            yield return $"{month.Month}: {Said(month.Sums)}";
        }

        foreach (var pool in overview.Pools)
        {
            yield return $"{pool.Pool.Name} in its first month: {Said(pool.Own)}; in {overview.Currency}: {Said(pool.InSummary)}";

            foreach (var month in pool.Months)
            {
                yield return $"  {month.Month}: {Said(month.Sums)}";
            }
        }
    }

    public IEnumerable<string> Of(PoolStanding standing, Pool pool)
    {
        ArgumentNullException.ThrowIfNull(standing);
        ArgumentNullException.ThrowIfNull(pool);

        yield return $"At the start of {standing.Month} {pool.Name} has {Said(standing.Remainder)} unallotted{Missing(standing.MissingRate)}";

        foreach (var (plotId, balance) in standing.Balances.OrderBy(balance => balance.Key))
        {
            yield return $"  {household.PlotName(plotId)} holds {Said(balance)}";
        }
    }

    public static IEnumerable<string> Of(PoolHeld held, Pool pool, IEnumerable<BankAccountSummary> accounts)
    {
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(accounts);

        yield return $"On {Said(held.Day)} the {held.BankAccounts} accounts of {pool.Name} hold {Said(held.Total)} {held.Currency}, converted from {Listed(held.ConvertedCurrencies)}{Missing(held.MissingRate)}";

        foreach (var account in accounts)
        {
            yield return $"  {account.Name} holds {Said(account.Balance)} {account.Currency}, with {account.Records} records, the last on {Said(account.LastDate)}";
        }
    }

    public IEnumerable<string> Of(PoolRecorded recorded, Pool pool)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        ArgumentNullException.ThrowIfNull(pool);

        yield return $"What the records of {pool.Name} say in {recorded.Currency}, converted from {Listed(recorded.ConvertedCurrencies)}{Missing(recorded.MissingRate)}";
        yield return $"It has records from {Said(recorded.First)} to {Said(recorded.Last)}, and names the incomes {Listed(recorded.LineNames.Values.Order(StringComparer.Ordinal))} and the plots {Listed(recorded.Plots.Select(plot => plot.Name))}";

        foreach (var line in recorded.Months.SelectMany(month => Of(month.Month.ToString(), month.Sums)).Concat(Of("All of them", recorded.Sums)))
        {
            yield return line;
        }
    }

    public IEnumerable<string> Of(PlotRecorded recorded, Plot plot)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        ArgumentNullException.ThrowIfNull(plot);

        yield return $"What the records say of the plot {plot.Name} in {recorded.Currency}, with records from {Said(recorded.First)} to {Said(recorded.Last)}{Missing(recorded.MissingRate)}";

        foreach (var month in recorded.Months)
        {
            yield return $"{month.Month}: other than its lines {Said(month.Sums.Other)}";

            foreach (var line in month.Sums.Lines)
            {
                yield return $"  {household.LineName(line.Id)}: {Said(line.Amount)}";
            }
        }
    }

    public IEnumerable<string> Of(PoolComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(comparison);

        yield return $"Planned and real of {comparison.Pool.Name} for {comparison.Year} in {comparison.Currency}, looked at in {comparison.Now}{Missing(comparison.MissingRate)}";
        yield return $"It names the incomes {Listed(comparison.IncomeNames.Values.Order(StringComparer.Ordinal))}";

        var sums = comparison.Months.SelectMany(month => Of(month.Month.ToString(), month.Sums))
            .Concat(Of("So far", comparison.SoFar))
            .Concat(Of("So far, of the months with a plan", comparison.PlannedSoFar));

        foreach (var line in sums)
        {
            yield return line;
        }
    }

    public IEnumerable<string> Of(PlotComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(comparison);

        yield return $"Planned and real of the plot {comparison.Plot.Name} for {comparison.Year} in {comparison.Currency}, looked at in {comparison.Now}, with records from {Said(comparison.First)} to {Said(comparison.Last)}{Missing(comparison.MissingRate)}";
        yield return $"It names the lines {Listed(comparison.LineNames.Values.Order(StringComparer.Ordinal))}";

        var sums = comparison.Months.SelectMany(month => Of(month.Month.ToString(), month.Sums))
            .Concat(Of("So far", comparison.SoFar))
            .Concat(Of("So far, of the months with a plan", comparison.PlannedSoFar));

        foreach (var line in sums)
        {
            yield return line;
        }
    }

    private IEnumerable<string> Of(ProjectedPlot plot, string title, string indent)
    {
        yield return $"{title}: received {Said(plot.Received)}, spent {Said(plot.Spent)}, holds {Said(plot.Balance)}";

        foreach (var allotment in plot.Allotments)
        {
            yield return $"{indent}{Said(allotment)}";
        }

        foreach (var commitment in plot.Commitments)
        {
            yield return $"{indent}out {household.LineName(commitment.LineId)} on {Said(commitment.Date)}: {Said(commitment.Amount)}";
        }
    }

    private IEnumerable<string> Of(string title, RecordedSums sums)
    {
        yield return $"{title}: came in {Said(sums.CameIn)}, went out {Said(sums.WentOut)}, moved {Said(sums.Moved)}, change {Said(sums.Change)}, with {sums.Records} records, {sums.Unexplained} of them unexplained";
        yield return $"  other income {Said(sums.OtherIncome)}, no plot {Said(sums.NoPlot)}, unexplained in {Said(sums.UnexplainedIn)} and out {Said(sums.UnexplainedOut)}, transferred in {Said(sums.TransferredIn)} and out {Said(sums.TransferredOut)}";

        foreach (var income in sums.Incomes)
        {
            yield return $"  in {household.LineName(income.Id)}: {Said(income.Amount)}";
        }

        foreach (var plot in sums.Plots)
        {
            yield return $"  {household.PlotName(plot.Id)}: {Said(plot.Amount)}";
        }
    }

    private IEnumerable<string> Of(string title, ComparedSums sums)
    {
        yield return $"{title}: came in {Said(sums.CameIn)}, went out {Said(sums.WentOut)}, left {Said(sums.Left)}";
        yield return $"  other income {Said(sums.OtherIncome)}, elsewhere {Said(sums.Elsewhere)}, unexplained {Said(sums.Unexplained)}, moved {Said(sums.Moved)}";

        foreach (var income in sums.Incomes)
        {
            yield return $"  in {household.LineName(income.Id)}: {Said(income.Amount)}";
        }

        foreach (var plot in sums.Plots)
        {
            yield return $"  {household.PlotName(plot.Id)}: {Said(plot.Amount)}";
        }
    }

    private IEnumerable<string> Of(string title, ComparedPlotSums sums)
    {
        yield return $"{title}: went out {Said(sums.WentOut)}, other than its lines {Said(sums.Other)}";

        foreach (var line in sums.Lines)
        {
            yield return $"  {household.LineName(line.Id)}: {Said(line.Amount)}";
        }
    }

    // The rule's name is the household's, for whoever reads the file. What was handed is the amounts and the
    // ends: an end that somebody has no access to is not handed, and the line says so.
    private string Said(ProjectedAllotment allotment) =>
        $"{household.RuleName(allotment.RuleId)}: taken {Said(allotment.Taken)}, given {Said(allotment.Given)}{(allotment.FromPoolId is null ? ", its pool not handed" : "")}{(allotment.PlotId is null ? ", its plot not handed" : "")}";

    private static string Said(OverviewSums? sums) =>
        sums is null
            ? "no sums"
            : $"income {Said(sums.Income)}, allotted {Said(sums.Allotted)}, spent {Said(sums.Spent)}, remainder {Said(sums.Remainder)}, in plots {Said(sums.InPlots)}";

    private static string Said(ComparedAmount amount) => $"{(amount.Planned is { } planned ? Said(planned) : "nothing")} planned and {Said(amount.Real)} real";

    private static string Said(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Said(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Said(DateOnly? date) => date is { } day ? Said(day) : "no day";

    private static string Said(Month? month) => month?.ToString() ?? "no month";

    private static string Listed(IEnumerable<string> names) => string.Join(", ", names) is { Length: > 0 } listed ? listed : "nothing";

    private static string Missing(string? currency) => currency is null ? "" : $": no sums, the rate of {currency} is missing";
}