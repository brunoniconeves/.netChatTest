using Bot.Worker.Stock;
using MassTransit;
using Shared.Contracts.Stock;

namespace Bot.Worker.Consumers;

public sealed class StockCommandRequestedConsumer : IConsumer<StockCommandRequestedV1>
{
    private readonly IStooqClient _stooq;
    private readonly ILogger<StockCommandRequestedConsumer> _logger;
    private readonly IPublishEndpoint _publish;

    public StockCommandRequestedConsumer(
        IStooqClient stooq,
        ILogger<StockCommandRequestedConsumer> logger,
        IPublishEndpoint publish)
    {
        _stooq = stooq;
        _logger = logger;
        _publish = publish;
    }

    public async Task Consume(ConsumeContext<StockCommandRequestedV1> context)
    {
        var cmd = context.Message;
        var now = DateTime.UtcNow;

        _logger.LogInformation(
            "StockCommandRequested received. roomId={RoomId} code={Code} userId={UserId} correlationId={CorrelationId}",
            cmd.RoomId, cmd.StockCode, cmd.RequestedByUserId, cmd.CorrelationId);

        StockQuoteMessageV1 response;
        try
        {
            var result = await _stooq.GetQuoteAsync(cmd.StockCode, context.CancellationToken);
            response = new StockQuoteMessageV1(
                RoomId: cmd.RoomId,
                StockCodeNormalized: cmd.StockCode,
                Price: result.Price,
                QuoteAtUtc: result.QuoteAtUtc,
                CorrelationId: cmd.CorrelationId,
                IsError: result.IsError,
                ErrorMessage: result.ErrorMessage,
                PublishedAtUtc: now);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Stooq fetch failed. correlationId={CorrelationId}", cmd.CorrelationId);
            response = new StockQuoteMessageV1(
                RoomId: cmd.RoomId,
                StockCodeNormalized: cmd.StockCode,
                Price: null,
                QuoteAtUtc: now,
                CorrelationId: cmd.CorrelationId,
                IsError: true,
                ErrorMessage: "Failed to fetch quote. Please try again later.",
                PublishedAtUtc: now);
        }

        await _publish.Publish(response, context.CancellationToken);

        _logger.LogInformation(
            "StockQuoteMessage published. roomId={RoomId} code={Code} isError={IsError} price={Price} correlationId={CorrelationId}",
            response.RoomId,
            response.StockCodeNormalized,
            response.IsError,
            response.Price,
            response.CorrelationId);
    }
}


