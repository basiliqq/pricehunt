using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace PriceHunt.Infrastructure.Persistence.Converters;

/// <summary>
/// Stores money as a whole number of cents.
/// </summary>
/// <remarks>
/// SQLite has no decimal type. Integer minor units are exact, and they sort and index natively, so ordering the
/// history by price is done by the database rather than by a registered function or in memory.
/// </remarks>
internal sealed class CentsConverter : ValueConverter<decimal, long>
{
    private const decimal CentsPerUnit = 100m;

    public CentsConverter()
        : base(
            amount => decimal.ToInt64(decimal.Round(amount * CentsPerUnit, MidpointRounding.AwayFromZero)),
            cents => cents / CentsPerUnit)
    {
    }
}
