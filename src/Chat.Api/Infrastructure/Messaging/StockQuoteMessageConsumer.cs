using Chat.Api.Realtime;
using MassTransit;
using Microsoft.AspNetCore.SignalR;
using Shared.Contracts.Stock;

namespace Chat.Api.Infrastructure.Messaging;

public sealed class StockQuoteMessageConsumer : IConsumer<StockQuoteMessageV1>
{
    private readonly IHubContext<ChatHub, IChatHubClient> _hub;
    private readonly BotMessageDeduplicator _dedupe;
    private readonly ILogger<StockQuoteMessageConsumer> _logger;

    public StockQuoteMessageConsumer(
        IHubContext<ChatHub, IChatHubClient> hub,
        BotMessageDeduplicator dedupe,
        ILogger<StockQuoteMessageConsumer> logger)
    {
        _hub = hub;
        _dedupe = dedupe;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<StockQuoteMessageV1> context)
    {
        var msg = context.Message;

        if (!_dedupe.TryMarkSeen(msg.CorrelationId))
        {
            _logger.LogInformation("Duplicate bot message suppressed. correlationId={CorrelationId}", msg.CorrelationId);
            return;
        }

        _logger.LogInformation(
            "StockQuoteMessage received. roomId={RoomId} code={Code} isError={IsError} price={Price} correlationId={CorrelationId}",
            msg.RoomId,
            msg.StockCodeNormalized,
            msg.IsError,
            msg.Price,
            msg.CorrelationId);

        var text = msg.IsError
            ? (msg.ErrorMessage ?? $"Could not fetch quote for {msg.StockCodeNormalized}.")
            : $"{msg.StockCodeNormalized} quote is ${msg.Price:0.00} per share";

        await _hub.Clients.Group($"room:{msg.RoomId:D}").MessageReceived(
            msg.RoomId,
            new RealtimeMessageDto(
                Id: Guid.NewGuid(),
                RoomId: msg.RoomId,
                UserId: Guid.Empty,
                UserName: "StockBot",
                Text: text,
                CreatedAtUtc: DateTime.UtcNow,
                AuthorType: "Bot"));
    }
}


