using Shared.Contracts.Messaging;

namespace Shared.Contracts.Stock;

public sealed record StockCommandRequestedV1(
    Guid RoomId,
    string StockCode,
    Guid RequestedByUserId,
    string RequestedByUserName,
    DateTime RequestedAtUtc,
    Guid CorrelationId)
    : IHasCorrelation, IHasOccurredAtUtc
{
    // Required for some serializers/transports (e.g., MassTransit) to avoid constructing without running ctors.
    public StockCommandRequestedV1()
        : this(Guid.Empty, "", Guid.Empty, "", DateTime.UtcNow, Guid.Empty)
    {
    }

    public DateTime OccurredAtUtc => RequestedAtUtc;
}


