using System.Text.Json;
using Chat.Api.Domain.Entities;
using Chat.Api.Infrastructure.Persistence;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts.Stock;

namespace Chat.Api.Infrastructure.Messaging;

public sealed class OutboxDispatcherHostedService : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IServiceProvider _services;
    private readonly ILogger<OutboxDispatcherHostedService> _logger;

    public OutboxDispatcherHostedService(IServiceProvider services, ILogger<OutboxDispatcherHostedService> logger)
    {
        _services = services;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Simple polling dispatcher (bounded batch size). Keeps chat usable if MQ is down.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DispatchBatch(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Outbox dispatch loop error.");
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task DispatchBatch(CancellationToken ct)
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var publisher = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();

        var now = DateTime.UtcNow;

        // Bounded batch to avoid unbounded memory.
        var batch = await db.OutboxMessages
            .Where(x => x.SentAtUtc == null &&
                        (x.NextAttemptAtUtc == null || x.NextAttemptAtUtc <= now))
            .OrderBy(x => x.OccurredAtUtc)
            .Take(25)
            .ToListAsync(ct);

        if (batch.Count == 0)
        {
            return;
        }

        foreach (var msg in batch)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                await PublishOutboxMessage(publisher, msg, ct);
                msg.SentAtUtc = DateTime.UtcNow;
                msg.LastError = null;
                msg.NextAttemptAtUtc = null;

                _logger.LogInformation(
                    "Outbox published. outboxId={OutboxId} type={Type} correlationId={CorrelationId}",
                    msg.Id,
                    msg.Type,
                    msg.CorrelationId);
            }
            catch (Exception ex)
            {
                msg.AttemptCount++;
                msg.LastError = ex.Message;

                // Backoff: 2s, 4s, 8s, ... capped at 60s
                var backoff = TimeSpan.FromSeconds(Math.Min(60, Math.Pow(2, Math.Min(5, msg.AttemptCount))));
                msg.NextAttemptAtUtc = DateTime.UtcNow + backoff;

                _logger.LogWarning(
                    ex,
                    "Outbox publish failed for {OutboxId} type={Type} attempt={AttemptCount}, retry in {BackoffSeconds}s",
                    msg.Id,
                    msg.Type,
                    msg.AttemptCount,
                    backoff.TotalSeconds);
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task PublishOutboxMessage(IPublishEndpoint publisher, OutboxMessage msg, CancellationToken ct)
    {
        // Versioned message types. Add new else-if branches additively.
        if (msg.Type == typeof(StockCommandRequestedV1).FullName)
        {
            var payload = JsonSerializer.Deserialize<StockCommandRequestedV1>(msg.PayloadJson, JsonOptions)
                          ?? throw new InvalidOperationException("Invalid StockCommandRequestedV1 payload.");

            await publisher.Publish(payload, context => context.CorrelationId = payload.CorrelationId, ct);
            return;
        }

        throw new NotSupportedException($"Unknown outbox message type '{msg.Type}'.");
    }
}


