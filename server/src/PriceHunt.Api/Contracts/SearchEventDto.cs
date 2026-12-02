using System.Text.Json.Serialization;
using PriceHunt.Domain.Searches;

namespace PriceHunt.Api.Contracts;

internal enum SearchEventType
{
    Started,
    Quote,
    Failure,
    Ended,
}

/// <summary>
/// One item of the search stream. <see cref="Type"/> tells the client which shape it is looking at.
/// </summary>
/// <remarks>
/// The discriminator is an ordinary property rather than <c>[JsonPolymorphic]</c> metadata: SignalR serialises each
/// stream item by its runtime type, and System.Text.Json writes a polymorphic discriminator only when serialising
/// through the base type.
/// </remarks>
internal abstract record SearchEventDto(
    [property: JsonPropertyOrder(-2)] SearchEventType Type,
    [property: JsonPropertyOrder(-1)] Guid SearchId);

internal sealed record SearchStartedDto(
    Guid SearchId,
    DateTimeOffset StartedAt,
    int TimeoutMs,
    IReadOnlyList<SupplierDto> Suppliers) : SearchEventDto(SearchEventType.Started, SearchId);

internal sealed record QuoteReceivedDto(
    Guid SearchId,
    string SupplierId,
    string SupplierName,
    decimal Price,
    int ResponseTimeMs) : SearchEventDto(SearchEventType.Quote, SearchId);

internal sealed record SupplierFailedDto(
    Guid SearchId,
    string SupplierId,
    string SupplierName,
    string Reason,
    int ResponseTimeMs) : SearchEventDto(SearchEventType.Failure, SearchId);

/// <summary>Always the last item. <see cref="Status"/> is <c>completed</c> or <c>timedOut</c>.</summary>
internal sealed record SearchEndedDto(
    Guid SearchId,
    SearchStatus Status,
    int RespondedCount,
    int SupplierCount,
    int DurationMs) : SearchEventDto(SearchEventType.Ended, SearchId);
