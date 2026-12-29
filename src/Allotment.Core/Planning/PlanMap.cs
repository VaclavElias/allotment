namespace Allotment.Core;

/// <summary>
/// The map of a pool's plan: what comes in, the pool, the plots its allotments give to and the commitments
/// that go out of them, as boxes in four columns joined by lines, with the records and the record rules of
/// each counted on its box. It says which boxes there are, where each stands and what is connected to what;
/// how a box and a line are drawn is the web project's (D60). What belongs to a pool the user has no access
/// to has no name on it and leads nowhere: the pools that give are one box, "Another pool", and the plots
/// that are given to are one, "A plot of another pool" (D66). A line says only that two boxes are connected:
/// it has no amount and no width, which the Flow tab's bands have. What a planned line comes to, and what a
/// rule that gives an amount each month gives, stands in the note of its box.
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
    /// with the first of them. Told what is wrong, a plot that goes below nothing in a month ahead says so on
    /// its box and a commitment that was paid more than its plan says that; a plot that nothing is allotted
    /// to says so whatever is told.
    /// </summary>
    public static PlanMap Of(PoolSummary pool, IReadOnlyList<LineSummary> lines, IReadOnlyList<RuleSummary> rules, RecordUses records, MapConcerns? concerns = null)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(records);

        return new Builder(pool, lines, rules, records, concerns ?? MapConcerns.None).Build();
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

    /// <summary>
    /// The key of the box of a planned line, an income or a commitment.
    /// </summary>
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

    // Makes one map, a column at a time: the plots with their commitments beside them and what stands under
    // them, then what comes in with the pool in the middle of it, and the pools that give. The boxes keep the
    // order they are placed in.
    private sealed class Builder
    {
        private readonly PoolSummary _pool;
        private readonly IReadOnlyList<LineSummary> _lines;
        private readonly IReadOnlyList<RuleSummary> _rules;
        private readonly RecordUses _records;
        private readonly MapConcerns _concerns;
        private readonly StringComparer _byName = StringComparer.CurrentCultureIgnoreCase;
        private readonly Dictionary<string, MapBox> _boxes = [];
        private readonly List<MapLink> _links = [];
        private readonly List<RuleSummary> _ownRules;
        private readonly List<LineSummary> _commitments;
        private readonly List<NamedPlot> _plots;
        private readonly Dictionary<int, int> _placeOfPlot;

        // The row the next box of the plots and of the commitments takes.
        private int _row;

        internal Builder(PoolSummary pool, IReadOnlyList<LineSummary> lines, IReadOnlyList<RuleSummary> rules, RecordUses records, MapConcerns concerns)
        {
            _concerns = concerns;
            _pool = pool;
            _lines = lines;
            _rules = rules;
            _records = records;
            _ownRules = rules.Where(rule => rule.TakesFrom(pool.Id)).ToList();
            _commitments = lines.Where(line => line.Kind == PlannedLineKind.Commitment).ToList();
            _plots = Plots();
            _placeOfPlot = _plots.Select((plot, index) => (plot.Id, index)).ToDictionary(placed => placed.Id, placed => placed.index);
        }

        internal PlanMap Build()
        {
            PlacePlots();
            PlaceGivenElsewhere();
            PlaceOtherCommitments();
            LinkCommitments();

            var poolRow = PlaceWhatComesIn();

            PlaceGivers(poolRow);
            LinkGifts();

            return new PlanMap(_boxes.Values.ToList(), _links);
        }

        // The plots: the pool's own by name, then those of other pools its allotments give to or its
        // commitments go out of, by their pool's name and their own.
        private List<NamedPlot> Plots()
        {
            var otherPlots = _ownRules.Select(rule => rule.Plot)
                .Concat(_lines.SelectMany(line => line.Parts).Select(part => part.Plot))
                .OfType<NamedPlot>()
                .Where(plot => plot.PoolId != _pool.Id)
                .DistinctBy(plot => plot.Id)
                .OrderBy(plot => plot.PoolName, _byName)
                .ThenBy(plot => plot.Name, _byName);

            return [.. _pool.Plots.OrderBy(plot => plot.Name, _byName).ThenBy(plot => plot.Id).Select(plot => plot.Named), .. otherPlots];
        }

        // A plot stands beside its commitments, in the middle of them, and one with no commitment takes a row
        // of its own. A commitment stands with the first of its plots.
        private void PlacePlots()
        {
            var commitmentsOfPlot = _commitments
                .Where(line => line.Parts.Any(part => _placeOfPlot.ContainsKey(part.PlotId)))
                .ToLookup(line => line.Parts.Where(part => _placeOfPlot.ContainsKey(part.PlotId)).Min(part => _placeOfPlot[part.PlotId]));

            foreach (var plot in _plots)
            {
                var paid = commitmentsOfPlot[_placeOfPlot[plot.Id]].ToList();
                var given = _rules.Where(rule => rule.Plot?.Id == plot.Id).ToList();
                var gives = Gives(given);
                var middle = _row + ((Math.Max(paid.Count, 1) - 1) / 2d);

                // A plot's records are listed on its own pool's Records tab, which is asked for the plot by its id.
                var listed = Destination.To(new PoolAddress(plot.PoolId, PoolTab.Records) { PlotId = plot.Id });
                var box = WithConcern(new MapBox(PlotKey(plot.Id), plot.NameIn(_pool.Id), gives, MapColumn.Plot, middle, plot.Colour, Destination.ToPlot(plot.Id)), plot.Id, given.Count);

                Place(WithUses(box, _records.OfPlot(plot.Id), _records.RulesOfPlot(plot.Id), listed));

                foreach (var line in paid)
                {
                    PlaceCommitment(line, line.Amount.ToString());
                }

                _row += paid.Count == 0 ? 1 : 0;
            }
        }

        // What the pool allots to plots of pools the user has no access to: one box, under the plots.
        private void PlaceGivenElsewhere()
        {
            if (_ownRules.FindAll(rule => rule.Plot is null) is not { Count: > 0 } givenElsewhere) return;

            Place(new MapBox(PlotKey(null), "A plot of another pool", Gives(givenElsewhere), MapColumn.Plot, _row));
            _links.Add(new MapLink(PoolKey(_pool.Id), PlotKey(null), null));
            _row++;
        }

        // The commitments that stand beside no plot, each saying why: one out of no plot, and one out of a
        // plot the user does not see.
        private void PlaceOtherCommitments()
        {
            foreach (var line in _commitments.Where(line => !_boxes.ContainsKey(LineKey(line.Id))))
            {
                var where = line.HasPartElsewhere ? "out of a plot of another pool" : "out of no plot";

                PlaceCommitment(line, $"{line.Amount}, {where}");
            }
        }

        // A line from each plot to each commitment that goes out of it, in the plot's colour.
        private void LinkCommitments()
        {
            foreach (var line in _commitments)
            {
                _links.AddRange(line.Parts.Where(part => _placeOfPlot.ContainsKey(part.PlotId)).Select(part => new MapLink(PlotKey(part.PlotId), LineKey(line.Id), _plots[_placeOfPlot[part.PlotId]].Colour)));
            }
        }

        // What comes in, with the pool in the middle of it. Gives the pool's row.
        private double PlaceWhatComesIn()
        {
            var incomes = _lines.Where(line => line.Kind == PlannedLineKind.Income && line.IsOf(_pool.Id)).ToList();
            var poolRow = (Math.Max(incomes.Count, 1) - 1) / 2d;

            Place(new MapBox(PoolKey(_pool.Id), _pool.Name, _ownRules.Count == 0 ? "No allotments yet" : Plural.Of(_ownRules.Count, "allotment", "allotments"), MapColumn.Pool, poolRow, _pool.Colour, Destination.ToPool(_pool.Id, PoolTab.Allotments)));

            for (var index = 0; index < incomes.Count; index++)
            {
                var line = incomes[index];

                Place(WithUsesOf(line, new MapBox(LineKey(line.Id), line.Name, line.Amount.ToString(), MapColumn.Income, index, LeadsTo: Destination.ToPool(_pool.Id, PoolTab.Lines))));
                _links.Add(new MapLink(LineKey(line.Id), PoolKey(_pool.Id), _pool.Colour));
            }

            return poolRow;
        }

        // Under the pool, the other pools whose allotments give to its plots, by name. The pools the user has
        // no access to are one group, with no id, and one box.
        private void PlaceGivers(double poolRow)
        {
            var givers = _rules.Where(rule => !rule.TakesFrom(_pool.Id)).GroupBy(rule => rule.From?.Id).OrderBy(giver => giver.First().From?.Name ?? "Another pool", _byName).ToList();

            for (var index = 0; index < givers.Count; index++)
            {
                var giver = givers[index];
                var from = giver.First().From;
                var note = $"Gives to {Plural.Of(giver.Select(rule => rule.Plot?.Id).Distinct().Count(), "plot", "plots")} here";

                Place(new MapBox(PoolKey(giver.Key), from?.Name ?? "Another pool", note, MapColumn.Pool, poolRow + index + 1, from?.Colour, from is null ? null : Destination.ToPool(from.Id, PoolTab.Map)));
            }
        }

        // A line from each pool to each plot on the map that an allotment of it gives to, in the plot's colour.
        private void LinkGifts()
        {
            foreach (var gift in _rules.Select(rule => (From: rule.From?.Id, Plot: rule.Plot?.Id)).Distinct())
            {
                if (gift.Plot is not { } plotId || !_placeOfPlot.TryGetValue(plotId, out var place)) continue;

                _links.Add(new MapLink(PoolKey(gift.From), PlotKey(plotId), _plots[place].Colour));
            }
        }

        private void Place(MapBox box) => _boxes[box.Key] = box;

        // A commitment's box, on the next row of its column, saying what it is.
        private void PlaceCommitment(LineSummary line, string what)
        {
            var box = new MapBox(LineKey(line.Id), LineName(line), what, MapColumn.Commitment, _row, LeadsTo: LineLeadsTo(line));

            // A commitment that was paid more than its plan said, in the month that ended last.
            Place(WithUsesOf(line, _concerns.OverLines.TryGetValue(line.Id, out var month) ? box with { Concern = $"Over its plan in {month.ShortName}" } : box));
            _row++;
        }

        // A line's records are listed on the Records tab of this pool, which is asked for the line by its id;
        // of a line of another pool the count is said and leads nowhere.
        private MapBox WithUsesOf(LineSummary line, MapBox box) => WithUses(
            box,
            _records.OfLine(line.Id),
            _records.RulesOfLine(line.Id),
            line.IsOf(_pool.Id) ? Destination.To(new PoolAddress(_pool.Id, PoolTab.Records) { LineId = line.Id }) : null);

        // A line of another pool has its pool's name before its own.
        private string LineName(LineSummary line) => line.IsOf(_pool.Id) ? line.Name : $"{line.Pool?.Name ?? "Another pool"}: {line.Name}";

        private static Destination? LineLeadsTo(LineSummary line) => line.Pool is { } of ? Destination.ToPool(of.Id, PoolTab.Lines) : null;

        // What a plot is given by: its one rule in a few words, or how many it has.
        private static string Gives(List<RuleSummary> given) => given.Count switch
        {
            0 => "No allotment",
            1 => RuleText.Short(given[0]),
            _ => Plural.Of(given.Count, "allotment", "allotments")
        };

        // What is wrong with a plot, the worse first: it goes below nothing in a month ahead, or nothing is
        // allotted to it, which is then said once, as what is wrong, and not again as what the plot is.
        private MapBox WithConcern(MapBox box, int plotId, int allotments)
        {
            if (_concerns.ShortPlots.TryGetValue(plotId, out var month)) return box with { Concern = $"Below nothing in {month.ShortName}", IsSerious = true };

            return allotments == 0 ? box with { Concern = box.Note, Note = "" } : box;
        }

        // What stands under a box's name after what the thing is: its records, with where they are listed,
        // and its record rules, where it has any.
        private static MapBox WithUses(MapBox box, int records, int recordRules, Destination? listed = null) => box with
        {
            Records = records > 0 ? Plural.Of(records, "record", "records") : null,
            RecordsLeadTo = records > 0 ? listed : null,
            RecordRules = recordRules > 0 ? Plural.Of(recordRules, "rule", "rules") : null
        };
    }
}