namespace Allotment.Domain;

/// <summary>
/// Allotment's colours, by the names <c>Styles/custom.scss</c> gives their ramps, in the order of the colour wheel.
/// Stored by name, never as a value, so a colour follows the light and dark modes and the order can change.
/// </summary>
public enum Colour
{
    Leaf,
    Plane,
    Canopy,
    Park,
    Pond,
    Sky,
    River,
    Dusk,
    Heather,
    Rose,
    Ivy,
    Brick,
    Slate
}