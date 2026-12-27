namespace Allotment.Core;

/// <summary>
/// A pool as a row names it, read for a user who has access to it: its name, its colour, for its folder, and
/// its currency, which an amount at its end is in. A pool the user has no access to is never one: of such a
/// pool a page says "another pool" and no more (D66).
/// </summary>
public sealed record NamedPool(int Id, string Name, string Currency, Colour? Colour);