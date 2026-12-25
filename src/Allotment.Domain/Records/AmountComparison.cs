namespace Allotment.Domain.Records;

/// <summary>
/// How a search sets a record's amount against the amount typed: "=", ">", ">=", "&lt;" or "&lt;=".
/// </summary>
public enum AmountComparison
{
    Equal,
    More,
    AtLeast,
    Less,
    AtMost
}