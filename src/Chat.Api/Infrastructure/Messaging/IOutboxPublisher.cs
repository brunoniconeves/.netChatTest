using Shared.Contracts.Stock;

namespace Chat.Api.Infrastructure.Messaging;

public interface IOutboxPublisher
{
    Task PublishStockCommandRequestedAsync(StockCommandRequestedV1 message, CancellationToken ct);
}


