namespace Allotment.Web.Components.Shared;

/// <summary>
/// Makes the link of where something leads. A pool's page has its address from <see cref="PoolAddress"/>, and
/// a plot's page from here: no component writes either out.
/// </summary>
internal static class Links
{
    /// <summary>
    /// The address of a plot's page, counted from the site's root.
    /// </summary>
    internal static string OfPlot(int plotId) => $"plots/{plotId}";

    /// <summary>
    /// The address a destination is; null for none, which is a name that leads nowhere.
    /// </summary>
    internal static string? Of(Destination? destination) => destination switch
    {
        null => null,
        { PlotId: { } plotId } => OfPlot(plotId),
        _ => destination.Pool?.ToString()
    };
}