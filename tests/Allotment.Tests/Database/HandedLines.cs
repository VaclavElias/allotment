using System.Globalization;

namespace Allotment.Tests.Database;

/// <summary>
/// Says what the services hand a person of one pool, as lines of text: the pool with its plots, the planned
/// lines with their parts, the rules, the accounts and the records. A name is said only where the result itself
/// carries it, so a name that is here was handed out, whoever asked; what came as an id alone is "not named".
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
            lines.Add($"  {line.Name}: {line.Kind} of {Said(line.Amount)} {line.Currency}, {(line.PoolId == pool.Id ? "of this pool" : "of another pool")}");
            lines.AddRange(line.Shares.Select(share => $"    {Named(share.Plot)}: {Parts(share.Parts)}, which is {Said(share.Amount)}"));
        }

        lines.Add("Allotment rules:");

        foreach (var rule in await services.GetRequiredService<AllotmentRuleService>().GetPoolRulesAsync(pool.Id, token))
        {
            lines.Add($"  {rule.Kind} from {Named(rule.Pool)} to {Named(rule.Plot)} of {Named(rule.Plot?.Pool)}");
        }

        lines.Add("Rules for records:");

        foreach (var rule in await services.GetRequiredService<RecordRuleService>().GetPoolRulesAsync(pool.Id, token))
        {
            var leadsTo = rule.PlotId is null ? rule.Line?.Name ?? "no line" : $"{Named(rule.Plot)} of {Named(rule.Plot?.Pool)}";

            lines.Add($"  \"{rule.Contains}\" leads to {rule.Explanation}: {leadsTo}");
        }

        lines.Add("Accounts:");

        foreach (var standing in await services.GetRequiredService<BankAccountService>().GetPoolAccountsAsync(pool.Id, token))
        {
            lines.Add($"  {standing.Account.Name} in {standing.Account.Currency}: holds {Said(standing.Balance)}, with {standing.Records} records");
        }

        var records = services.GetRequiredService<RecordService>();

        lines.Add($"Records, of which {await records.GetUnexplainedCountAsync(pool.Id, token)} are counted as unexplained:");

        foreach (var record in await records.GetPoolRecordsAsync(pool.Id, new RecordFilter(), token))
        {
            lines.Add($"  {record.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)} {record.Description} {Said(record.Amount)}: {record.Explanation}{(record.Line is { } line ? $", the line {line.Name}" : "")}");
            lines.AddRange((record.Line?.Shares ?? []).Select(share => $"    of the line, {Named(share.Plot)} of {Named(share.Plot?.Pool)}: {Parts(share.Parts)}"));
            lines.AddRange(record.Shares.Select(share => $"    {Named(share.Plot)} of {Named(share.Plot?.Pool)}: {Parts(share.Parts)}, which is {Said(share.Amount)}"));
        }

        return lines;
    }

    private static string Named(Pool? pool) => pool?.Name ?? "a pool not named";

    private static string Named(Plot? plot) => plot?.Name ?? "a plot not named";

    private static string Parts(decimal parts) => $"{parts.ToString("0.##", CultureInfo.InvariantCulture)} of the parts";

    private static string Said(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Listed(IEnumerable<string> names) => string.Join(", ", names) is { Length: > 0 } listed ? listed : "nothing";
}