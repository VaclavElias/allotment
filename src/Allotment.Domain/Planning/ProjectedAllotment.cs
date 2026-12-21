namespace Allotment.Domain.Planning;

/// <summary>
/// What a rule moved in one month: taken from its pool in that pool's currency, and given to its plot in the
/// currency of the plot's pool. The two differ only when the currencies do.
/// </summary>
public sealed record ProjectedAllotment(int RuleId, int FromPoolId, int PlotId, decimal Taken, decimal Given);