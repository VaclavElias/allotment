namespace Allotment.Core;

/// <summary>
/// The map of a pool's plan: what comes in, the pool, the plots its allotments give to and the commitments
/// that go out of them, as boxes in four columns joined by lines, with the records and the record rules of
/// each counted on its box. It says which boxes there are, where each stands and what is connected to what;
/// how a box and a line are drawn is the web project's (D60). What belongs to a pool the user has no access
/// to has no name on it and leads nowhere: the pools that give are one box, "Another pool", and the plots
/// that are given to are one, "A plot of another pool" (D66).
/// </summary>
public sealed record PlanMap(IReadOnlyList<MapBox> Boxes, IReadOnlyList<MapLink> Links)
{
    /// <summary>
    /// How many rows the longest column takes.
    /// </summary>
    public double Rows => Boxes.Count == 0 ? 0 : Boxes.Max(box => box.Row) + 1;

    /// <summary>
    /// The map of a pool, made of what the services give for its Lines, Allotments and Rules tabs. A plot
    /// stands beside its commitments, in the middle of them, and a commitment shared by several plots stands
    /// with the first of them.
    /// </summary>
    public static PlanMap Of(PoolSummary pool, IReadOnlyList<LineSummary> lines, IReadOnlyList<RuleSummary> rules, RecordUses records)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(records);

        var byName = StringComparer.CurrentCultureIgnoreCase;
        var boxes = new Dictionary<string, MapBox>();
        var links = new List<MapLink>();
        var ownRules = rules.Where(rule => rule.TakesFrom(pool.Id)).ToList();

        string LineNote(LineSummary line) => Note(line.Amount.ToString(), records.OfLine(line.Id), records.RulesOfLine(line.Id));

        string LineName(LineSummary line) => line.IsOf(pool.Id) ? line.Name : $"{line.Pool?.Name ?? "Another pool"}: {line.Name}";

        Destination? LineLeadsTo(LineSummary line) => line.Pool is { } of ? Destination.ToPool(of.Id, PoolTab.Lines) : null;

        // The plots: the pool's own by name, then those of other pools its allotments give to or its
        // commitments go out of, by their pool's name and their own.
        var otherPlots = ownRules.Select(rule => rule.Plot)
            .Concat(lines.SelectMany(line => line.Parts).Select(part => part.Plot))
            .OfType<NamedPlot>()
            .Where(plot => plot.PoolId != pool.Id)
            .DistinctBy(plot => plot.Id)
            .OrderBy(plot => plot.PoolName, byName)
            .ThenBy(plot => plot.Name, byName);
        List<NamedPlot> plots = [.. pool.Plots.OrderBy(plot => plot.Name, byName).ThenBy(plot => plot.Id).Select(plot => plot.Named), .. otherPlots];
        var placeOfPlot = plots.Select((plot, index) => (plot.Id, index)).ToDictionary(placed => placed.Id, placed => placed.index);

        // A commitment stands with the first of its plots, and one with no plot the user sees after them all.
        var commitments = lines.Where(line => line.Kind == PlannedLineKind.Commitment).ToList();
        var commitmentsOfPlot = commitments
            .Where(line => line.Parts.Any(part => placeOfPlot.ContainsKey(part.PlotId)))
            .ToLookup(line => line.Parts.Where(part => placeOfPlot.ContainsKey(part.PlotId)).Min(part => placeOfPlot[part.PlotId]));
        var row = 0;

        foreach (var plot in plots)
        {
            var paid = commitmentsOfPlot[placeOfPlot[plot.Id]].ToList();
            var gives = Gives([.. rules.Where(rule => rule.Plot?.Id == plot.Id)]);
            var middle = row + ((Math.Max(paid.Count, 1) - 1) / 2d);

            boxes[PlotKey(plot.Id)] = new MapBox(PlotKey(plot.Id), plot.NameIn(pool.Id), Note(gives, records.OfPlot(plot.Id), records.RulesOfPlot(plot.Id)), MapColumn.Plot, middle, plot.Colour, Destination.ToPlot(plot.Id));

            foreach (var line in paid)
            {
                boxes[LineKey(line.Id)] = new MapBox(LineKey(line.Id), LineName(line), LineNote(line), MapColumn.Commitment, row, LeadsTo: LineLeadsTo(line));
                row++;
            }

            row += paid.Count == 0 ? 1 : 0;
        }

        // What the pool allots to plots of pools the user has no access to: one box, under the plots.
        if (ownRules.FindAll(rule => rule.Plot is null) is { Count: > 0 } givenElsewhere)
        {
            boxes[PlotKey(null)] = new MapBox(PlotKey(null), "A plot of another pool", Gives(givenElsewhere), MapColumn.Plot, row);
            links.Add(new MapLink(PoolKey(pool.Id), PlotKey(null), null));
            row++;
        }

