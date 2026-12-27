namespace Allotment.Tests.Core;

/// <summary>
/// The address of a pool's page: what <see cref="PoolAddress"/> writes it reads back, an address written
/// before is still read, and each tab says only what it reads (D59).
/// </summary>
public class PoolAddressTests
{
    private static readonly Period _march = Period.Of(new Month(2027, 3));

    [Fact]
    public void TheMonths_AreThePageItself_AndEveryOtherTabIsNamed()
    {
        PoolAddress.Of(4).Should().Be("pools/4");
        PoolAddress.Of(4, PoolTab.Lines).Should().Be("pools/4?tab=lines");
        PoolAddress.Of(4, PoolTab.Allotments).Should().Be("pools/4?tab=allotments");

        foreach (var tab in Enum.GetValues<PoolTab>())
        {
            Read(PoolAddress.Of(4, tab)).Should().Be(new PoolAddress(4, tab));
        }
    }

    [Fact]
    public void AnAddress_SaysOnlyWhatItsTabReads()
    {
        new PoolAddress(4, PoolTab.Flow) { IsReal = true, Period = _march, Order = PlotOrder.Total }.ToString().Should().Be("pools/4?tab=flow&view=real&of=2027-03");
        new PoolAddress(4, PoolTab.Flow) { Period = _march }.ToString().Should().Be("pools/4?tab=flow&of=2027-03", "the plan's drawing has a month of its own too");
        new PoolAddress(4) { IsReal = true, Period = Period.OfYear(2026), Order = PlotOrder.OverPlan }.ToString().Should().Be("pools/4?view=real&of=2026&sort=over");
        new PoolAddress(4) { Period = _march, Order = PlotOrder.Name }.ToString().Should().Be("pools/4", "the plan's months start from this month, in no order");
        new PoolAddress(4, PoolTab.Lines) { IsReal = true, Period = _march, Order = PlotOrder.Name, Find = "rent", PlotId = 12 }.ToString().Should().Be("pools/4?tab=lines");
        new PoolAddress(4, PoolTab.Records) { IsReal = true, Period = _march }.ToString().Should().Be("pools/4?tab=records");
    }

    [Fact]
    public void TheCurrency_GoesWithEveryTab()
    {
        new PoolAddress(4) { In = "GBP" }.ToString().Should().Be("pools/4?in=GBP");
        new PoolAddress(4, PoolTab.Plots) { In = "GBP" }.ToString().Should().Be("pools/4?tab=plots&in=GBP");
        Read("pools/4?tab=flow&in=GBP").In.Should().Be("GBP");
        Read("pools/4?in=%20").In.Should().BeNull();
    }

    [Fact]
    public void WhatIsWritten_IsReadBack()
    {
        PoolAddress[] addresses =
        [
            new(4),
            new(4, PoolTab.Flow) { IsReal = true, Period = _march, In = "GBP" },
            new(4, PoolTab.Flow) { Period = Period.OfYear(2027) },
            new(4) { IsReal = true, Period = Period.OfYear(2026), Order = PlotOrder.OverPlan },
            new(4) { IsReal = true, Order = PlotOrder.Plan, In = "EUR" },
            new(4, PoolTab.Records) { PlotId = 12, Find = "date:2027" },
            new(4, PoolTab.Records) { Find = "plot:eating-out > 500 café & co a+b 100%" },
            new(31, PoolTab.Rules)
        ];

        foreach (var address in addresses)
        {
            Read(address.ToString()).Should().Be(address);
        }
    }

    [Fact]
    public void ASearch_IsEscaped_SoItIsOnePartOfTheAddress()
    {
        new PoolAddress(4, PoolTab.Records) { Find = "plot:eating-out date:2027" }.ToString().Should().Be("pools/4?tab=records&find=plot%3Aeating-out%20date%3A2027");
        new PoolAddress(4, PoolTab.Records) { Find = "a&in=USD" }.ToString().Should().Be("pools/4?tab=records&find=a%26in%3DUSD");
        Read("pools/4?tab=records&find=a%26in%3DUSD").In.Should().BeNull("what is searched for says nothing of the currency");
    }

