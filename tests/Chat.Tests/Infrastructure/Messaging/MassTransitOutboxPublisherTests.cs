using Chat.Api.Infrastructure.Messaging;
using FluentAssertions;
using MassTransit;
using Moq;
using Shared.Contracts.Stock;

namespace Chat.Tests.Infrastructure.Messaging;

public sealed class MassTransitOutboxPublisherTests
{
    [Fact]
    public async Task PublishStockCommandRequestedAsync_calls_mass_transit_publish()
    {
        var publish = new Mock<IPublishEndpoint>();
        publish.Setup(x => x.Publish(It.IsAny<StockCommandRequestedV1>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var sut = new MassTransitOutboxPublisher(publish.Object);
        var msg = new StockCommandRequestedV1(
            RoomId: Guid.NewGuid(),
            StockCode: "AAPL.US",
            RequestedByUserId: Guid.NewGuid(),
            RequestedByUserName: "u",
            RequestedAtUtc: DateTime.UtcNow,
            CorrelationId: Guid.NewGuid());

        await sut.PublishStockCommandRequestedAsync(msg, CancellationToken.None);

        publish.Verify(x => x.Publish(msg, It.IsAny<CancellationToken>()), Times.Once);
    }
}


