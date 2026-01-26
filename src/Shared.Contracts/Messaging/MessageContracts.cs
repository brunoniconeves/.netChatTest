namespace Shared.Contracts.Messaging;

/// <summary>
/// Base MQ message fields (additive only).
/// </summary>
public interface IHasCorrelation
{
    Guid CorrelationId { get; }
}

public interface IHasOccurredAtUtc
{
    DateTime OccurredAtUtc { get; }
}


