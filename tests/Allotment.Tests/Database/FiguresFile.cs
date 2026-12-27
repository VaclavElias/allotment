namespace Allotment.Tests.Database;

/// <summary>
/// What is written down under <c>Figures/</c>, a file for each result: the figures the sums gave and the names
/// a person was handed when the file was last agreed to. A test says the lines of today
/// (<see cref="FigureLines"/>, <see cref="HandedLines"/>) and <see cref="ShouldSay"/> compares them with the file.
/// Where they differ the test fails and leaves what it got beside the test's binaries, as <c>name.actual.txt</c>.
/// A figure that was meant to move is looked at there and copied over the file under <c>Figures/</c> by hand,
/// in the change that moved it: nothing here writes to the repository.
/// </summary>
public static class FiguresFile
{
    private static readonly string _folder = Path.Combine(AppContext.BaseDirectory, "Figures");

    public static void ShouldSay(string name, IEnumerable<string> lines)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(lines);

        var said = lines.ToList();
        var file = Path.Combine(_folder, $"{name}.txt");
        var written = File.Exists(file) ? File.ReadAllLines(file) : [];

        if (said.SequenceEqual(written)) return;

        var got = Path.Combine(_folder, $"{name}.actual.txt");

        Directory.CreateDirectory(_folder);
        File.WriteAllText(got, string.Join("\r\n", said));

        var first = Enumerable.Range(0, Math.Max(said.Count, written.Length)).First(index => index >= said.Count || index >= written.Length || said[index] != written[index]);

        Assert.Fail($"""
            Figures/{name}.txt and what the test got differ, first at line {first + 1}.
              Written down: {(first < written.Length ? written[first] : "(no such line)")}
              Got:          {(first < said.Count ? said[first] : "(no such line)")}
            All of what it got is in {got}.
            If this change was meant to move it, copy that file over tests/Allotment.Tests/Figures/{name}.txt and say in the handoff which figures moved. If not, the change broke a sum.
            """);
    }
}