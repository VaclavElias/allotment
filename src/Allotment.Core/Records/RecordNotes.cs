namespace Allotment.Core;

/// <summary>
/// The rule of a record's note: what the user typed with the blanks around it taken off, none where nothing
/// is left, and no longer than its column.
/// </summary>
public static class RecordNotes
{
    /// <summary>
    /// The note as it is stored: trimmed, and null for an empty one.
    /// </summary>
    public static string? Of(string? note)
    {
        var trimmed = note?.Trim();

        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    /// <summary>
    /// The sentence that refuses the note, or null where it can be stored.
    /// </summary>
    public static string? Refusal(string? note) => Of(note)?.Length > Record.NoteMaxLength
        ? $"A note has at most {Record.NoteMaxLength} characters."
        : null;
}