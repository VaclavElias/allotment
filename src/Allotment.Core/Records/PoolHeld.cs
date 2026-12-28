namespace Allotment.Core;

/// <summary>
/// What the accounts of a pool held at the end of a day, added up in the pool's currency.
/// </summary>
/// <param name="Currency">The pool's currency, which the total is in.</param>
/// <param name="Day">The day.</param>
/// <param name="Total">What the accounts held together; 0 when a rate is missing.</param>
/// <param name="BankAccounts">How many accounts the pool has.</param>
/// <param name="ConvertedCurrencies">The currencies of the accounts whose amounts were converted.</param>
/// <param name="Rates">The rates they were converted with.</param>
/// <param name="MissingRate">The currency the sum needed a rate for and found none; null when the total is there.</param>
public sealed record PoolHeld(string Currency, DateOnly Day, decimal Total, int BankAccounts, IReadOnlyList<string> ConvertedCurrencies, RatesInUse Rates, string? MissingRate = null);