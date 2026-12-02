using PriceHunt.Application.Abstractions;
using PriceHunt.Application.Common;
using PriceHunt.Domain.Searches;

namespace PriceHunt.Application.History;

internal sealed class PriceHistoryService(IPriceHistoryReader reader) : IPriceHistoryService
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int MaxPage = 100_000;

    // Keeps date arithmetic away from the edges of what DateTimeOffset can represent.
    private static readonly DateOnly EarliestDate = new(1970, 1, 1);
    private static readonly DateOnly LatestDate = new(2999, 12, 31);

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

        ValidateDate(query.StartDate, "startDate", "Start date", errors);
        ValidateDate(query.EndDate, "endDate", "End date", errors);
        if (query.StartDate > query.EndDate)
        {
            errors.Add("endDate", "End date must not be earlier than the start date.");
        }

        var zone = ResolveTimeZone(query.TimeZone, errors);
        var fromLocation = NormalizeLocation(query.FromLocation, "fromLocation", "From location", errors);
        var toLocation = NormalizeLocation(query.ToLocation, "toLocation", "To location", errors);

        errors.ThrowIfAny();

        var (from, until) = LocalDays.ToInterval(query.StartDate, query.EndDate, zone);

        return new PriceHistoryFilter(
            from,
            until,
            SupplierIds: [.. (query.SupplierIds ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal)],
            fromLocation,
            toLocation,
            Statuses: [.. (query.Statuses ?? []).Distinct()],
            query.SortBy ?? HistorySortField.Date,
            query.SortDirection ?? SortDirection.Desc,
            page,
            pageSize);
    }

    private static void ValidateDate(DateOnly? date, string field, string label, ValidationErrors errors)
    {
        if (date < EarliestDate || date > LatestDate)
        {
            errors.Add(field, $"{label} must be between {EarliestDate:yyyy-MM-dd} and {LatestDate:yyyy-MM-dd}.");
        }
    }

    private static TimeZoneInfo ResolveTimeZone(string? timeZoneId, ValidationErrors errors)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return TimeZoneInfo.Utc;
        }

        if (TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId.Trim(), out var zone))
        {
            return zone;
        }

        errors.Add("timeZone", $"Unknown time zone '{timeZoneId}'. Use an IANA id such as 'Europe/Kyiv'.");
        return TimeZoneInfo.Utc;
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
