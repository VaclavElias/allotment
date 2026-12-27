namespace Allotment.Core;

/// <summary>
/// A tab of a pool's page, in the order the tabs stand in. An address calls each by its name in small letters,
/// as in "pools/4?tab=lines", and the months, the first, by nothing (<see cref="PoolAddress"/>).
/// </summary>
public enum PoolTab
{
    Months,
    Flow,
    Map,
    Plots,
    Lines,
    Allotments,
    Records,
    Rules
}