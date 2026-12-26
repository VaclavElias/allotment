namespace Allotment.Services;

/// <summary>
/// What uses a plot, as far as the user sees it: the commitments that go out of it, the allotments that give
/// to it, and the records that are given to it or pay a commitment out of it.
/// </summary>
public readonly record struct PlotUse(int Commitments, int Allotments, int Records)
{
    /// <summary>
    /// True for a plot nothing is planned for and no record is given to.
    /// </summary>
    public bool IsNone => Commitments == 0 && Allotments == 0 && Records == 0;
}