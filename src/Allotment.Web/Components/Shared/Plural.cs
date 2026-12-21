namespace Allotment.Web.Components.Shared;

/// <summary>
/// Says a count in words, as in "no plots", "one plot" and "3 plots".
/// </summary>
internal static class Plural
{
    internal static string Of(int count, string one, string many) => count switch
    {
        0 => $"no {many}",
        1 => $"one {one}",
        _ => $"{count} {many}"
    };
}