using System.Globalization;
using System.Text;

namespace Allotment.Core;

/// <summary>
/// What a record rule looks for (D45): words that the description contains, whatever their case, with their
/// accents or without them and however many spaces stand between them, and money in only or money out only
/// where the rule says so. The text holds one phrase or several with commas between them, and a description
/// that has any one of them is found.
/// </summary>
public sealed record RecordPattern(string Contains, RecordDirection Direction = RecordDirection.Any)
{
    /// <summary>
    /// What stands between the phrases of a rule's text. A description's own commas count as spaces, so a
    /// phrase never needs one.
    /// </summary>
    public const char Separator = ',';

    /// <summary>
    /// What a rule looks for, which says whether it finds a record.
    /// </summary>
    public static RecordPattern Of(RecordRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return new(rule.Contains, rule.Direction);
    }

    /// <summary>
    /// The phrases of a rule's text, each as it was typed with one space between its words and none around
    /// it. None is empty, and of two that look for the same the first is kept.
    /// </summary>
    public static IReadOnlyList<string> Phrases(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        List<string> phrases = [];

        foreach (var phrase in text.Split(Separator).Select(PhraseOf))
        {
            if (phrase.Length > 0 && !phrases.Exists(kept => AreSame(kept, phrase)))
            {
                phrases.Add(phrase);
            }
        }

        return phrases;
    }

    /// <summary>
    /// The sentence that refuses what was typed as a rule's text, or null where it can be one: it has at
    /// least one phrase, and its phrases put together fit a rule.
    /// </summary>
    public static string? Refusal(string? text)
    {
        var phrases = Phrases(text ?? "");

        return phrases.Count == 0 || Join(phrases).Length > RecordRule.ContainsMaxLength
            ? $"A rule's text has words to look for, with commas between them, in {RecordRule.ContainsMaxLength} characters at most."
            : null;
    }

    /// <summary>
    /// Phrases as the one text a rule keeps, as in "corner grocer, river cafe".
    /// </summary>
    public static string Join(IEnumerable<string> phrases) => string.Join($"{Separator} ", phrases);

    /// <summary>
    /// Whether two phrases look for the same: neither case, accents nor the spaces between words tell them
    /// apart.
    /// </summary>
    public static bool AreSame(string phrase, string other) => string.Equals(Words(phrase), Words(other), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A phrase as it is compared, which two phrases that look for the same share: without accents, in lower
    /// case, one space between its words.
    /// </summary>
    public static string KeyOf(string phrase) => Words(phrase).ToLowerInvariant();

    /// <summary>
    /// How long a phrase is where rules are compared: the longer one is the more particular.
    /// </summary>
    public static int LengthOf(string phrase) => Words(phrase).Length;

    /// <summary>
    /// A description as one phrase, which a rule made from a record starts with: one space stands between
    /// its words, and its commas are spaces, or they would cut it into several.
    /// </summary>
    public static string PhraseOf(string description)
    {
        ArgumentNullException.ThrowIfNull(description);

        return string.Join(' ', description.Replace(Separator, ' ').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>
    /// Whether a record with this description and this amount is one the pattern looks for. A pattern with no
    /// text finds nothing, since it would take every record.
    /// </summary>
    public bool Matches(string description, decimal amount) => Found(description, amount) is not null;

    /// <summary>
    /// The phrase the pattern finds a record with this description and this amount by, the longest where the
    /// description has several, or null when the record is not one the pattern looks for.
    /// </summary>
    public string? Found(string description, decimal amount)
    {
        ArgumentNullException.ThrowIfNull(description);

        var isTheRightWay = Direction switch
        {
            RecordDirection.In => amount > 0,
            RecordDirection.Out => amount < 0,
            _ => true
        };

        if (!isTheRightWay) return null;

        var words = Words(description);

        return Phrases(Contains)
            .Where(phrase => words.Contains(Words(phrase), StringComparison.OrdinalIgnoreCase))
            .MaxBy(LengthOf);
    }

    // The text with one space between its words and none around it, and without its accents: a bank fills a
    // description up with spaces, and writes one name with its accents, without them or with them elsewhere.
    // A comma is a space here, since in a rule's text it stands between two phrases.
    private static string Words(string text) => string.Join(' ', Plain(text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // A letter with an accent is taken apart into the letter and the accent, and the accent is left out.
    private static string Plain(string text)
    {
        var plain = new StringBuilder(text.Length);

        foreach (var letter in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
            {
                plain.Append(letter == Separator ? ' ' : letter);
            }
        }

        return plain.ToString();
    }
}