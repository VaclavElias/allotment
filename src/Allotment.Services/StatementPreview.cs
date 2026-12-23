using Allotment.Domain.Records;

namespace Allotment.Services;

/// <summary>
/// What reading a statement file into an account would do, shown before anything is stored (D43).
/// </summary>
/// <param name="Reader">The bank whose reader knew the file.</param>
/// <param name="RowsRead">How many rows the file has.</param>
/// <param name="FirstDate">The day of the file's oldest row; null for a file with no rows.</param>
/// <param name="LastDate">The day of its newest row.</param>
/// <param name="NewRows">The rows the account does not have yet, the oldest first.</param>
/// <param name="Typed">How many of the new rows are records typed by hand already, which take the row and are not added twice.</param>
/// <param name="HoldsNow">What the account holds before the file is read.</param>
/// <param name="HoldsAfter">What it holds once the new rows are in it.</param>
/// <param name="SaysBalance">True where the statement says what the account held after its last row, and the account takes that.</param>
public sealed record StatementPreview(
    string Reader,
    int RowsRead,
    DateOnly? FirstDate,
    DateOnly? LastDate,
    IReadOnlyList<StatementRow> NewRows,
    int Typed,
    decimal HoldsNow,
    decimal HoldsAfter,
    bool SaysBalance);