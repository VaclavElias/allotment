using System.Globalization;

namespace Allotment.Tests.Database;

/// <summary>
/// Says what the services hand a person of one pool, as lines of text: the pool with its plots, the planned
/// lines with their parts, the rules, the accounts and the records. A name is said only where the result itself
/// carries it, so a name that is here was handed out, whoever asked; what came as an id alone is "not named",
/// and so is what a read model says is in a pool the person has no access to.
/// </summary>
public static class HandedLines
{
    public static async Task<List<string>> OfAsync(IServiceProvider services, Pool pool, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(pool);

        var pools = services.GetRequiredService<PoolService>();
        var seen = await pools.GetPoolsAsync(token);
        var handed = await pools.GetAsync(pool.Id, token);

        List<string> lines =
        [
            $"Asked of {pool.Name}, by somebody who is handed {Listed(seen.Select(one => $"{one.Name} as its {one.Role}"))}",
            handed is null
                ? "The pool: not handed"
                : $"The pool: {handed.Name} in {handed.Currency} as its {handed.Role}, with the plots {Listed(handed.Plots.Select(plot => plot.Name))}",
            "Planned lines:"
        ];

        foreach (var line in await services.GetRequiredService<PlannedLineService>().GetPoolLinesAsync(pool.Id, token))
        {
            var where = line.Pool is null ? "of a pool not named" : line.IsOf(pool.Id) ? "of this pool" : "of another pool";

            lines.Add($"  {line.Name}: {line.Kind} of {Said(line.Amount.Amount)} {line.Amount.Currency}, {where}");
            lines.AddRange(line.Parts.Select(part => $"    {part.Plot.Name}: {Parts(part.Parts)}, which is {Said(part.Amount)}"));

            if (line.HasPartElsewhere)
            {
                lines.Add($"    {Elsewhere}");
            }
        }

        lines.Add("Allotment rules:");

        foreach (var rule in await services.GetRequiredService<AllotmentRuleService>().GetPoolRulesAsync(pool.Id, token))
        {
            lines.Add($"  {rule.Formula?.Kind.ToString() ?? "No formula"} from {Named(rule.From)} to {rule.Plot?.Name ?? "a plot not named"} of {Named(rule.To)}");
        }

        lines.Add("Rules for records:");

        foreach (var rule in (await services.GetRequiredService<RecordRuleService>().GetPoolRulesAsync(pool.Id, token)).Rules)
        {
            var leadsTo = rule.Explanation == RecordExplanation.Plots
                ? rule.IsElsewhere ? Elsewhere : Named(rule.Plot)
                : rule.Line?.Name ?? "no line";

            lines.Add($"  \"{rule.Contains}\" leads to {rule.Explanation}: {leadsTo}, and explains {rule.Records} of the records");
        }

        lines.Add("Accounts:");

        foreach (var account in await services.GetRequiredService<BankAccountService>().GetPoolAccountsAsync(pool.Id, token))
        {
            lines.Add($"  {account.Name} in {account.Currency}: holds {Said(account.Balance)}, with {account.Records} records");
        }

        var records = services.GetRequiredService<RecordQueries>();

        lines.Add($"Records, of which {await records.GetUnexplainedCountAsync(pool.Id, token)} are counted as unexplained:");

        foreach (var record in await records.GetPoolRecordsAsync(pool.Id, new RecordFilter(), token))
        {
            lines.Add($"  {record.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} {record.Description} {Said(record.Amount)}: {record.Explanation}{(record.Line is { } line ? $", the line {line.Name}" : "")}");
            lines.AddRange((record.Line?.Plots ?? []).Select(plot => $"    of the line, {Named(plot)}"));

            if (record.Line is { HasPlotElsewhere: true })
            {
                lines.Add($"    of the line, {Elsewhere}");
            }

            lines.AddRange(record.Shares.Select(share => $"    {Named(share.Plot)}: {Parts(share.Parts)}, which is {Said(share.Amount)}"));

            if (record.HasPartElsewhere)
            {
                lines.Add($"    {Elsewhere}");
            }
        }

        return lines;
    }

    // What a read model says of a plot of a pool the person has no access to: that it is there, and no more.
    private const string Elsewhere = "a plot of another pool, not named";

    private static string Named(NamedPlot? plot) => plot is null ? "a plot not named" : $"{plot.Name} of {plot.PoolName}";

    private static string Named(NamedPool? pool) => pool?.Name ?? "a pool not named";

    private static string Parts(decimal parts) => $"{parts.ToString("0.##", CultureInfo.InvariantCulture)} of the parts";

    private static string Said(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Listed(IEnumerable<string> names) => string.Join(", ", names) is { Length: > 0 } listed ? listed : "nothing";
}