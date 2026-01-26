using Bot.Worker.Consumers;
using Bot.Worker.Stock;
using FluentAssertions;
using MassTransit;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shared.Contracts.Stock;

namespace Chat.Tests.Bot.Consumers;

public sealed class StockCommandRequestedConsumerTests
{
    [Fact]
    public async Task Consume_publishes_quote_message_on_success()
    {
        var stooq = new Mock<IStooqClient>();
        stooq.Setup(x => x.GetQuoteAsync("AAPL.US", It.IsAny<CancellationToken>()))
            .ReturnsAsync(StooqQuoteResult.Success(new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc), 12.34m));

        var publish = new Mock<IPublishEndpoint>();
        StockQuoteMessageV1? published = null;

        var ctx = new Mock<ConsumeContext<StockCommandRequestedV1>>();
        ctx.SetupGet(x => x.Message).Returns(new StockCommandRequestedV1(
            RoomId: Guid.NewGuid(),
            StockCode: "AAPL.US",
            RequestedByUserId: Guid.NewGuid(),
            RequestedByUserName: "u",
            RequestedAtUtc: DateTime.UtcNow,
            CorrelationId: Guid.NewGuid()));

        ctx.SetupGet(x => x.CancellationToken).Returns(CancellationToken.None);
        publish.Setup(x => x.Publish(It.IsAny<StockQuoteMessageV1>(), It.IsAny<CancellationToken>()))
            .Callback<StockQuoteMessageV1, CancellationToken>((m, _) => published = m)
            .Returns(Task.CompletedTask);

        var consumer = new StockCommandRequestedConsumer(stooq.Object, new NullLogger<StockCommandRequestedConsumer>(), publish.Object);
        await consumer.Consume(ctx.Object);

        published.Should().NotBeNull();
        published!.IsError.Should().BeFalse();
        published.Price.Should().Be(12.34m);
        published.StockCodeNormalized.Should().Be("AAPL.US");
    }

    [Fact]
    public async Task Consume_publishes_error_message_when_stooq_throws()
    {
        var stooq = new Mock<IStooqClient>();
        stooq.Setup(x => x.GetQuoteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("boom"));

        var publish = new Mock<IPublishEndpoint>();
        StockQuoteMessageV1? published = null;

        var cmd = new StockCommandRequestedV1(
            RoomId: Guid.NewGuid(),
            StockCode: "AAPL.US",
            RequestedByUserId: Guid.NewGuid(),
            RequestedByUserName: "u",
            RequestedAtUtc: DateTime.UtcNow,
            CorrelationId: Guid.NewGuid());

        var ctx = new Mock<ConsumeContext<StockCommandRequestedV1>>();
        ctx.SetupGet(x => x.Message).Returns(cmd);
        ctx.SetupGet(x => x.CancellationToken).Returns(CancellationToken.None);
        publish.Setup(x => x.Publish(It.IsAny<StockQuoteMessageV1>(), It.IsAny<CancellationToken>()))
            .Callback<StockQuoteMessageV1, CancellationToken>((m, _) => published = m)
            .Returns(Task.CompletedTask);

        var consumer = new StockCommandRequestedConsumer(stooq.Object, new NullLogger<StockCommandRequestedConsumer>(), publish.Object);
        await consumer.Consume(ctx.Object);

        published.Should().NotBeNull();
        published!.IsError.Should().BeTrue();
        published.ErrorMessage.Should().NotBeNullOrWhiteSpace();
        published.CorrelationId.Should().Be(cmd.CorrelationId);
    }

    [Fact]
    public async Task Consume_rethrows_operation_canceled_when_ct_canceled()
    {
        var cts = new CancellationTokenSource();
        cts.Cancel();

        var stooq = new Mock<IStooqClient>();
        stooq.Setup(x => x.GetQuoteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(cts.Token));

        var ctx = new Mock<ConsumeContext<StockCommandRequestedV1>>();
        ctx.SetupGet(x => x.Message).Returns(new StockCommandRequestedV1(
            RoomId: Guid.NewGuid(),
            StockCode: "AAPL.US",
            RequestedByUserId: Guid.NewGuid(),
            RequestedByUserName: "u",
            RequestedAtUtc: DateTime.UtcNow,
            CorrelationId: Guid.NewGuid()));

        ctx.SetupGet(x => x.CancellationToken).Returns(cts.Token);

        var publish = new Mock<IPublishEndpoint>();
        var consumer = new StockCommandRequestedConsumer(stooq.Object, new NullLogger<StockCommandRequestedConsumer>(), publish.Object);
        await Assert.ThrowsAsync<OperationCanceledException>(() => consumer.Consume(ctx.Object));
    }
}


