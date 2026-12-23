namespace Allotment.Services;

/// <summary>
/// A statement file that is not read into an account, with the reason as its message, which a dialog shows:
/// no reader knows the file, a row of it cannot be read, it is another account's, or it is too large.
/// </summary>
public class StatementRefusedException : Exception
{
    public StatementRefusedException(string message)
        : base(message)
    {
    }

    public StatementRefusedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}