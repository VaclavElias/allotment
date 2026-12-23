namespace Allotment.Domain.Records;

/// <summary>
/// What a record rule looks for (D45): a text that the description contains, whatever its case and however many
/// spaces stand between its words, and money in only or money out only where the rule says so.
/// </summary>
public sealed record RecordPattern(string Contains, RecordDirection Direction = RecordDirection.Any)
{
    /// <summary>
    /// Whether a record with this description and this amount is one the pattern looks for. A pattern with no
    /// text finds nothing, since it would take every record.
    /// </summary>
    public bool Matches(string description, decimal amount)
    {
        ArgumentNullException.ThrowIfNull(description);

        var wanted = Words(Contains);

        if (wanted.Length == 0) return false;

        var isTheRightWay = Direction switch
        {
            RecordDirection.In => amount > 0,
            RecordDirection.Out => amount < 0,
            _ => true
        };

        return isTheRightWay && Words(description).Contains(wanted, StringComparison.OrdinalIgnoreCase);
    }

    // The text with one space between its words and none around it: a bank fills a description up with spaces.
    private static string Words(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}