namespace Allotment.Web.Components.Shared;

/// <summary>
/// Which records the pool's Records tab lists.
/// </summary>
public enum RecordsShown
{
    /// <summary>
    /// Those of one month.
    /// </summary>
    Month,

    /// <summary>
    /// Those of every month, the newest first.
    /// </summary>
    All,

    /// <summary>
    /// Those of every month that nobody explained yet.
    /// </summary>
    Unexplained
}