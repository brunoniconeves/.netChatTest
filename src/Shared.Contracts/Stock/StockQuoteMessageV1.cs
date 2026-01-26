using Shared.Contracts.Messaging;

namespace Shared.Contracts.Stock;

public sealed record StockQuoteMessageV1(
    Guid RoomId,
    string StockCodeNormalized,
    decimal? Price,
    DateTime QuoteAtUtc,
    Guid CorrelationId,
    bool IsError,
    string? ErrorMessage,
    DateTime PublishedAtUtc)
    : IHasCorrelation, IHasOccurredAtUtc
{
    // Required for some serializers/transports (e.g., MassTransit) to avoid constructing without running ctors.
    public StockQuoteMessageV1()
        : this(Guid.Empty, "", null, DateTime.UtcNow, Guid.Empty, true, null, DateTime.UtcNow)
    {
    }

    public DateTime OccurredAtUtc => PublishedAtUtc;
}


