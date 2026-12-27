using System.Globalization;

namespace Allotment.Web.Components.Shared;

/// <summary>
/// Says of a record what it is and on which day it was, as a row of a list shows them.
/// </summary>
internal static class RecordText
{
    /// <summary>
    /// What the record is: the planned line it pays, by its name, or the way it is explained in words.
    /// </summary>
    internal static string Of(RecordSummary record)
    {
        ArgumentNullException.ThrowIfNull(record);

        return record.Explanation switch
        {
            RecordExplanation.Line => record.Line?.Name ?? "A planned line",
            RecordExplanation.Plots => "Given to plots",
            RecordExplanation.Income => "Income",
            RecordExplanation.Transfer => "Transfer",
            _ => "Not explained yet"
        };
    }

    /// <summary>
    /// The day in a list of one month's records, as in "12 Jan".
    /// </summary>
    internal static string Day(DateOnly date) => date.ToString("d MMM", CultureInfo.InvariantCulture);

    /// <summary>
    /// The day in a list of more than one month, as in "12 Jan 27".
    /// </summary>
    internal static string DayAndYear(DateOnly date) => date.ToString("d MMM yy", CultureInfo.InvariantCulture);
}