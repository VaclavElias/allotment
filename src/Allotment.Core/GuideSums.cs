namespace Allotment.Core;

/// <summary>
/// How a guide under a table writes a sum out of the table's amounts, so that it can be followed part by part
/// (<see cref="MonthsGuide"/>, <see cref="ComparedGuide"/>). The amounts are written as the table writes them,
/// with no currency: the table's corner says it once.
/// </summary>
internal static class GuideSums
{
    /// <summary>
    /// An amount as the table writes it; one below zero has its minus.
    /// </summary>
    internal static string Text(decimal amount, string currency) => new Money(amount, currency).AmountText;

    /// <summary>
    /// The named amounts added up, as in "Food 300.00 + Bills 900.00 = 1,200.00"; one below zero is taken
    /// off, with a minus. With one part alone there is nothing to add up, and the part is all that is said.
    /// </summary>
    internal static string Sum(IReadOnlyList<(string Name, decimal Amount)> parts, decimal total, string currency)
    {
        if (parts.Count == 0) return Text(total, currency);

        var text = string.Concat(parts.Select((part, index) =>
        {
            var sign = index == 0 ? part.Amount < 0 ? "-" : "" : part.Amount < 0 ? " - " : " + ";

            return $"{sign}{part.Name} {Text(Math.Abs(part.Amount), currency)}";
        }));

        return parts.Count == 1 ? text : $"{text} = {Text(total, currency)}";
    }
}