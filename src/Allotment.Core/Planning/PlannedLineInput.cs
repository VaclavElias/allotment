namespace Allotment.Core;

/// <summary>
/// What a user says of a planned line when it is created or changed: everything but its pool and its kind,
/// which it keeps for good.
/// </summary>
public sealed record PlannedLineInput
{
    /// <summary>
    /// The longest interval a schedule takes: ten years.
    /// </summary>
    public const int MaxIntervalMonths = 120;

    /// <summary>
    /// The sentence that refuses an amount that is nothing or less, also once it is rounded to its currency.
    /// </summary>
    public const string AmountAboveZero = "A planned line has an amount above zero.";

    public required string Name { get; init; }

    public required decimal Amount { get; init; }

    /// <summary>
    /// The ISO 4217 code of the currency the amount is in, which need not be the pool's.
    /// </summary>
    public required string Currency { get; init; }

    /// <summary>
    /// The first date the line falls on.
    /// </summary>
    public required DateOnly StartsOn { get; init; }

    /// <summary>
    /// 0 for once, 1 for every month, 12 for every year.
    /// </summary>
    public int IntervalMonths { get; init; }

    public DateOnly? EndsOn { get; init; }

    /// <summary>
    /// The plots a commitment goes out of; an income has none.
    /// </summary>
    public IReadOnlyList<PlannedShareInput> Shares { get; init; } = [];

    /// <summary>
    /// The sentence that says why this cannot be a line of the kind, or null where it can: what
    /// <see cref="Refusal()"/> says, and then an income with shares and a commitment with none.
    /// </summary>
    public string? Refusal(PlannedLineKind kind) => Refusal() ?? (kind, Shares.Count) switch
    {
        (PlannedLineKind.Income, > 0) => "An income comes into its pool and has no shares.",
        (PlannedLineKind.Commitment, 0) => "A commitment goes out of at least one plot.",
        _ => null
    };

    /// <summary>
    /// The sentence that says why this cannot be a line, whatever its kind, or null where it can: a name
    /// that is empty or too long, an amount that is not above zero once it is rounded, a currency that is
    /// not offered, an interval out of range, a last date before the first, a share with no weight and a
    /// plot named twice.
    /// </summary>
    public string? Refusal()
    {
        if (TypedText.Refusal(Name, PlannedLine.NameMaxLength, "line name") is { } name) return name;

        if (Amount <= 0) return AmountAboveZero;

        if (Currencies.Refusal(Currency) is { } currency) return currency;

        if (Currencies.Round(Amount, Currency) <= 0) return AmountAboveZero;

        if (IntervalMonths is < 0 or > MaxIntervalMonths) return $"A line falls once, which is an interval of 0, or every 1 to {MaxIntervalMonths} months.";

        if (EndsOn < StartsOn) return "A line's last date is not before its first.";

        if (Shares.Any(share => share.Parts <= 0)) return "Every share has parts above zero.";

        if (Shares.Select(share => share.PlotId).Distinct().Count() != Shares.Count) return "A plot has one share of a line at most.";

        return null;
    }
}