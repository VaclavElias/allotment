namespace Allotment.Core;

/// <summary>
/// The planned line a record pays, or is, as the record's row says it: a line of the record's own pool, with
/// its name, whether it is an income or a commitment, and the plots it goes out of.
/// </summary>
/// <param name="Id">The line's id.</param>
/// <param name="PoolId">The line's pool, which is the record's.</param>
/// <param name="Name">The line's name.</param>
/// <param name="Kind">An income or a commitment.</param>
/// <param name="Plots">The plots it goes out of, those the user sees, by their ids.</param>
/// <param name="HasPlotElsewhere">True where it goes out of a plot of a pool the user has no access to as well.</param>
public sealed record RecordLine(int Id, int PoolId, string Name, PlannedLineKind Kind, IReadOnlyList<NamedPlot> Plots, bool HasPlotElsewhere);