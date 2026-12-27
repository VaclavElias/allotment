namespace Allotment.Core;

/// <summary>
/// Something the money of a drawing of a flow comes from or goes to, with its amount in the drawing's
/// currency. It says what it is and where its name leads; the icon, the address and the colours are the web
/// project's to choose (D60).
/// </summary>
/// <param name="Key">What tells the part from the others of its side.</param>
/// <param name="Name">What it is called beside its band.</param>
/// <param name="Amount">Its amount, above zero.</param>
/// <param name="Kind">What it stands for.</param>
/// <param name="Colour">The colour a user gave to what it stands for.</param>
/// <param name="LeadsTo">Where its name leads; null for a name that leads nowhere.</param>
/// <param name="Other">The same money in another pool's currency, which stands in brackets after the amount.</param>
public sealed record FlowPart(string Key, string Name, decimal Amount, FlowKind Kind, Colour? Colour = null, Destination? LeadsTo = null, Money? Other = null);