using Allotment.Domain.Records;

namespace Allotment.Tests.Domain;

public class StatementRowsTests
{
    private static readonly StatementRow _cafe = new(new DateOnly(2027, 1, 12), "DEB", "RIVER CAFE", -17.00m, 295.97m);
    private static readonly StatementRow _grocer = new(new DateOnly(2027, 1, 13), "DEB", "CORNER GROCER", -4.34m, 291.63m);

    // A statement with no balance: two coffees of one day are then alike in every column.
    private static readonly StatementRow _coffee = new(new DateOnly(2027, 1, 14), null, "COFFEE CART", -3.20m, null);

    [Fact]
    public void AKey_Is64HexadecimalDigits_AndTheSameWheneverTheRowIsReadAgain()
    {
        var again = new StatementRow(new DateOnly(2027, 1, 12), "DEB", "RIVER CAFE", -17m, 295.970m);

        _cafe.Key.Should().MatchRegex("^[0-9A-F]{64}$");
        again.Key.Should().Be(_cafe.Key);
    }

    [Fact]
    public void AKey_ChangesWithEveryColumn()
    {
        StatementRow[] others =
        [
            _cafe with { Date = new DateOnly(2027, 1, 13) },
            _cafe with { BankType = "FPO" },
            _cafe with { BankType = null },
            _cafe with { Description = "RIVER CAFE 2" },
            _cafe with { Amount = 17.00m },
            _cafe with { Balance = 295.98m },
            _cafe with { Balance = null },
            _cafe with { BankType = "DEBRIVER", Description = " CAFE" }
        ];

        others.Select(row => row.Key).Append(_cafe.Key).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void ForAnAccountWithNoRecords_EveryRowIsNew_InTheOrderGiven()
    {
        var added = StatementRows.NewAmong([_cafe, _grocer, _coffee, _coffee], new Dictionary<string, int>());

        added.Should().Equal(_cafe, _grocer, _coffee, _coffee);
    }

    [Fact]
    public void ARowTheAccountHolds_IsPassedOver_SoStatementsThatOverlapAreReadOnce()
    {
        var held = new Dictionary<string, int> { [_cafe.Key] = 1 };

        var added = StatementRows.NewAmong([_cafe, _grocer], held);

        added.Should().Equal(_grocer);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    [InlineData(3, 0)]
    public void OfRowsThatAreAlike_AsManyAreNewAsTheAccountDoesNotHoldYet(int held, int expected)
    {
        var added = StatementRows.NewAmong([_coffee, _grocer, _coffee], new Dictionary<string, int> { [_coffee.Key] = held, [_grocer.Key] = 1 });

        added.Should().HaveCount(expected).And.OnlyContain(row => row == _coffee);
    }

    [Fact]
    public void WhatTheAccountHolds_IsLeftAsItWasGiven()
    {
        var held = new Dictionary<string, int> { [_cafe.Key] = 1 };

        StatementRows.NewAmong([_cafe, _cafe], held);

        held[_cafe.Key].Should().Be(1);
    }

    [Theory]
    [InlineData(8, 1)]
    [InlineData(12, 1)]
    [InlineData(16, 1)]
    [InlineData(7, null)]
    [InlineData(17, null)]
    public void ARecordTypedByHand_IsTheRowsPayment_WhenItsAmountIsTheSameAndItsDayIsNear(int day, int? expected)
    {
        var typed = new TypedRecord(1, new DateOnly(2027, 1, day), -17.00m);

        StatementRows.TypedAmong([_cafe], [typed]).Should().Equal(expected);
    }

    [Fact]
    public void ARecordOfAnotherAmount_OrOfTheOtherDirection_IsNotTheRowsPayment()
    {
        TypedRecord[] typed = [new(1, _cafe.Date, -17.01m), new(2, _cafe.Date, 17.00m)];

        StatementRows.TypedAmong([_cafe], typed).Should().Equal(new int?[] { null });
    }

    [Fact]
    public void OfTypedRecordsThatAreNear_TheNearestDayIsTaken_AndOfTwoAsNearTheEarlier()
    {
        TypedRecord[] typed = [new(1, new DateOnly(2027, 1, 9), -17.00m), new(2, new DateOnly(2027, 1, 13), -17.00m), new(3, new DateOnly(2027, 1, 11), -17.00m)];

        StatementRows.TypedAmong([_cafe], typed).Should().Equal(3);
        StatementRows.TypedAmong([_cafe], typed[..2]).Should().Equal(2);
    }

    [Fact]
    public void ATypedRecord_IsOneRowsOnly_SoRowsThatAreAlikeTakeOneEach()
    {
        TypedRecord[] typed = [new(1, _coffee.Date, -3.20m), new(2, _coffee.Date, -3.20m)];

        StatementRows.TypedAmong([_coffee, _grocer, _coffee, _coffee], typed).Should().Equal(1, null, 2, null);
    }
}