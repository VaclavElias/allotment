namespace Allotment.Tests.Database;

/// <summary>
/// What a test asks of a change that says how it ended (<see cref="ChangeResult"/>): the row it made, read
/// back from the database, since a change says the id of what it made and no more, and a statement read into
/// an account as its dialog does it, with what the preview said.
/// </summary>
public static class TestChanges
{
    /// <summary>
    /// The id a change said it made or found, which fails the test with how the change ended where it says none.
    /// </summary>
    public static int MadeIdOf(ChangeResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.MadeId ?? throw new InvalidOperationException($"The change made nothing: it ended as {result.Outcome}. {result.Refusal}");
    }

    /// <summary>
    /// The record a change made, as it is stored.
    /// </summary>
    public static async Task<Record> MadeRecordAsync(this DatabaseFixture database, Task<ChangeResult> change, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(change);

        var id = MadeIdOf(await change);

        await using var context = database.CreateContext();

        return await context.Records.AsNoTracking().SingleAsync(record => record.Id == id, token);
    }

    /// <summary>
    /// The record rule a change made, or the one that had the words already, as it is stored.
    /// </summary>
    public static async Task<RecordRule> MadeRuleAsync(this DatabaseFixture database, Task<ChangeResult> change, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(change);

        var id = MadeIdOf(await change);

        await using var context = database.CreateContext();

        return await context.RecordRules.AsNoTracking().SingleAsync(rule => rule.Id == id, token);
    }

    /// <summary>
    /// The import a reading made, as it is stored.
    /// </summary>
    public static async Task<StatementImport> MadeImportAsync(this DatabaseFixture database, Task<StatementAnswer> reading, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(reading);

        var id = MadeIdOf((await reading).Result);

        await using var context = database.CreateContext();

        return await context.StatementImports.AsNoTracking().SingleAsync(import => import.Id == id, token);
    }

    /// <summary>
    /// Reads a statement into an account as the dialog does: asks what it would add, and stores it with what
    /// that said. A file that is refused, or an account that is not the user's, answers as the preview did.
    /// </summary>
    public static async Task<StatementAnswer> ReadInAsync(this StatementImportService importService, int accountId, byte[] file, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(importService);

        var shown = await importService.GetPreviewAsync(accountId, file, token);

        return shown.Preview is { } preview ? await importService.CreateAsync(accountId, file, preview, token) : shown;
    }
}