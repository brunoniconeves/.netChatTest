using Chat.Api.Infrastructure.Messaging;
using Chat.Api.Realtime;
using FluentAssertions;
using MassTransit;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shared.Contracts.Stock;

namespace Chat.Tests.Infrastructure.Messaging;

public sealed class StockQuoteMessageConsumerTests
{
    [Fact]
    public async Task Consume_broadcasts_bot_message_when_not_duplicate()
    {
        var hub = new Mock<IHubContext<ChatHub, IChatHubClient>>();
        var clients = new Mock<IHubClients<IChatHubClient>>();
        var groupClient = new Mock<IChatHubClient>();

        hub.SetupGet(x => x.Clients).Returns(clients.Object);
        clients.Setup(x => x.Group(It.IsAny<string>())).Returns(groupClient.Object);

        var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10_000 });
        var dedupe = new BotMessageDeduplicator(cache);
        var consumer = new StockQuoteMessageConsumer(hub.Object, dedupe, new NullLogger<StockQuoteMessageConsumer>());

        var msg = new StockQuoteMessageV1(
            RoomId: Guid.NewGuid(),
            StockCodeNormalized: "AAPL.US",
            Price: 123.45m,
            QuoteAtUtc: DateTime.UtcNow,
            CorrelationId: Guid.NewGuid(),
            IsError: false,
            ErrorMessage: null,
            PublishedAtUtc: DateTime.UtcNow);

        var ctx = new Mock<ConsumeContext<StockQuoteMessageV1>>();
        ctx.SetupGet(x => x.Message).Returns(msg);

        await consumer.Consume(ctx.Object);

        groupClient.Verify(
            x => x.MessageReceived(
                msg.RoomId,
                It.Is<RealtimeMessageDto>(m => m.AuthorType == "Bot" && m.RoomId == msg.RoomId && m.UserName == "StockBot")),
            Times.Once);
    }

    [Fact]
    public async Task Consume_does_not_broadcast_when_duplicate()
    {
        var hub = new Mock<IHubContext<ChatHub, IChatHubClient>>();
        var clients = new Mock<IHubClients<IChatHubClient>>();
        var groupClient = new Mock<IChatHubClient>();

        hub.SetupGet(x => x.Clients).Returns(clients.Object);
        clients.Setup(x => x.Group(It.IsAny<string>())).Returns(groupClient.Object);

        var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10_000 });
        var dedupe = new BotMessageDeduplicator(cache);
        var consumer = new StockQuoteMessageConsumer(hub.Object, dedupe, new NullLogger<StockQuoteMessageConsumer>());

        var cid = Guid.NewGuid();
        dedupe.TryMarkSeen(cid).Should().BeTrue();

        var msg = new StockQuoteMessageV1(
            RoomId: Guid.NewGuid(),
            StockCodeNormalized: "AAPL.US",
            Price: 123.45m,
            QuoteAtUtc: DateTime.UtcNow,
            CorrelationId: cid,
            IsError: false,
            ErrorMessage: null,
            PublishedAtUtc: DateTime.UtcNow);

        var ctx = new Mock<ConsumeContext<StockQuoteMessageV1>>();
        ctx.SetupGet(x => x.Message).Returns(msg);

        await consumer.Consume(ctx.Object);

        groupClient.Verify(x => x.MessageReceived(It.IsAny<Guid>(), It.IsAny<RealtimeMessageDto>()), Times.Never);
    }
}


