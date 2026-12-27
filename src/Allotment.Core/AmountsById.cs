namespace Allotment.Core;

/// <summary>
/// What a list of <see cref="ById{TAmount}"/> is asked: the amount of one line or plot, and several lists
/// added up as one, as the months of a year are.
/// </summary>
public static class AmountsById
{
    /// <summary>
    /// The amount said of an id; nothing, which is zero for an amount, where the list does not name it.
    /// </summary>
    public static TAmount? Of<TAmount>(this IEnumerable<ById<TAmount>> amounts, int id)
    {
        ArgumentNullException.ThrowIfNull(amounts);

        var found = amounts.FirstOrDefault(amount => amount.Id == id);

        return found is null ? default : found.Amount;
    }

    /// <summary>
    /// One amount for each id, made of all that are said of it, in the order the ids first come in.
    /// </summary>
    public static List<ById<TAmount>> Together<TAmount>(this IEnumerable<ById<TAmount>> amounts, Func<IEnumerable<TAmount>, TAmount> addUp)
    {
        ArgumentNullException.ThrowIfNull(amounts);
        ArgumentNullException.ThrowIfNull(addUp);

        return [.. amounts.GroupBy(amount => amount.Id).Select(group => new ById<TAmount>(group.Key, addUp(group.Select(amount => amount.Amount))))];
    }
}