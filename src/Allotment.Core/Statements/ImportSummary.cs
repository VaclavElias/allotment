namespace Allotment.Core;

/// <summary>
/// One reading of a statement into an account, as the list of an account's statements shows it.
/// </summary>
/// <param name="Id">The import's id.</param>
/// <param name="Reader">The bank and the file that was read, as its reader names them.</param>
/// <param name="RowsRead">How many rows the file had.</param>
/// <param name="RowsNew">How many of them were new and became records.</param>
/// <param name="FirstDate">The day of the file's first row; null where it had none.</param>
/// <param name="LastDate">The day of the file's last row; null where it had none.</param>
/// <param name="ImportedAt">When it was read, an instant in UTC.</param>
/// <param name="Records">How many records it still has: one deleted since is not counted.</param>
public sealed record ImportSummary(int Id, string Reader, int RowsRead, int RowsNew, DateOnly? FirstDate, DateOnly? LastDate, DateTime ImportedAt, int Records);