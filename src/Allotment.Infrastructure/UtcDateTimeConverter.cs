using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Allotment.Infrastructure;

/// <summary>
/// Stores a <see cref="DateTime"/> as UTC and reads it back marked as UTC, since <c>datetime2</c> keeps no kind.
/// </summary>
public class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value.ToUniversalTime(),
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));