    [Fact]
    public void AnAddressWrittenBefore_IsStillRead()
    {
        // A link from a figure named its plot in the search, which a search that is typed still does.
        var old = Read("pools/4?tab=records&find=plot%3Aeating-out%20date%3A2027");

        (old.Tab, old.Find, old.PlotId).Should().Be((PoolTab.Records, "plot:eating-out date:2027", (int?)null));
        Read("pools/4?tab=records&find=plot:eating-out+date:2027").Find.Should().Be("plot:eating-out date:2027", "a plus is a space, as a browser writes one");
        Read("pools/4?tab=months&view=real&of=2026&sort=total").Should().Be(new PoolAddress(4) { IsReal = true, Period = Period.OfYear(2026), Order = PlotOrder.Total });
        Read("/pools/4?tab=FLOW&view=REAL#top").Should().Be(new PoolAddress(4, PoolTab.Flow) { IsReal = true });
    }

    [Fact]
    public void WhatCannotBeRead_IsLeftOut()
    {
        Read("pools/4?tab=nothing").Should().Be(new PoolAddress(4));
        Read("pools/4?tab=flow&of=9999").Period.Should().BeNull("the year 9999 has no month after its December");
        Read("pools/4?tab=flow&of=2027-13").Period.Should().BeNull();
        Read("pools/4?view=real&sort=sideways").Order.Should().Be(PlotOrder.Added);
        Read("pools/4?tab=records&plot=twelve").PlotId.Should().BeNull();
        Read("pools/4?tab=records&plot=-3").PlotId.Should().BeNull();
        Read("pools/4?tab=records&plot=0").PlotId.Should().BeNull();
        Read("pools/4?tab=records&find=%20").Find.Should().BeNull();
        Read("pools/4?tab=lines&plot=12&find=rent").Should().Be(new PoolAddress(4, PoolTab.Lines), "only the Records tab has a plot and a search");
        Read("pools/4?tab=flow&tab=lines").Tab.Should().Be(PoolTab.Flow, "the first of a name counts");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("overview")]
    [InlineData("plots/12")]
    [InlineData("pools")]
    [InlineData("pools/four")]
    [InlineData("pools/4/more")]
    [InlineData("pools/-4")]
    public void TheAddressOfAnythingElse_IsNoPoolsAddress(string? address)
    {
        PoolAddress.Parse(address).Should().BeNull();
    }

    [Fact]
    public void AnotherPool_IsShownTheSameWay_WithoutWhatIsThePoolsOwn()
    {
        Read("pools/4?view=real&of=2026&sort=total&in=GBP").InPool(7).ToString().Should().Be("pools/7?view=real&of=2026&sort=total");
        Read("pools/4?tab=flow&view=real&of=2027-03").InPool(7).ToString().Should().Be("pools/7?tab=flow&view=real&of=2027-03");
        Read("pools/4?tab=records&plot=12&find=rent&in=GBP").InPool(7).ToString().Should().Be("pools/7?tab=records", "a search and a plot are the pool's own");
        Read("pools/4").InPool(7).ToString().Should().Be("pools/7");
    }

    [Fact]
    public void AFiguresRecords_NameThePlotByItsId_AndTheYearInTheSearch()
    {
        PoolAddress.OfRecords(4, 12).Should().Be("pools/4?tab=records&plot=12");
        PoolAddress.OfRecords(4, 12, Period.OfYear(2027)).Should().Be("pools/4?tab=records&plot=12&find=date%3A2027");
        PoolAddress.OfRecords(4, 12, _march).Should().Be("pools/4?tab=records&plot=12&find=date%3A2027-03");

        var read = Read(PoolAddress.OfRecords(4, 12, Period.OfYear(2027)));

        (read.PlotId, read.Find).Should().Be((12, "date:2027"));
    }

    [Fact]
    public void ATabAndAnOrder_AreCalledAsAnAddressCallsThem()
    {
        PoolAddress.KeyOf(PoolTab.Allotments).Should().Be("allotments");
        PoolAddress.TabOf("Allotments").Should().Be(PoolTab.Allotments);
        PoolAddress.TabOf(null).Should().Be(PoolTab.Months);
        PoolAddress.KeyOf(PlotOrder.Added).Should().BeNull();
        PoolAddress.KeyOf(PlotOrder.OverPlan).Should().Be("over");
        PoolAddress.OrderOf("PLAN").Should().Be(PlotOrder.Plan);
        PoolAddress.OrderOf(null).Should().Be(PlotOrder.Added);
    }

    // The address a text is, which the test says is a pool's.
    private static PoolAddress Read(string address) => PoolAddress.Parse(address) ?? throw new InvalidOperationException($"\"{address}\" is not read as the address of a pool's page.");
}