using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Bands as wide as their amounts between what comes in, a pool's bar in the middle and where it goes. It is
/// handed the bands of both sides, which add up to the same on each, and gives each its place. Both sides and
/// the pool's bar start at the top of the drawing, under their headings, so it reads from the top down as the
/// map does, however many more bands one side has than the other.
/// </summary>
public partial class FlowDrawing
{
    // The pool's bar is this high, in pixels, and every band is drawn to its scale.
    private const double BarHeight = 240;

    // A name with its amount under it needs this much, however thin its band is.
    private const double RowHeight = 38;

    private const double RowGap = 6;

    // The thinnest a band's own bar is drawn, so the smallest amount is still seen.
    private const double LeastHeight = 2;

    [Parameter, EditorRequired]
    public required IReadOnlyList<FlowBand> ComesIn { get; set; }

    [Parameter, EditorRequired]
    public required IReadOnlyList<FlowBand> GoesTo { get; set; }

    /// <summary>
    /// The currency the bands' amounts are in.
    /// </summary>
    [Parameter, EditorRequired]
    public required string Currency { get; set; }

    /// <summary>
    /// What stands over the pool's bar: the pool's name and the currency.
    /// </summary>
    [Parameter, EditorRequired]
    public required string Title { get; set; }

    /// <summary>
    /// The pool's colour, for its bar.
    /// </summary>
    [Parameter]
    public Colour? Colour { get; set; }

    /// <summary>
    /// What the left side is called.
    /// </summary>
    [Parameter]
    public string BeforeLabel { get; set; } = "Comes in";

    /// <summary>
    /// What the right side is called.
    /// </summary>
    [Parameter]
    public string AfterLabel { get; set; } = "Goes to";

    // The bands with their places; null when nothing moves.
    private Drawing? Draw()
    {
        var total = (double)Math.Max(ComesIn.Sum(band => band.Amount), GoesTo.Sum(band => band.Amount));

        if (total <= 0) return null;

        var scale = BarHeight / total;
        var height = Math.Max(BarHeight, Math.Max(HeightOf(ComesIn, scale), HeightOf(GoesTo, scale)));

        return new Drawing(height, Place(ComesIn, scale), Place(GoesTo, scale));
    }

    private static double BarOf(FlowBand band, double scale) => Math.Max((double)band.Amount * scale, LeastHeight);

    // A column of bands, each in a row that has room for its name.
    private static double HeightOf(IReadOnlyList<FlowBand> bands, double scale) => bands.Sum(band => Math.Max(BarOf(band, scale), RowHeight)) + RowGap * Math.Max(0, bands.Count - 1);

    // The bands of one side from the top of the drawing down, and their ends at the pool's bar one after
    // another with no gap, from its top down too.
    private static List<PlacedBand> Place(IReadOnlyList<FlowBand> bands, double scale)
    {
        var placed = new List<PlacedBand>(bands.Count);
        var rowTop = 0d;
        var along = 0d;

        foreach (var band in bands)
        {
            var bar = BarOf(band, scale);
            var row = Math.Max(bar, RowHeight);
            var share = (double)band.Amount * scale;

            placed.Add(new PlacedBand(band, rowTop + (row - bar) / 2, bar, along, along + Math.Max(share, 1)));

            rowTop += row + RowGap;
            along += share;
        }

        return placed;
    }

    // The band between its own bar, at one edge of the drawing, and its part of the pool's bar in the middle.
    private static string Ribbon(PlacedBand placed, int edge, int middle)
    {
        var bend = Number((edge + middle) / 2d);
        var (top, bottom) = (Number(placed.Top), Number(placed.Top + placed.Height));
        var (barTop, barBottom) = (Number(placed.BarTop), Number(placed.BarBottom));

        return $"M{edge} {top} C{bend} {top} {bend} {barTop} {middle} {barTop} L{middle} {barBottom} C{bend} {barBottom} {bend} {bottom} {edge} {bottom} Z";
    }

    // A band's amount, in the currency that is shown, and after it in brackets the same money in another
    // pool's; where everything was converted into one currency there is no other.
    private string AmountText(FlowBand band)
    {
        var amount = new Money(band.Amount, Currency).AmountText;

        return band.Other is { } other ? $"{amount} ({other})" : amount;
    }

    // A band has the colour a user gave to what it stands for, a theme of the interface where it is given one,
    // and the interface's own otherwise; a plain band has no colour, which keeps it apart from everything that
    // has a purpose.
    private static string? ThemeOf(FlowBand band) => band.IsPlain ? null : band.Theme ?? band.Colour?.ThemeClass() ?? "theme-primary";

    // A number for the drawing: the browser reads a point as the decimal sign, whatever the server's language.
    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // A band with its own bar, from its top down, and its part of the pool's bar.
    private sealed record PlacedBand(FlowBand Band, double Top, double Height, double BarTop, double BarBottom)
    {
        internal double Middle => Top + Height / 2;
    }

    private sealed record Drawing(double Height, List<PlacedBand> ComesIn, List<PlacedBand> GoesTo);
}