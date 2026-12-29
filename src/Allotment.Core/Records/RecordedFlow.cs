namespace Allotment.Core;

/// <summary>
/// Where the records say a pool's money really went in a month or in a year: what the Flow tab draws of the
/// records, and which months and years it can draw.
/// </summary>
public static class RecordedFlow
{
    /// <summary>
    /// The months that can be drawn: from the first record to this month, or to the last record where one is
    /// dated later.
    /// </summary>
    public static PeriodRange Range(PoolRecorded? recorded, Month now) =>
        new(recorded?.First ?? now, recorded?.Last is { } last && last > now ? last : now, now);

    /// <summary>
    /// What is drawn where nothing is asked for: this month, or the last month that has a record where the
    /// records stop before it.
    /// </summary>
    public static Period Start(PoolRecorded? recorded, Month now) => Period.Of(recorded?.Last is { } last && last < now ? last : now);

    /// <summary>
    /// The flow of the sums of the months that were added up, which are those of the period shown.
    /// </summary>
    public static Flow Of(PoolSummary pool, PoolRecorded recorded, Period shown)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(recorded);

        var (comesIn, goesTo) = Parts(pool, recorded);

        return new Flow(comesIn, goesTo, Summary(recorded, shown));
    }

    /// <summary>
    /// What the transfers of the period moved, as a flow of its own: what they brought into the pool's accounts
    /// and what they took out of them, which the flow of the money counts as neither income nor spending and
    /// draws only taken together. Null where they did not go both ways: one way alone is drawn there whole.
    /// </summary>
    public static Flow? Transfers(PoolSummary pool, PoolRecorded recorded)
    {
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentNullException.ThrowIfNull(recorded);

        var sums = recorded.Sums;

        if (sums.TransferredIn <= 0 || sums.TransferredOut <= 0) return null;

        string Text(decimal amount) => new Money(amount, recorded.Currency).ToString();

        var records = Destination.ToPool(pool.Id, PoolTab.Records);
        var comesIn = new List<FlowPart> { new("transfers-in", "From other accounts", sums.TransferredIn, FlowKind.Plain, LeadsTo: records) };
        var goesTo = new List<FlowPart> { new("transfers-out", "To other accounts", sums.TransferredOut, FlowKind.Plain, LeadsTo: records) };

        // The sides differ by what the transfers left in the accounts or took of what they held.
        if (sums.Moved > 0)
        {
            goesTo.Add(new FlowPart("kept", "Stayed in the accounts", sums.Moved, FlowKind.Plain));
        }
        else if (sums.Moved < 0)
        {
            comesIn.Add(new FlowPart("kept", "From what the accounts held", -sums.Moved, FlowKind.Plain));
        }

        return new Flow(comesIn, goesTo, $"Transfers brought {Text(sums.TransferredIn)} from other accounts and took {Text(sums.TransferredOut)} to other accounts: neither income nor spending.");
    }

    // What came in, on the left: each planned income, which leads to the pool's lines, the income no line
    // expected, what a plot got back beyond what went out of it, the money in nobody explained, and what
    // transfers brought. Where it went, on the right: each plot, the pool's own first and in their order, a
    // commitment that goes out of no plot, the money out nobody explained, and what transfers took. The two
    // sides differ by what the accounts hold more or less, which is the last part of the smaller side.
    private static (List<FlowPart> ComesIn, List<FlowPart> GoesTo) Parts(PoolSummary pool, PoolRecorded recorded)
    {
        var sums = recorded.Sums;
        var lines = Destination.ToPool(pool.Id, PoolTab.Lines);
        var records = Destination.ToPool(pool.Id, PoolTab.Records);
        var comesIn = new List<FlowPart>();
        var goesTo = new List<FlowPart>();

        // The left side. An income that was changed from a date is two lines of one name, and one part.
        foreach (var named in sums.Incomes.GroupBy(income => recorded.LineNames.GetValueOrDefault(income.Id) ?? "Income"))
        {
            comesIn.Add(new FlowPart($"line-{named.Key}", named.Key, named.Sum(income => income.Amount), FlowKind.Line, pool.Colour, lines));
        }

        comesIn.Add(new FlowPart("other-income", "Other income", sums.OtherIncome, FlowKind.Line, pool.Colour, records));
        // A plot that got back more than went out of it is on the left, with its amount turned round.
        comesIn.AddRange(PlotParts(pool, recorded, sums.Plots.Where(plot => plot.Amount < 0).Select(plot => plot with { Amount = -plot.Amount }), "Back into "));
        comesIn.Add(new FlowPart("unexplained", "Not explained", sums.UnexplainedIn, FlowKind.Unexplained, LeadsTo: records));
        comesIn.Add(new FlowPart("transfers", "From other accounts", sums.Moved, FlowKind.Plain));

        // The right side: the plots first, then what went out of no plot, what nobody explained and what transfers took.
        goesTo.AddRange(PlotParts(pool, recorded, sums.Plots.Where(plot => plot.Amount > 0), ""));
        goesTo.Add(new FlowPart("no-plot", "Commitments with no plot", sums.NoPlot, FlowKind.Line, pool.Colour, lines));
        goesTo.Add(new FlowPart("unexplained", "Not explained", sums.UnexplainedOut, FlowKind.Unexplained, LeadsTo: records));
        goesTo.Add(new FlowPart("transfers", "To other accounts", -sums.Moved, FlowKind.Plain));

        // A part of nothing has no band.
        comesIn.RemoveAll(part => part.Amount <= 0);
        goesTo.RemoveAll(part => part.Amount <= 0);

        // The sides differ by what the accounts hold more or less, which closes the smaller one.
        var kept = comesIn.Sum(part => part.Amount) - goesTo.Sum(part => part.Amount);

        if (kept > 0)
        {
            goesTo.Add(new FlowPart("kept", "Stayed in the accounts", kept, FlowKind.Plain));
        }
        else if (kept < 0)
        {
            comesIn.Add(new FlowPart("kept", "From what the accounts held", -kept, FlowKind.Plain));
        }

        return (comesIn, goesTo);
    }

    // A part for each plot: the pool's own in the pool's order, then those of other pools under their pool's
    // name, and as one part the plots of pools the user has no access to, which have no name here.
    private static List<FlowPart> PlotParts(PoolSummary pool, PoolRecorded recorded, IEnumerable<ById<decimal>> amounts, string prefix)
    {
        var parts = new List<FlowPart>();
        var hidden = 0m;
        List<NamedPlot> own = [.. pool.Plots.Select(plot => plot.Named)];

        foreach (var amount in amounts.OrderBy(amount => own.FindIndex(plot => plot.Id == amount.Id) is var index && index < 0 ? int.MaxValue : index).ThenBy(amount => amount.Id))
        {
            var plot = own.Find(named => named.Id == amount.Id) ?? recorded.Plots.FirstOrDefault(named => named.Id == amount.Id);

            if (plot is null)
            {
                hidden += amount.Amount;
            }
            else
            {
                parts.Add(new FlowPart($"plot-{plot.Id}", prefix + plot.NameIn(pool.Id), amount.Amount, FlowKind.Plot, plot.Colour, Destination.ToPlot(plot.Id)));
            }
        }

        parts.Add(new FlowPart("plot-hidden", $"{prefix}{(prefix.Length == 0 ? "A" : "a")} plot of another pool", hidden, FlowKind.Plot));

        return parts;
    }

    // The sums in words.
    private static string Summary(PoolRecorded recorded, Period shown)
    {
        var sums = recorded.Sums;

        if (sums.Records == 0) return $"There is no record in {shown.Name}.";

        string Text(decimal amount) => new Money(amount, recorded.Currency).ToString();

        var cameIn = sums.CameIn > 0 ? $"{Text(sums.CameIn)} came in" : "Nothing came in";
        var wentOut = sums.WentOut > 0 ? $"{Text(sums.WentOut)} went out" : "nothing went out";
        var parts = new List<string> { $"{cameIn} and {wentOut}, by {Plural.Of(sums.Records, "record", "records")}." };

        if (sums.Moved > 0)
        {
            parts.Add($"Transfers brought {Text(sums.Moved)} from other accounts.");
        }
        else if (sums.Moved < 0)
        {
            parts.Add($"Transfers took {Text(-sums.Moved)} to other accounts.");
        }

        if (sums.Change != 0)
        {
            parts.Add($"The accounts hold {Text(Math.Abs(sums.Change))} {(sums.Change > 0 ? "more" : "less")} than at the start of the {(shown.IsYear ? "year" : "month")}.");
        }

        if (sums.Unexplained > 0)
        {
            parts.Add($"Not explained yet: {Plural.Of(sums.Unexplained, "record", "records")}.");
        }

        return string.Join(' ', parts);
    }
}