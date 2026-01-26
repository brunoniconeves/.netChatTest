using Microsoft.Extensions.Options;

namespace Chat.Api.Application.Throttling;

public sealed class ChatFloodProtector
{
    private readonly SlidingWindowLimiter _limiter;
    private readonly IOptionsMonitor<ChatFloodOptions> _options;

    public ChatFloodProtector(SlidingWindowLimiter limiter, IOptionsMonitor<ChatFloodOptions> options)
    {
        _limiter = limiter;
        _options = options;
    }

    public bool Allow(Guid userId, Guid roomId, DateTime nowUtc)
    {
        var opt = _options.CurrentValue;
        var key = $"chat:{userId:D}:{roomId:D}";
        return _limiter.TryAcquire(key, opt.MaxMessages, TimeSpan.FromSeconds(opt.WindowSeconds), nowUtc);
    }
}


