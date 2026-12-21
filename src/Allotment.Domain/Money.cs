namespace Allotment.Domain;

/// <summary>
/// An amount with the currency it is in, as its ISO 4217 code. An amount keeps its own currency and is
/// converted only where a sum needs it.
/// </summary>
public readonly record struct Money(decimal Amount, string Currency);