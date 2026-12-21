using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Allotment.Infrastructure.Rates;

/// <summary>
/// Reads the European Central Bank's daily file of euro reference rates: an element with the day in its
/// <c>time</c> attribute, and in it one element for each currency with its <c>currency</c> and its <c>rate</c>.
/// </summary>
public static class EcbRatesFile
{
    /// <summary>
    /// The rates of the file's day. Throws <see cref="FormatException"/> when the file is not XML, names no
    /// day or holds a rate that is not a number above zero.
    /// </summary>
    public static DailyRates Parse(string xml)
    {
        ArgumentNullException.ThrowIfNull(xml);

        XDocument document;

        try
        {
            document = XDocument.Parse(xml);
        }
        catch (XmlException exception)
        {
            throw new FormatException("The file of rates is not XML.", exception);
        }

        // The elements are found by their attributes, whatever namespace the file puts them in.
        var day = document.Descendants().FirstOrDefault(element => element.Attribute("time") is not null)
            ?? throw new FormatException("The file of rates names no day: no element has a time attribute.");

        if (!DateOnly.TryParseExact(day.Attribute("time")?.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            throw new FormatException($"The file of rates has the day '{day.Attribute("time")?.Value}', which is not a date as 2027-01-31.");
        }

        var perEuro = new Dictionary<string, decimal>(StringComparer.Ordinal);

        foreach (var element in day.Elements())
        {
            var currency = element.Attribute("currency")?.Value;
            var text = element.Attribute("rate")?.Value;

            if (currency is null || !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate) || rate <= 0)
            {
                throw new FormatException($"The file of rates has the rate '{text}' for '{currency}', which is not a number above zero.");
            }

            perEuro[currency] = rate;
        }

        return new DailyRates(date, perEuro);
    }
}