using Allotment.Core;

namespace Allotment.Infrastructure.Statements;

/// <summary>
/// The readers of statement files, one for each bank's format (D41): finds the one a file belongs to and reads
/// the file with it.
/// </summary>
public sealed class StatementReaders(IEnumerable<IStatementReader> readers)
{
    private readonly IStatementReader[] _readers = [.. readers];

    /// <summary>
    /// The files that are read, each as the bank's name with what the bank calls the file.
    /// </summary>
    public IReadOnlyList<string> KnownFiles => [.. _readers.Select(known => $"{known.Name} ({known.Export})")];

    /// <summary>
    /// The statement in the file. Throws <see cref="FormatException"/> when no reader knows the file, with the
    /// files that are read in its message, or when the file's reader finds a row it cannot read.
    /// </summary>
    public Statement Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var reader = _readers.FirstOrDefault(candidate => candidate.Reads(text))
            ?? throw new FormatException($"This is not a statement file that is read here. What is read: {string.Join("; ", KnownFiles)}.");

        return reader.Read(text);
    }

    /// <summary>
    /// The statement in the file as its bytes, which <see cref="StatementText"/> turns into text first.
    /// </summary>
    public Statement Read(byte[] file) => Read(StatementText.Of(file));
}