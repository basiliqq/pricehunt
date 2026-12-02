using Microsoft.EntityFrameworkCore;
using PriceHunt.Application.Abstractions;
using PriceHunt.Application.Common;
using PriceHunt.Application.History;
using PriceHunt.Domain.Searches;

namespace PriceHunt.Infrastructure.Persistence;

/// <summary>
/// The history query. Filtering, sorting and paging all happen in SQL, and only the columns the screen shows
/// are read: no entity is materialised or tracked.
/// </summary>
internal sealed class PriceHistoryReader(IDbContextFactory<PriceHuntDbContext> contextFactory) : IPriceHistoryReader
{
    private const string LikeEscape = "\\";

    public async Task<PagedResult<PriceHistoryItem>> GetPageAsync(PriceHistoryFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var rows =
            from response in context.SupplierResponses.AsNoTracking()
            join search in context.Searches.AsNoTracking() on response.SearchId equals search.Id
            select new Row { Response = response, Search = search };

        rows = Filter(rows, filter);

        var totalCount = await rows.CountAsync(cancellationToken);
        var offset = (filter.Page - 1) * filter.PageSize;

        if (offset >= totalCount)
        {
            // Nothing matches, or the page is past the end: the second query would come back empty.
            return new PagedResult<PriceHistoryItem>([], filter.Page, filter.PageSize, totalCount);
        }

        var items = await Sort(rows, filter.SortBy, descending: filter.SortDirection == SortDirection.Desc)
            .Skip(offset)
            .Take(filter.PageSize)
            .Select(row => new PriceHistoryItem(
                row.Response.Id,
                row.Response.SearchId,
                row.Response.RespondedAt,
                row.Search.FromLocation,
                row.Search.ToLocation,
                row.Response.SupplierId,
                row.Response.SupplierName,
                row.Response.Status,
                row.Response.Price,
                row.Response.ResponseTimeMs))
            .ToListAsync(cancellationToken);

        return new PagedResult<PriceHistoryItem>(items, filter.Page, filter.PageSize, totalCount);
    }

    private static IQueryable<Row> Filter(IQueryable<Row> rows, PriceHistoryFilter filter)
    {
        if (filter.From is { } from)
        {
            rows = rows.Where(row => row.Response.RespondedAt >= from);
        }

        if (filter.Until is { } until)
        {
            rows = rows.Where(row => row.Response.RespondedAt < until);
        }

        if (filter.SupplierIds.Count > 0)
        {
            var supplierIds = filter.SupplierIds;
            rows = rows.Where(row => supplierIds.Contains(row.Response.SupplierId));
        }

        if (filter.Statuses.Count > 0)
        {
            var statuses = filter.Statuses;
            rows = rows.Where(row => statuses.Contains(row.Response.Status));
        }

        if (filter.FromLocation is not null)
        {
            var pattern = ContainsPattern(filter.FromLocation);
            rows = rows.Where(row => EF.Functions.Like(row.Search.FromLocation, pattern, LikeEscape));
        }

        if (filter.ToLocation is not null)
        {
            var pattern = ContainsPattern(filter.ToLocation);
            rows = rows.Where(row => EF.Functions.Like(row.Search.ToLocation, pattern, LikeEscape));
        }

        return rows;
    }

    private static IQueryable<Row> Sort(IQueryable<Row> rows, HistorySortField sortBy, bool descending)
    {
        // A closed list of sortable columns: the client names a field, never a column or an expression.
        var ordered = sortBy switch
        {
            HistorySortField.Date => rows.OrderBy(row => row.Response.RespondedAt, descending),
            HistorySortField.Route => rows
                .OrderBy(row => row.Search.FromLocation, descending)
                .ThenBy(row => row.Search.ToLocation, descending),
            HistorySortField.Supplier => rows.OrderBy(row => row.Response.SupplierName, descending),
            // Rows without a price stay at the bottom whichever way prices are sorted.
            HistorySortField.Price => rows
                .OrderBy(row => row.Response.Price == null)
                .ThenBy(row => row.Response.Price, descending),
            HistorySortField.ResponseTime => rows.OrderBy(row => row.Response.ResponseTimeMs, descending),
            HistorySortField.Status => rows.OrderBy(row => row.Response.Status, descending),
            _ => throw new ArgumentOutOfRangeException(nameof(sortBy), sortBy, "Unsupported sort field."),
        };

        // The id makes the order total, so pages never overlap or skip rows that share the sorted value.
        return ordered.ThenBy(row => row.Response.Id);
    }

    /// <summary>Builds a "contains" pattern in which the user's text is matched literally, wildcards included.</summary>
    private static string ContainsPattern(string text)
    {
        var literal = text
            .Replace(LikeEscape, LikeEscape + LikeEscape, StringComparison.Ordinal)
            .Replace("%", LikeEscape + "%", StringComparison.Ordinal)
            .Replace("_", LikeEscape + "_", StringComparison.Ordinal);

        return $"%{literal}%";
    }

    private sealed class Row
    {
        public required SupplierResponse Response { get; init; }

        public required Search Search { get; init; }
    }
}
