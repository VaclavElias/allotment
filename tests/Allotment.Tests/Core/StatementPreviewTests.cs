namespace Allotment.Tests.Core;

public class StatementPreviewTests
{
    private static readonly StatementRow _cafe = new(new DateOnly(2027, 1, 12), "DEB", "RIVER CAFE", -17m, 295.97m);
    private static readonly StatementRow _grocer = new(new DateOnly(2027, 1, 13), "DEB", "CORNER GROCER", -4.34m, 291.63m);
    private static readonly StatementPreview _shown = new("Made-up Bank", 2, _cafe.Date, _grocer.Date, [_cafe, _grocer], [41, null], 312.97m, 291.63m, true);

    [Fact]
    public void APreview_CountsTheRowsATypedRecordTakes()
    {
        _shown.Typed.Should().Be(1);
        (_shown with { TypedIds = [null, null] }).Typed.Should().Be(0);
    }

    [Fact]
    public void TwoPreviews_AreTheSame_WhenStoringWouldDoTheSame()
    {
        var readAgain = new StatementPreview("Made-up Bank", 2, _cafe.Date, _grocer.Date, [_cafe with { }, _grocer with { }], [41, null], 312.97m, 291.63m, true);

        _shown.IsSameAs(readAgain).Should().BeTrue("the same rows, the same typed record and the same balances");
        _shown.IsSameAs(_shown).Should().BeTrue();
    }

    [Fact]
    public void TwoPreviews_Differ_WhenTheRowsTheTypedRecordsOrTheBalancesDo()
    {
        StatementPreview[] others =
        [
            _shown with { NewRows = [_cafe], TypedIds = [41] },
            _shown with { NewRows = [_grocer, _cafe] },
            _shown with { NewRows = [_cafe, _grocer with { Amount = -4.35m }] },
            _shown with { TypedIds = [null, null] },
            _shown with { TypedIds = [42, null] },
            _shown with { TypedIds = [null, 41] },
            _shown with { HoldsNow = 300m },
            _shown with { HoldsAfter = 300m },
            _shown with { SaysBalance = false }
        ];

        foreach (var other in others)
        {
            _shown.IsSameAs(other).Should().BeFalse();
            other.IsSameAs(_shown).Should().BeFalse();
        }
    }
}