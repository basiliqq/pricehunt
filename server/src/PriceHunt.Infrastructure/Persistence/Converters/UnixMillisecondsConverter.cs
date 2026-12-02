using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace PriceHunt.Infrastructure.Persistence.Converters;

/// <summary>
/// Stores an instant as Unix time in milliseconds (UTC).
/// </summary>
/// <remarks>
/// SQLite has no date type, and EF Core cannot translate comparison or ordering of <see cref="DateTimeOffset"/>
/// for it. An integer column sorts, compares and indexes natively, which is exactly what the history query needs.
/// </remarks>
internal sealed class UnixMillisecondsConverter : ValueConverter<DateTimeOffset, long>
{
    public UnixMillisecondsConverter()
        : base(
            instant => instant.ToUnixTimeMilliseconds(),
            milliseconds => DateTimeOffset.FromUnixTimeMilliseconds(milliseconds))
    {
    }
}
