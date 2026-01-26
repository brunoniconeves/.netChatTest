namespace Chat.Api.Application.Throttling;

public sealed class ChatFloodOptions
{
    public int MaxMessages { get; init; } = 5;
    public int WindowSeconds { get; init; } = 10;
}

public sealed class StockCommandOptions
{
    public int MaxCommands { get; init; } = 2;
    public int WindowSeconds { get; init; } = 60;

    public int CooldownSecondsSameCode { get; init; } = 15;

    public int IdempotencyBucketSeconds { get; init; } = 10;
}


