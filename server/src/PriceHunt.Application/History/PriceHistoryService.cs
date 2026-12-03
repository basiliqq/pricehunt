using PriceHunt.Application.Abstractions;
using PriceHunt.Application.Common;
using PriceHunt.Domain.Searches;

namespace PriceHunt.Application.History;

internal sealed class PriceHistoryService(IPriceHistoryReader reader) : IPriceHistoryService
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    /// <summary>
    /// The last page that can be asked for. The limit keeps the row offset, <c>(page - 1) * pageSize</c>, far inside
    /// the range of an <see cref="int"/>: 100,000 pages of 100 rows are ten million rows.
    /// </summary>
    public const int MaxPage = 100_000;

    public Task<PagedResult<PriceHistoryItem>> GetAsync(PriceHistoryQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        return reader.GetPageAsync(ToFilter(query), cancellationToken);
    }

    private static PriceHistoryFilter ToFilter(PriceHistoryQuery query)
    {
        var errors = new ValidationErrors();

        var page = query.Page ?? 1;
        if (page is < 1 or > MaxPage)
        {
            errors.Add("page", $"Page must be between 1 and {MaxPage}.");
        }

        var pageSize = query.PageSize ?? DefaultPageSize;
        if (pageSize is < 1 or > MaxPageSize)
        {
            errors.Add("pageSize", $"Page size must be between 1 and {MaxPageSize}.");
        }

        // The period arrives as two instants. Which instants a calendar day covers is decided by whoever knows
        // the user's time zone: the caller. An empty period (both ends equal) is allowed and simply matches nothing.
        if (query.Until < query.From)
        {
            errors.Add("until", "The period must not end before it starts.");
        }

        var fromLocation = NormalizeLocation(query.FromLocation, "fromLocation", "From location", errors);
        var toLocation = NormalizeLocation(query.ToLocation, "toLocation", "To location", errors);

        errors.ThrowIfAny();

        return new PriceHistoryFilter(
            query.From,
            query.Until,
            SupplierIds: [.. (query.SupplierIds ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal)],
            fromLocation,
            toLocation,
            Statuses: [.. (query.Statuses ?? []).Distinct()],
            query.SortBy ?? HistorySortField.Date,
            query.SortDirection ?? SortDirection.Desc,
            page,
            pageSize);
    }

    private static string? NormalizeLocation(string? value, string field, string label, ValidationErrors errors)
    {
        var location = value?.Trim();

        if (string.IsNullOrEmpty(location))
        {
            return null;
        }

        if (location.Length > Search.MaxLocationLength)
        {
            errors.Add(field, $"{label} must be at most {Search.MaxLocationLength} characters long.");
        }

        return location;
    }
}
