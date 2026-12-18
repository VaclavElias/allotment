namespace Allotment.Web.Components.Shared;

/// <summary>
/// How one of Allotment's colours is shown: the theme class that paints it and the name a person reads.
/// </summary>
public static class ColourExtensions
{
    /// <summary>
    /// The colour's name in the stylesheet, such as "leaf": of its ramp, of its theme and of its main-colour rule.
    /// </summary>
    public static string Key(this Colour colour) => colour.ToString().ToLowerInvariant();

    /// <summary>
    /// The theme class for the colour, its own and not a role's: it stays that colour whatever the roles follow.
    /// <c>npm run css</c> fails when <c>Styles/custom.scss</c> has no theme for a colour.
    /// </summary>
    public static string ThemeClass(this Colour colour) => $"theme-{colour.Key()}";

    public static string DisplayName(this Colour colour) => colour switch
    {
        Colour.Leaf => "Orange",
        Colour.Plane => "Gold",
        Colour.Canopy => "Lime",
        Colour.Park => "Green",
        Colour.Pond => "Teal",
        Colour.Sky => "Sky blue",
        Colour.River => "Blue",
        Colour.Dusk => "Indigo",
        Colour.Heather => "Purple",
        Colour.Rose => "Pink",
        Colour.Ivy => "Red",
        Colour.Brick => "Brick",
        Colour.Slate => "Slate",
        _ => colour.ToString()
    };
}