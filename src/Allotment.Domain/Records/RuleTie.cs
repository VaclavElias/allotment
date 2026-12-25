namespace Allotment.Domain.Records;

/// <summary>
/// Two rules of a pool that find the same record by phrases as long and lead to different places: only their
/// order in the pool says that <paramref name="Taking"/> takes it and <paramref name="Other"/> does not.
/// </summary>
/// <param name="Taking">The rule that takes the record, the first of the two in the pool.</param>
/// <param name="TakingPhrase">The phrase the taking rule found the record by.</param>
/// <param name="Other">The rule that found the record as well and does not get it.</param>
/// <param name="OtherPhrase">The phrase the other rule found the record by.</param>
/// <param name="Description">The description of a record both find, the first that was seen.</param>
/// <param name="Records">How many records the two rules both find in this way.</param>
public sealed record RuleTie(RecordRule Taking, string TakingPhrase, RecordRule Other, string OtherPhrase, string Description, int Records);