namespace Allotment.Core;

/// <summary>
/// What reading a statement file into an account would do, shown before anything is stored (D43). Storing
/// sends it back, and stores only while the account is still as it says (<see cref="IsSameAs"/>).
/// </summary>
/// <param name="Reader">The bank whose reader knew the file.</param>
/// <param name="RowsRead">How many rows the file has.</param>
/// <param name="FirstDate">The day of the file's oldest row; null for a file with no rows.</param>
/// <param name="LastDate">The day of its newest row.</param>
/// <param name="NewRows">The rows the account does not have yet, the oldest first.</param>
/// <param name="TypedIds">For each new row, the id of the record typed by hand already that takes the row and is not added twice; null where there is none.</param>
/// <param name="HoldsNow">What the account holds before the file is read.</param>
/// <param name="HoldsAfter">What it holds once the new rows are in it.</param>
/// <param name="SaysBalance">True where the statement says what the account held after its last row, and the account takes that.</param>
public sealed record StatementPreview(
    string Reader,
    int RowsRead,
    DateOnly? FirstDate,
    DateOnly? LastDate,
    IReadOnlyList<StatementRow> NewRows,
    IReadOnlyList<int?> TypedIds,
    decimal HoldsNow,
    decimal HoldsAfter,
    bool SaysBalance)
{
    /// <summary>
    /// How many of the new rows are records typed by hand already.
    /// </summary>
    public int Typed => TypedIds.Count(id => id is not null);

    /// <summary>
    /// Whether storing would do what the other preview said: the same new rows in the same order, taken by
    /// the same typed records, and the account holding the same before and after.
    /// </summary>
    public bool IsSameAs(StatementPreview other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return HoldsNow == other.HoldsNow
            && HoldsAfter == other.HoldsAfter
            && SaysBalance == other.SaysBalance
            && NewRows.Select(row => row.Key).SequenceEqual(other.NewRows.Select(row => row.Key))
            && TypedIds.SequenceEqual(other.TypedIds);
    }
}