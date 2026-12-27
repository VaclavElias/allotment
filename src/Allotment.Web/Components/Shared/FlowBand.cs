namespace Allotment.Web.Components.Shared;

/// <summary>
/// Something the money of a <see cref="FlowDrawing"/> comes from or goes to, with its amount in the drawing's
/// currency.
/// </summary>
/// <param name="Key">What tells the band from the others of its side.</param>
/// <param name="Name">What it is called beside its band.</param>
/// <param name="Amount">Its amount, above zero.</param>
/// <param name="Colour">The colour a user gave to what it stands for.</param>
/// <param name="Icon">The shape beside its name: a leaf for a plot, a folder for a pool.</param>
/// <param name="Address">Where its name leads; null for a name that leads nowhere.</param>
/// <param name="Other">The same money in another pool's currency, which stands in brackets after the amount.</param>
/// <param name="IsPlain">True for what has no purpose, as what is not allotted has none: it gets no colour.</param>
/// <param name="Theme">A theme of the interface in the place of a colour, as the warning's for what is left to do.</param>
public sealed record FlowBand(string Key, string Name, decimal Amount, Colour? Colour, IconName? Icon = null, string? Address = null, Money? Other = null, bool IsPlain = false, string? Theme = null)
{
    /// <summary>
    /// The band of a part of a flow: its kind says the shape beside its name and whether it has a colour, and
    /// where it leads is made a link.
    /// </summary>
    public static FlowBand Of(FlowPart part)
    {
        ArgumentNullException.ThrowIfNull(part);

        IconName? icon = part.Kind switch
        {
            FlowKind.Pool => IconName.Folder,
            FlowKind.Plot => IconName.Leaf,
            _ => null
        };

        return new FlowBand(part.Key, part.Name, part.Amount, part.Colour, icon, Links.Of(part.LeadsTo), part.Other, part.Kind == FlowKind.Plain, part.Kind == FlowKind.Unexplained ? "theme-warning" : null);
    }

    /// <summary>
    /// The bands of a side of a flow, in its order.
    /// </summary>
    public static List<FlowBand> Of(IReadOnlyList<FlowPart> parts) => parts.Select(Of).ToList();
}