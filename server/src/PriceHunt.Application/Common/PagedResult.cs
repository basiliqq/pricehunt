namespace PriceHunt.Application.Common;

/// <summary>One page of a larger result set. The API returns it as it is.</summary>
/// <param name="Page">1-based page number.</param>
/// <param name="TotalCount">Number of items matching the filter across all pages.</param>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
