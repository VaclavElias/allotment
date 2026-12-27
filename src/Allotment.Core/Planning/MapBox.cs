namespace Allotment.Core;

/// <summary>
/// A box of the map of a pool's plan: an income, a pool, a plot or a commitment, with where it stands.
/// </summary>
/// <param name="Key">What tells the box from the others, and what a line names it by.</param>
/// <param name="Name">What it is called.</param>
/// <param name="Note">What stands under its name: what it is, then its records and its record rules where it has any.</param>
/// <param name="Column">The column it stands in.</param>
/// <param name="Row">How far down its column it stands, counted in rows from 0; a half where it stands in the middle of the rows beside it.</param>
/// <param name="Colour">The colour a user gave to the pool or the plot it stands for.</param>
/// <param name="LeadsTo">Where its name leads; null for what the user has no access to.</param>
public sealed record MapBox(string Key, string Name, string Note, MapColumn Column, double Row, Colour? Colour = null, Destination? LeadsTo = null);