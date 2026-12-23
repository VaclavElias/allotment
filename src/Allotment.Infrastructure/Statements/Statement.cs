using Allotment.Domain.Records;

namespace Allotment.Infrastructure.Statements;

/// <summary>
/// A statement file as its reader gave it: the reader's name, the last four digits of the account's number and
/// the currency of the amounts, each where the file has it, and the rows, the oldest first whatever the file's
/// order. Nothing else of the file is kept (D48).
/// </summary>
public sealed record Statement(string Reader, string? AccountNumberEnd, string? Currency, IReadOnlyList<StatementRow> Rows);