namespace Allotment.Core;

/// <summary>
/// What came of a statement file (D55): how reading it or storing it ended, and what the file would do to
/// the account as it is now. A file that is not read is refused with the sentence that says why, and has no
/// preview. Storing answers <see cref="ChangeOutcome.ChangedMeanwhile"/> where the account is no longer as
/// the preview said: nothing is stored then, and the preview is the new one.
/// </summary>
/// <param name="Result">How it ended; a file that was only looked at is unchanged.</param>
/// <param name="Preview">What the file would do, or did where it is stored; null where the file was not read.</param>
public sealed record StatementAnswer(ChangeResult Result, StatementPreview? Preview = null);