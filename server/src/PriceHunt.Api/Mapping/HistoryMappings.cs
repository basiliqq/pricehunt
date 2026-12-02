using System.Globalization;
using System.Text.Json;
using PriceHunt.Api.Contracts;
using PriceHunt.Application.Common;
using PriceHunt.Application.History;
using PriceHunt.Domain.Searches;

namespace PriceHunt.Api.Mapping;

internal static class HistoryMappings
{
    // Fractional seconds are optional; "K" stands for "Z", an offset such as "+02:00", or nothing at all.
    private const string InstantFormat = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK";

    /// <exception cref="ValidationException">A parameter holds a value that cannot be read as what it stands for.</exception>
    public static PriceHistoryQuery ToQuery(this HistoryRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        var from = ParseInstant(request.From, "from", errors);
        var until = ParseInstant(request.Until, "until", errors);
        var sortBy = ParseName<HistorySortField>(request.SortBy, "sortBy", errors);
        var sortDirection = ParseName<SortDirection>(request.SortDirection, "sortDirection", errors);
        var statuses = (request.Status ?? [])
            .Select(status => ParseName<SupplierResponseStatus>(status, "status", errors))
            .OfType<SupplierResponseStatus>()
            .ToArray();

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        return new PriceHistoryQuery
        {
            From = from,
            Until = until,
            SupplierIds = request.SupplierIds,
            FromLocation = request.FromLocation,
            ToLocation = request.ToLocation,
            Statuses = statuses,
            Page = request.Page,
            PageSize = request.PageSize,
            SortBy = sortBy,
            SortDirection = sortDirection,
        };
    }

    public static PagedResponse<HistoryItemDto> ToResponse(this PagedResult<PriceHistoryItem> page) =>
        new([.. page.Items.Select(ToDto)], page.Page, page.PageSize, page.TotalCount);

    private static HistoryItemDto ToDto(PriceHistoryItem item) => new(
        item.Id,
        item.SearchId,
        item.RespondedAt,
        item.FromLocation,
        item.ToLocation,
        item.SupplierId,
        item.SupplierName,
        item.Status,
        item.Price,
        item.ResponseTimeMs);

    /// <summary>
    /// Parses an ISO 8601 date-time. Without an offset it is taken as UTC: the answer to a query must not depend
    /// on the time zone of the machine the server runs on.
    /// </summary>
    /// <remarks>
    /// One exact format rather than <c>DateTimeOffset.TryParse</c>, which would also take "12/01/2026" or a bare
    /// "10:00" (meaning today): a value that is not clearly an instant is refused instead of being guessed.
    /// </remarks>
    private static DateTimeOffset? ParseInstant(string? value, string field, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateTimeOffset.TryParseExact(
            value.Trim(), InstantFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instant))
        {
            return instant;
        }

        errors[field] = [$"'{value}' is not a valid date-time. Use ISO 8601 with a time, for example 2026-12-01T00:00:00Z."];
        return null;
    }

    /// <summary>
    /// Parses an enum member by name, ignoring case. Only names are accepted: <c>Enum.TryParse</c> on its own would
    /// also take "3", which is not part of the contract.
    /// </summary>
    private static TEnum? ParseName<TEnum>(string? value, string field, Dictionary<string, string[]> errors)
        where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var name = Enum.GetNames<TEnum>().FirstOrDefault(candidate => candidate.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
        if (name is not null)
        {
            return Enum.Parse<TEnum>(name);
        }

        var allowed = string.Join(", ", Enum.GetNames<TEnum>().Select(JsonNamingPolicy.CamelCase.ConvertName));
        errors[field] = [$"'{value}' is not a valid value. Allowed values: {allowed}."];
        return null;
    }
}
