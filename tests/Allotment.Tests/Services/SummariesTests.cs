namespace Allotment.Tests.Services;

/// <summary>
/// What <see cref="Summaries"/> says of a record's parts: what each comes to among all of them, and of these
/// the ones of plots the user sees. Which plots those are is asked of the database in <see cref="AccessTests"/>.
/// </summary>
public class SummariesTests
{
    private static readonly NamedPlot _car = new(1, 10, "Car", "Everyday", null);
    private static readonly NamedPlot _house = new(2, 20, "House", "Together", Colour.Pond);

    [Fact]
    public void TheParts_AddUpToTheRecord_InTheOrderOfThePlots_WhicheverWayTheyWereRead()
    {
        var seen = new Dictionary<int, NamedPlot> { [_car.Id] = _car, [_house.Id] = _house };

        var parts = Summaries.PartsOf(-45.01m, "GBP", new Dictionary<int, decimal> { [_house.Id] = 1m, [_car.Id] = 1m }, seen);

        parts.Select(part => (part.Plot, part.Parts, part.Amount)).Should().Equal((_car, 1m, -22.51m), (_house, 1m, -22.50m));
        parts.Sum(part => part.Amount).Should().Be(-45.01m);
    }

    [Fact]
    public void APartOfAPlotTheUserDoesNotSee_IsLeftOut_AndTheOthersComeToWhatTheyDidAmongAll()
    {
        var seen = new Dictionary<int, NamedPlot> { [_house.Id] = _house };

        var parts = Summaries.PartsOf(-45.01m, "GBP", new Dictionary<int, decimal> { [_car.Id] = 1m, [_house.Id] = 1m }, seen);

        // House is not given the whole record because Car is out of sight.
        parts.Select(part => (part.PlotId, part.Amount)).Should().Equal((_house.Id, -22.50m));
        Summaries.PartsOf(-45.01m, "GBP", new Dictionary<int, decimal> { [_car.Id] = 1m }, seen).Should().BeEmpty();
        Summaries.PartsOf(-45.01m, "GBP", new Dictionary<int, decimal>(), seen).Should().BeEmpty();
    }
}