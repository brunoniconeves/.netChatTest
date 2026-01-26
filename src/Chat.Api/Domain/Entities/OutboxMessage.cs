namespace Chat.Api.Domain.Entities;

public sealed class OutboxMessage
{
    public Guid Id { get; set; }

    // Used for MQ idempotency / tracing across services.
    public Guid CorrelationId { get; set; }

    public DateTime OccurredAtUtc { get; set; }

    // e.g. "StockCommandRequested"
    public required string Type { get; set; }

    // Serialized contract payload (JSON). Keep opaque to the DB.
    public required string PayloadJson { get; set; }

    // Delivery tracking
    public DateTime? SentAtUtc { get; set; }
    public int AttemptCount { get; set; }
    public DateTime? NextAttemptAtUtc { get; set; }
    public string? LastError { get; set; }
}


