using MassTransit;
using Shared.Contracts.Stock;

namespace Chat.Api.Infrastructure.Messaging;

public sealed class MassTransitOutboxPublisher(IPublishEndpoint publish) : IOutboxPublisher
{
    public Task PublishStockCommandRequestedAsync(StockCommandRequestedV1 message, CancellationToken ct)
        => publish.Publish(message, ct);
}


