using Allotment.Domain;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Allotment.Infrastructure;

/// <summary>
/// Stores a month as the date of its first day.
/// </summary>
public class MonthConverter() : ValueConverter<Month, DateOnly>(month => month.FirstDay, date => Month.Of(date));