using System.Text.Json;
using PriceHunt.Api.Contracts;
using PriceHunt.Application.Common;
using PriceHunt.Application.History;
using PriceHunt.Domain.Searches;

namespace PriceHunt.Api.Mapping;

internal static class HistoryMappings
{
    /// <exception cref="ValidationException">An enum-like parameter holds a value that is not part of the contract.</exception>
    public static PriceHistoryQuery ToQuery(this HistoryRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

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
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            TimeZone = request.TimeZone,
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
