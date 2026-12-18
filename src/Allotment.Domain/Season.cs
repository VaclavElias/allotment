namespace Allotment.Domain;

/// <summary>
/// The look of the park. Automatic follows the site's choice and None turns the artwork off.
/// </summary>
public enum Season
{
    Automatic,
    Spring,
    Summer,
    Autumn,
    FirstSnow,
    None
}