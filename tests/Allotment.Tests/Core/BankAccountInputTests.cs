namespace Allotment.Tests.Core;

/// <summary>
/// What the dialog of an account at a bank sends checks itself (D53): <see cref="BankAccountInput.Refusal"/>.
/// </summary>
public class BankAccountInputTests
{
    private static readonly BankAccountInput _current = new() { Name = "Current", Currency = "GBP", NumberEnd = "5678", Balance = 100m };

    [Fact]
    public void AnAccountThatCanBeStored_IsNotRefused()
    {
        _current.Refusal().Should().BeNull();
        (_current with { Name = "  Current  ", NumberEnd = " 5678 " }).Refusal().Should().BeNull("the blanks around what was typed are taken off");
        (_current with { NumberEnd = null }).Refusal().Should().BeNull();
        (_current with { NumberEnd = "   " }).Refusal().Should().BeNull("nothing typed is no end of a number");
        (_current with { Name = new string('n', BankAccount.NameMaxLength), Balance = -20.03m }).Refusal().Should().BeNull();
    }

    [Fact]
    public void AnAccountThatCannotBeStored_IsRefusedWithItsSentence()
    {
        (_current with { Name = "" }).Refusal().Should().Match("*name of an account*");
        (_current with { Name = "   " }).Refusal().Should().Match("*name of an account*");
        (_current with { Name = new string('n', BankAccount.NameMaxLength + 1) }).Refusal().Should().Match("*name of an account*");
        (_current with { Currency = "XXX" }).Refusal().Should().Match("*'XXX' is not a currency*");
        (_current with { Currency = "gbp" }).Refusal().Should().Match("*'gbp' is not a currency*");
        (_current with { NumberEnd = "123" }).Refusal().Should().Match("*last four digits*");
        (_current with { NumberEnd = "12345" }).Refusal().Should().Match("*last four digits*");
        (_current with { NumberEnd = "12a4" }).Refusal().Should().Match("*last four digits*");
    }

    [Fact]
    public void TheEndOfTheNumber_IsKeptWithoutTheBlanksAroundIt_OrNotAtAll()
    {
        (_current with { NumberEnd = " 5678 " }).KeptNumberEnd.Should().Be("5678");
        (_current with { NumberEnd = "  " }).KeptNumberEnd.Should().BeNull();
        (_current with { NumberEnd = null }).KeptNumberEnd.Should().BeNull();
    }
}