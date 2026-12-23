namespace Allotment.Services;

/// <summary>
/// One reading of a statement into an account with what is left of it.
/// </summary>
/// <param name="Import">The import.</param>
/// <param name="Records">How many records it still has: one deleted since is not counted.</param>
public sealed record ImportStanding(StatementImport Import, int Records);