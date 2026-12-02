using PriceHunt.Domain.Suppliers;

namespace PriceHunt.Domain.Searches;

/// <summary>
/// Aggregate root for one price search: what was asked, which suppliers were queried and what each of them answered.
/// </summary>
/// <remarks>
/// The aggregate guards the rules that must always hold: only selected suppliers can answer, each of them at most once,
/// and nothing changes after the search has finished.
/// </remarks>
public sealed class Search
{
    public const int MaxLocationLength = 100;

    private readonly List<string> _supplierIds = [];
    private readonly List<SupplierResponse> _responses = [];

    // Suppliers that have not answered yet. Runtime-only state: it is not stored and is empty for a search read from the database.
    private readonly Dictionary<string, Supplier> _awaiting = new(StringComparer.Ordinal);

    // The parameter names match the property names so that EF Core can use this constructor when reading rows.
    private Search(Guid id, string fromLocation, string toLocation, DateOnly fromDate, DateOnly toDate, DateTimeOffset startedAt)
    {
        Id = id;
        FromLocation = fromLocation;
        ToLocation = toLocation;
        FromDate = fromDate;
        ToDate = toDate;
        StartedAt = startedAt;
        Status = SearchStatus.InProgress;
    }

    public Guid Id { get; private set; }

    public string FromLocation { get; private set; }

    public string ToLocation { get; private set; }

    public DateOnly FromDate { get; private set; }

    public DateOnly ToDate { get; private set; }

    /// <summary>Ids of the suppliers selected for this search, in the order they were requested.</summary>
    public IReadOnlyList<string> SupplierIds => _supplierIds;

    public DateTimeOffset StartedAt { get; private set; }

    public int DurationMs { get; private set; }

    public SearchStatus Status { get; private set; }

    public IReadOnlyCollection<SupplierResponse> Responses => _responses;

    public bool IsInProgress => Status == SearchStatus.InProgress;

    /// <summary>True while at least one selected supplier has not answered.</summary>
    public bool IsAwaitingSuppliers => _awaiting.Count > 0;

    /// <summary>Suppliers that actually answered, with a price or with an error.</summary>
    public int RespondedCount => _responses.Count(response => response.Status != SupplierResponseStatus.TimedOut);

    public static Search Start(
        Guid id,
        string fromLocation,
        string toLocation,
        DateOnly fromDate,
        DateOnly toDate,
        IEnumerable<Supplier> suppliers,
        DateTimeOffset startedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fromLocation);
        ArgumentException.ThrowIfNullOrWhiteSpace(toLocation);
        ArgumentNullException.ThrowIfNull(suppliers);

        if (toDate < fromDate)
        {
            throw new ArgumentException("The date range ends before it starts.", nameof(toDate));
        }

        var search = new Search(id, fromLocation.Trim(), toLocation.Trim(), fromDate, toDate, startedAt);

        foreach (var supplier in suppliers)
        {
            if (!search._awaiting.TryAdd(supplier.Id, supplier))
            {
                throw new ArgumentException($"Supplier '{supplier.Id}' is selected more than once.", nameof(suppliers));
            }

            search._supplierIds.Add(supplier.Id);
        }

        if (search._supplierIds.Count == 0)
        {
            throw new ArgumentException("A search needs at least one supplier.", nameof(suppliers));
        }

        return search;
    }

    public SupplierResponse RecordQuote(Supplier supplier, decimal price, TimeSpan responseTime, DateTimeOffset respondedAt)
    {
        ArgumentNullException.ThrowIfNull(supplier);

        // Checked as it will be stored: an amount that rounds to nothing is not a price either.
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(SupplierResponse.RoundPrice(price), nameof(price));

        return Record(supplier, SupplierResponse.Succeeded(Id, supplier, price, responseTime, respondedAt));
    }

    public SupplierResponse RecordFailure(Supplier supplier, string error, TimeSpan responseTime, DateTimeOffset respondedAt)
    {
        ArgumentNullException.ThrowIfNull(supplier);
        ArgumentException.ThrowIfNullOrWhiteSpace(error);

        return Record(supplier, SupplierResponse.Failed(Id, supplier, error, responseTime, respondedAt));
    }

    /// <summary>Finishes a search in which every selected supplier has answered.</summary>
    public void Complete(TimeSpan duration)
    {
        if (IsAwaitingSuppliers)
        {
            throw new InvalidOperationException("A search completes only when every selected supplier has answered.");
        }

        Finish(SearchStatus.Completed, duration);
    }

    /// <summary>Finishes a search at its deadline; suppliers that are still silent are recorded as timed out.</summary>
    public void TimeOut(TimeSpan duration)
    {
        EnsureInProgress();

        var deadline = StartedAt + duration;
        foreach (var supplier in _awaiting.Values)
        {
            _responses.Add(SupplierResponse.TimedOut(Id, supplier, duration, deadline));
        }

        _awaiting.Clear();
        Finish(SearchStatus.TimedOut, duration);
    }

    /// <summary>
    /// Finishes a search the client walked away from. Suppliers that had not answered get no record:
    /// they were cut off, which says nothing about them.
    /// </summary>
    public void Cancel(TimeSpan duration) => Finish(SearchStatus.Cancelled, duration);

    private SupplierResponse Record(Supplier supplier, SupplierResponse response)
    {
        EnsureInProgress();

        if (!_awaiting.Remove(supplier.Id))
        {
            throw new InvalidOperationException(
                $"Supplier '{supplier.Id}' was not selected for this search or has already answered.");
        }

        _responses.Add(response);
        return response;
    }

    private void Finish(SearchStatus status, TimeSpan duration)
    {
        EnsureInProgress();

        DurationMs = (int)Math.Round(duration.TotalMilliseconds);
        Status = status;
    }

    private void EnsureInProgress()
    {
        if (!IsInProgress)
        {
            throw new InvalidOperationException($"The search has already finished with status {Status}.");
        }
    }
}
