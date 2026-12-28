namespace Allotment.Core;

/// <summary>
/// Reads one bank's statement file (D41). A format has a reader of its own, and <c>StatementReaders</c>
/// finds the one a file belongs to. The contract is written here and implemented in
/// <c>Allotment.Infrastructure</c>, a class for each bank's file, which references this project for it: what
/// a reader gives is looked at here and in the services with no knowledge of a bank's file.
/// </summary>
public interface IStatementReader
{
    /// <summary>
    /// The bank's name, which an import is stored with: "Lloyds Bank".
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Which of the bank's files this is, as the bank calls it, for the message that says what is read.
    /// </summary>
    string Export { get; }

    /// <summary>
    /// Whether the file is this reader's, by its first line.
    /// </summary>
    bool Reads(string text);

    /// <summary>
    /// The statement in the file. Throws <see cref="FormatException"/>, with the row in its message, when the
    /// file is not this reader's or a row has a date or an amount that cannot be read.
    /// </summary>
    Statement Read(string text);
}