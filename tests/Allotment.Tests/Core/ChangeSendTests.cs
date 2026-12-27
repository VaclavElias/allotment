namespace Allotment.Tests.Core;

/// <summary>
/// What the save of every dialog does (D60): it sends a change once, shows what the change said where the
/// dialog must stay, and says that the dialog can close where the change is stored.
/// </summary>
public class ChangeSendTests
{
    [Theory]
    [InlineData(ChangeOutcome.Stored)]
    [InlineData(ChangeOutcome.Unchanged)]
    [InlineData(ChangeOutcome.ReadOnly)]
    public async Task AChangeWithNothingToSay_ClosesTheDialog(ChangeOutcome outcome)
    {
        var save = new ChangeSend();
        var result = outcome switch
        {
            ChangeOutcome.Stored => ChangeResult.Stored,
            ChangeOutcome.Unchanged => ChangeResult.Unchanged,
            _ => ChangeResult.ReadOnly
        };

        (await save.SendAsync(() => Task.FromResult(result))).Should().BeTrue();

        save.Said.Should().BeNull();
        save.IsSending.Should().BeTrue("the dialog is closing, and a further Enter sends nothing");
        (await save.SendAsync(() => throw new InvalidOperationException("A second change was sent."))).Should().BeFalse();
    }

    [Fact]
    public async Task ARefusal_IsSaid_AndTheDialogStays_ReadyForAnotherTry()
    {
        var save = new ChangeSend();

        (await save.SendAsync(() => Task.FromResult(ChangeResult.Refused("A plot has one rule for its needs.")))).Should().BeFalse();

        save.Said.Should().Be("A plot has one rule for its needs.");
        save.IsSending.Should().BeFalse();

        save.Clear();
        save.Said.Should().BeNull("what was said of one choice is not said of another");

        (await save.SendAsync(() => Task.FromResult(ChangeResult.Stored))).Should().BeTrue();
        save.Said.Should().BeNull();
    }

    [Fact]
    public async Task EnterPressedAgainWhileAChangeIsOnItsWay_SendsNothing()
    {
        var save = new ChangeSend();
        var answer = new TaskCompletionSource<ChangeResult>();
        var sent = 0;

        Task<ChangeResult> Change()
        {
            sent++;

            return answer.Task;
        }

        var first = save.SendAsync(Change);

        save.IsSending.Should().BeTrue();
        (await save.SendAsync(Change)).Should().BeFalse();

        answer.SetResult(ChangeResult.Stored);

        (await first).Should().BeTrue();
        sent.Should().Be(1);
    }

    [Fact]
    public async Task WhatWasChangedMeanwhile_OrIsGone_IsReadAgainBehindTheDialog_BeforeItIsSaid()
    {
        var save = new ChangeSend();
        var readAgain = 0;

        Task ReadAgain()
        {
            save.Said.Should().BeNull("the list is read before the sentence is shown");
            readAgain++;

            return Task.CompletedTask;
        }

        (await save.SendAsync(() => Task.FromResult(ChangeResult.ChangedMeanwhile), ReadAgain)).Should().BeFalse();
        save.Said.Should().Be(ChangeText.ChangedMeanwhile);

        (await save.SendAsync(() => Task.FromResult(ChangeResult.Gone), ReadAgain)).Should().BeFalse();
        save.Said.Should().Be(ChangeText.Gone);

        (await save.SendAsync(() => Task.FromResult(ChangeResult.Refused("No.")), ReadAgain)).Should().BeFalse();
        (await save.SendAsync(() => Task.FromResult(ChangeResult.Stored), ReadAgain)).Should().BeTrue();

        readAgain.Should().Be(2, "a refusal and a change that is stored leave the list as it is");
    }

    [Fact]
    public async Task AChangeOfSeveralRecords_SaysHowManyWereLeft_AndTheDialogStays()
    {
        var save = new ChangeSend();
        var readAgain = 0;

        Task ReadAgain()
        {
            readAgain++;

            return Task.CompletedTask;
        }

        (await save.SendAsync(() => Task.FromResult(ChangeResult.Of(3, 2)), ReadAgain, ChangeText.OfRecords)).Should().BeFalse();

        save.Said.Should().StartWith("The rest is stored, but 2 records were left as before");
        readAgain.Should().Be(1);

        (await new ChangeSend().SendAsync(() => Task.FromResult(ChangeResult.Of(3, 2)))).Should().BeTrue("a dialog that says nothing of the records left closes");
        (await new ChangeSend().SendAsync(() => Task.FromResult(ChangeResult.Of(3, 0)), say: ChangeText.OfRecords)).Should().BeTrue();
    }

    [Fact]
    public async Task AChangeThatThrows_LeavesTheDialogReadyForAnotherTry()
    {
        var save = new ChangeSend();
        var send = () => save.SendAsync(() => throw new InvalidOperationException("The database is away."));

        await send.Should().ThrowAsync<InvalidOperationException>();

        save.IsSending.Should().BeFalse();
        (await save.SendAsync(() => Task.FromResult(ChangeResult.Stored))).Should().BeTrue();
    }
}