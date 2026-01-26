using Chat.Api.Domain.Entities;
using Chat.Api.Infrastructure.Messaging;
using Chat.Api.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shared.Contracts.Stock;

namespace Chat.Tests.Infrastructure.Messaging;

public sealed class OutboxDispatcherHostedServiceTests
{
    [Fact]
    public async Task PublishOutboxMessage_publishes_stock_command_when_type_matches()
    {
        var publisher = new FakeOutboxPublisher();

        var payload = new StockCommandRequestedV1(
            RoomId: Guid.NewGuid(),
            StockCode: "AAPL.US",
            RequestedByUserId: Guid.NewGuid(),
            RequestedByUserName: "u",
            RequestedAtUtc: DateTime.UtcNow,
            CorrelationId: Guid.NewGuid());

        var msg = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            CorrelationId = payload.CorrelationId,
            OccurredAtUtc = payload.RequestedAtUtc,
            Type = typeof(StockCommandRequestedV1).FullName!,
            PayloadJson = System.Text.Json.JsonSerializer.Serialize(payload, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))
        };

        await OutboxDispatcherHostedService.PublishOutboxMessage(publisher, msg, CancellationToken.None);

        publisher.Published.Should().HaveCount(1);
        publisher.Published[0].StockCode.Should().Be("AAPL.US");
    }

    [Fact]
    public async Task PublishOutboxMessage_throws_for_unknown_type()
    {
        var publisher = new FakeOutboxPublisher();
        var msg = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            CorrelationId = Guid.NewGuid(),
            OccurredAtUtc = DateTime.UtcNow,
            Type = "unknown",
            PayloadJson = "{}"
        };

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            OutboxDispatcherHostedService.PublishOutboxMessage(publisher, msg, CancellationToken.None));
    }

    [Fact]
    public async Task DispatchBatch_marks_sent_on_success_and_sets_backoff_on_failure()
    {
        var root = new InMemoryDatabaseRoot();
        var dbName = Guid.NewGuid().ToString("N");
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName, root));

        var publisher = new FakeOutboxPublisher
        {
            ThrowOnCall = 2
        };
        services.AddScoped<IOutboxPublisher>(_ => publisher);
        var sp = services.BuildServiceProvider();

        // Seed two outbox rows
        await using var seedScope = sp.CreateAsyncScope();
        var db = seedScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var payload1 = new StockCommandRequestedV1(Guid.NewGuid(), "AAPL.US", Guid.NewGuid(), "u", now, Guid.NewGuid());
        var payload2 = new StockCommandRequestedV1(Guid.NewGuid(), "MSFT.US", Guid.NewGuid(), "u", now, Guid.NewGuid());

        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = Guid.NewGuid(),
            CorrelationId = payload1.CorrelationId,
            OccurredAtUtc = now,
            Type = typeof(StockCommandRequestedV1).FullName!,
            PayloadJson = System.Text.Json.JsonSerializer.Serialize(payload1, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)),
            NextAttemptAtUtc = now
        });
        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = Guid.NewGuid(),
            CorrelationId = payload2.CorrelationId,
            OccurredAtUtc = now,
            Type = typeof(StockCommandRequestedV1).FullName!,
            PayloadJson = System.Text.Json.JsonSerializer.Serialize(payload2, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)),
            NextAttemptAtUtc = now
        });
        await db.SaveChangesAsync();

        var svc = new OutboxDispatcherHostedService(sp, new NullLogger<OutboxDispatcherHostedService>());
        await svc.DispatchBatch(now, CancellationToken.None);

        await using var verifyScope = sp.CreateAsyncScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await verifyDb.OutboxMessages.OrderBy(x => x.OccurredAtUtc).ToListAsync();
        rows[0].SentAtUtc.Should().NotBeNull();
        rows[0].AttemptCount.Should().Be(0);
        rows[0].NextAttemptAtUtc.Should().BeNull();

        rows[1].SentAtUtc.Should().BeNull();
        rows[1].AttemptCount.Should().Be(1);
        rows[1].NextAttemptAtUtc.Should().NotBeNull();
        rows[1].LastError.Should().Contain("boom");
    }

    private sealed class FakeOutboxPublisher : IOutboxPublisher
    {
        public List<StockCommandRequestedV1> Published { get; } = new();
        public int CallCount { get; private set; }
        public int? ThrowOnCall { get; init; }

        public Task PublishStockCommandRequestedAsync(StockCommandRequestedV1 message, CancellationToken ct)
        {
            CallCount++;
            if (ThrowOnCall.HasValue && CallCount == ThrowOnCall.Value)
            {
                throw new InvalidOperationException("boom");
            }

            Published.Add(message);
            return Task.CompletedTask;
        }
    }
}


