namespace Allotment.Core;

/// <summary>
/// What the sums say of one planned line or of one plot, which the list it stands in says: an amount, or what
/// was planned beside what is recorded.
/// </summary>
/// <param name="Id">The line's id, or the plot's.</param>
/// <param name="Amount">What is said of it, in the currency the sums were asked in.</param>
public sealed record ById<TAmount>(int Id, TAmount Amount);