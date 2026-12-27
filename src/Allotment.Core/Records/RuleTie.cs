namespace Allotment.Core;

/// <summary>
/// Two rules of a pool that find the same record by phrases as long and lead to different places: only their
/// order in the pool says that the one of <paramref name="TakingId"/> takes it and the other does not.
/// </summary>
/// <param name="TakingId">The rule that takes the record, the first of the two in the pool.</param>
/// <param name="TakingPhrase">The phrase the taking rule found the record by.</param>
/// <param name="OtherId">The rule that found the record as well and does not get it.</param>
/// <param name="OtherPhrase">The phrase the other rule found the record by.</param>
/// <param name="Description">The description of a record both find, the first that was seen.</param>
/// <param name="Records">How many records the two rules both find in this way.</param>
public sealed record RuleTie(int TakingId, string TakingPhrase, int OtherId, string OtherPhrase, string Description, int Records);