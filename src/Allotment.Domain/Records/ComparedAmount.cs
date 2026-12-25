namespace Allotment.Domain.Records;

/// <summary>
/// What the plan said of something and what the records say of it, in one currency.
/// </summary>
/// <param name="Planned">What the plan said; null where it said nothing, as in a month before it starts.</param>
/// <param name="Real">What the records say.</param>
public readonly record struct ComparedAmount(decimal? Planned, decimal Real)
{
    /// <summary>
    /// Nothing was planned and nothing is recorded.
    /// </summary>
    public bool IsNone => (Planned ?? 0) == 0 && Real == 0;

    /// <summary>
    /// The records say more than the plan did, where the plan said an amount.
    /// </summary>
    public bool IsOver => Planned is { } planned && planned > 0 && Real > planned;

    /// <summary>
    /// The records say less than the plan did.
    /// </summary>
    public bool IsShort => Planned is { } planned && Real < planned;

    /// <summary>
    /// Several amounts as one, as the months of a year are: the plan of those it said something of, and
    /// nothing planned where it said nothing of any.
    /// </summary>
    public static ComparedAmount Of(IEnumerable<ComparedAmount> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);

        var all = parts.ToList();
        decimal? planned = all.Exists(part => part.Planned is not null) ? all.Sum(part => part.Planned ?? 0) : null;

        return new ComparedAmount(planned, all.Sum(part => part.Real));
    }
}