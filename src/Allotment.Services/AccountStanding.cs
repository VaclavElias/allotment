namespace Allotment.Services;

/// <summary>
/// An account at a bank with what its records add up to.
/// </summary>
/// <param name="Account">The account.</param>
/// <param name="Balance">What the account holds after every record it has, in its own currency.</param>
/// <param name="Records">How many records it has.</param>
/// <param name="LastDate">The day of its last record; null while it has none.</param>
public sealed record AccountStanding(Account Account, decimal Balance, int Records, DateOnly? LastDate);