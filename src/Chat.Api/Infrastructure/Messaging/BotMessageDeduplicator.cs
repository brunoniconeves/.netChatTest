using Microsoft.Extensions.Caching.Memory;

namespace Chat.Api.Infrastructure.Messaging;

public sealed class BotMessageDeduplicator
{
    private readonly IMemoryCache _cache;

    public BotMessageDeduplicator(IMemoryCache cache)
    {
        _cache = cache;
    }

    public bool TryMarkSeen(Guid correlationId)
    {
        var key = $"bot:dedupe:{correlationId:D}";
        if (_cache.TryGetValue(key, out _))
        {
            return false;
        }

        _cache.Set(key, true, new MemoryCacheEntryOptions
        {
            Size = 1,
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
        });

        return true;
    }
}


