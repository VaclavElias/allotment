using System.Text;

namespace Allotment.Infrastructure.Statements;

/// <summary>
/// Turns a statement file's bytes into text, which a reader takes. A file says its encoding with a byte order
/// mark or has none: one without is UTF-8, and where its bytes are not, it is read as Windows-1250, in which a
/// bank of central Europe writes a file that is not UTF-8.
/// </summary>
public static class StatementText
{
    private const int CentralEuropeanCodePage = 1250;

    private static readonly UTF8Encoding _strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// The file's text, without its byte order mark.
    /// </summary>
    public static string Of(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);

        foreach (var encoding in new Encoding[] { Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode })
        {
            var mark = encoding.GetPreamble();

            if (file.AsSpan().StartsWith(mark)) return encoding.GetString(file, mark.Length, file.Length - mark.Length);
        }

        try
        {
            return _strictUtf8.GetString(file);
        }
        catch (DecoderFallbackException)
        {
            // The provider is asked for the code page itself, so nothing is registered for the whole process.
            var centralEuropean = CodePagesEncodingProvider.Instance.GetEncoding(CentralEuropeanCodePage) ?? Encoding.Latin1;

            return centralEuropean.GetString(file);
        }
    }
}