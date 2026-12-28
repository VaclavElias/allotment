namespace Allotment.Tests.Core;

/// <summary>
/// What the Flow and the Months tabs of a pool's page showed last, and the address that leads back to it.
/// </summary>
public class PoolTabsShownTests
{
    private static readonly Period _march = Period.Of(new Month(2027, 3));

    [Fact]
    public void ATab_KeepsWhatItsAddressAskedFor_AndTheOtherTabKeepsItsOwn()
    {
        var shown = new PoolTabsShown()
            .Following(Read("pools/4?tab=flow&view=real&of=2027-03"))
            .Following(Read("pools/4?view=real&of=2026&sort=over"));

        shown.Should().Be(new PoolTabsShown { FlowIsReal = true, FlowOf = _march, MonthsIsReal = true, MonthsOf = Period.OfYear(2026), Order = PlotOrder.OverPlan });
        shown.Following(Read("pools/4?tab=lines")).Should().Be(shown, "another tab says nothing of the two");
    }

    [Fact]
    public void ThePlanAlone_SaysNothingOfTheOrder_AndHasNoYear()
    {
        var shown = new PoolTabsShown().Following(Read("pools/4?view=real&of=2026&sort=name")).Following(Read("pools/4"));

        shown.Should().Be(new PoolTabsShown { Order = PlotOrder.Name });
    }

    [Fact]
    public void AnotherPool_KeepsTheOrderAndTheRowsOfTheIncomes_AndNothingElse()
    {
        var shown = new PoolTabsShown { FlowIsReal = true, FlowOf = _march, MonthsIsReal = true, MonthsOf = Period.OfYear(2026), Order = PlotOrder.Total, ShowsIncomes = true };

        shown.InAnotherPool().Should().Be(new PoolTabsShown { Order = PlotOrder.Total, ShowsIncomes = true });
    }

    [Fact]
    public void TheAddressOfATab_LeadsBackToWhatItShowedLast()
    {
        var shown = new PoolTabsShown { FlowIsReal = true, FlowOf = _march, MonthsIsReal = true, MonthsOf = Period.OfYear(2026), Order = PlotOrder.Total };

        shown.AddressOf(4, PoolTab.Flow).ToString().Should().Be("pools/4?tab=flow&view=real&of=2027-03");
        shown.AddressOf(4, PoolTab.Months).ToString().Should().Be("pools/4?view=real&of=2026&sort=total");
        shown.AddressOf(4, PoolTab.Lines).ToString().Should().Be("pools/4?tab=lines", "an address says only what its tab reads");
        (shown.AddressOf(4, PoolTab.Flow) with { IsReal = false, In = "GBP" }).ToString().Should().Be("pools/4?tab=flow&of=2027-03&in=GBP");
        new PoolTabsShown().AddressOf(4, PoolTab.Months).ToString().Should().Be("pools/4");
    }

    private static PoolAddress Read(string address) => PoolAddress.Parse(address) ?? throw new InvalidOperationException($"\"{address}\" is not read as the address of a pool's page.");
}