        foreach (var line in commitments.Where(line => !boxes.ContainsKey(LineKey(line.Id))))
        {
            var where = line.HasPartElsewhere ? "out of a plot of another pool" : "out of no plot";

            boxes[LineKey(line.Id)] = new MapBox(LineKey(line.Id), LineName(line), Note($"{line.Amount}, {where}", records.OfLine(line.Id), records.RulesOfLine(line.Id)), MapColumn.Commitment, row, LeadsTo: LineLeadsTo(line));
            row++;
        }

        foreach (var line in commitments)
        {
            links.AddRange(line.Parts.Where(part => placeOfPlot.ContainsKey(part.PlotId)).Select(part => new MapLink(PlotKey(part.PlotId), LineKey(line.Id), plots[placeOfPlot[part.PlotId]].Colour)));
        }

        // What comes in, by name, with the pool in the middle of it and under the pool the other pools whose
        // allotments give to its plots.
        var incomes = lines.Where(line => line.Kind == PlannedLineKind.Income && line.IsOf(pool.Id)).ToList();
        var poolRow = (Math.Max(incomes.Count, 1) - 1) / 2d;

        boxes[PoolKey(pool.Id)] = new MapBox(PoolKey(pool.Id), pool.Name, ownRules.Count == 0 ? "No allotments yet" : Plural.Of(ownRules.Count, "allotment", "allotments"), MapColumn.Pool, poolRow, pool.Colour, Destination.ToPool(pool.Id, PoolTab.Allotments));

        for (var index = 0; index < incomes.Count; index++)
        {
            var line = incomes[index];

            boxes[LineKey(line.Id)] = new MapBox(LineKey(line.Id), line.Name, LineNote(line), MapColumn.Income, index, LeadsTo: Destination.ToPool(pool.Id, PoolTab.Lines));
            links.Add(new MapLink(LineKey(line.Id), PoolKey(pool.Id), pool.Colour));
        }

        // The pools the user has no access to are one group, with no id, and one box.
        var givers = rules.Where(rule => !rule.TakesFrom(pool.Id)).GroupBy(rule => rule.From?.Id).OrderBy(giver => giver.First().From?.Name ?? "Another pool", byName).ToList();

        for (var index = 0; index < givers.Count; index++)
        {
            var giver = givers[index];
            var from = giver.First().From;
            var note = $"Gives to {Plural.Of(giver.Select(rule => rule.Plot?.Id).Distinct().Count(), "plot", "plots")} here";

            boxes[PoolKey(giver.Key)] = new MapBox(PoolKey(giver.Key), from?.Name ?? "Another pool", note, MapColumn.Pool, poolRow + index + 1, from?.Colour, from is null ? null : Destination.ToPool(from.Id, PoolTab.Map));
        }

        foreach (var gift in rules.Select(rule => (From: rule.From?.Id, Plot: rule.Plot?.Id)).Distinct())
        {
            if (gift.Plot is not { } plotId || !placeOfPlot.TryGetValue(plotId, out var place)) continue;

            links.Add(new MapLink(PoolKey(gift.From), PlotKey(plotId), plots[place].Colour));
        }

        return new PlanMap(boxes.Values.ToList(), links);
    }

    /// <summary>
    /// The box with this key as the one that is pressed, with what is connected to it; null for no key and
    /// for a box the map has not, so that a box stays pressed only where the map still has it.
    /// </summary>
    public MapPick? Pick(string? key)
    {
        if (key is null || !Boxes.Any(box => box.Key == key)) return null;

        return new MapPick(key, Reached(key, link => link.To, link => link.From), Reached(key, link => link.From, link => link.To));
    }

    /// <summary>
    /// The key of a pool's box. With no id, that of the one box that stands for the pools the user has no
    /// access to.
    /// </summary>
    public static string PoolKey(int? poolId) => $"pool-{poolId}";

    /// <summary>
    /// The key of a plot's box, and with no id that of the one box of the plots the user has no access to.
    /// </summary>
    public static string PlotKey(int? plotId) => $"plot-{plotId}";

    public static string LineKey(int lineId) => $"line-{lineId}";

    // The boxes that are reached from one by following the lines one way, the box itself among them.
    private HashSet<string> Reached(string start, Func<MapLink, string> near, Func<MapLink, string> far)
    {
        HashSet<string> reached = [start];
        var grew = true;

        while (grew)
        {
            grew = false;

            foreach (var link in Links)
            {
                if (reached.Contains(near(link)) && reached.Add(far(link)))
                {
                    grew = true;
                }
            }
        }

        return reached;
    }

    // What a plot is given by: its one rule in a few words, or how many it has.
    private static string Gives(List<RuleSummary> given) => given.Count switch
    {
        0 => "No allotment",
        1 => RuleText.Short(given[0]),
        _ => Plural.Of(given.Count, "allotment", "allotments")
    };

    // What stands under a name: what the thing is, then its records and its record rules where it has any.
    private static string Note(string what, int records, int recordRules)
    {
        List<string> parts = [what];

        if (records > 0)
        {
            parts.Add(Plural.Of(records, "record", "records"));
        }

        if (recordRules > 0)
        {
            parts.Add(Plural.Of(recordRules, "rule", "rules"));
        }

        return string.Join(" \u00B7 ", parts);
    }
}