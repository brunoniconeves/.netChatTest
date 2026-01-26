using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Chat.Api.Application.Throttling;

public sealed class StockCommandProtector
{
    private readonly SlidingWindowLimiter _limiter;
    private readonly IMemoryCache _cache;
    private readonly IOptionsMonitor<StockCommandOptions> _options;

    public StockCommandProtector(
        SlidingWindowLimiter limiter,
        IMemoryCache cache,
        IOptionsMonitor<StockCommandOptions> options)
    {
        _limiter = limiter;
        _cache = cache;
        _options = options;
    }

    public StockCommandDecision Decide(Guid userId, string stockCodeNormalized, DateTime nowUtc)
    {
        var opt = _options.CurrentValue;

        // Cooldown per user + stock code.
        var cooldownKey = $"stock:cooldown:{userId:D}:{stockCodeNormalized}";
        if (_cache.TryGetValue<DateTime>(cooldownKey, out var last) &&
            (nowUtc - last) < TimeSpan.FromSeconds(opt.CooldownSecondsSameCode))
        {
            return StockCommandDecision.Deny("You're sending that stock code too fast. Please wait a moment.");
        }

        // Per-user overall max commands / window.
        var rateKey = $"stock:rate:{userId:D}";
        if (!_limiter.TryAcquire(rateKey, opt.MaxCommands, TimeSpan.FromSeconds(opt.WindowSeconds), nowUtc))
        {
            return StockCommandDecision.Deny("Too many stock requests. Please slow down.");
        }

        // Idempotency: collapse bursts for same user+code in a small time bucket.
        var bucket = TimeSpan.FromSeconds(Math.Max(1, opt.IdempotencyBucketSeconds));
        var bucketStart = new DateTime(nowUtc.Ticks - (nowUtc.Ticks % bucket.Ticks), DateTimeKind.Utc);
        var idemKey = $"stock:idem:{userId:D}:{stockCodeNormalized}:{bucketStart:O}";
        if (_cache.TryGetValue<Guid>(idemKey, out var existingCorrelationId))
        {
            return StockCommandDecision.Allow(existingCorrelationId, isDuplicate: true);
        }

        var correlationId = DeterministicGuid($"{userId:D}|{stockCodeNormalized}|{bucketStart:O}");

        _cache.Set(idemKey, correlationId, new MemoryCacheEntryOptions
        {
            Size = 1,
            AbsoluteExpirationRelativeToNow = bucket + bucket
        });

        _cache.Set(cooldownKey, nowUtc, new MemoryCacheEntryOptions
        {
            Size = 1,
            AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(opt.CooldownSecondsSameCode) + TimeSpan.FromSeconds(5)
        });

        return StockCommandDecision.Allow(correlationId, isDuplicate: false);
    }

    private static Guid DeterministicGuid(string input)
    {
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(input));
        // First 16 bytes -> Guid
        Span<byte> g = stackalloc byte[16];
        bytes.AsSpan(0, 16).CopyTo(g);
        return new Guid(g);
    }
}

public sealed record StockCommandDecision(
    bool Allowed,
    Guid CorrelationId,
    bool IsDuplicate,
    string? Reason)
{
    public static StockCommandDecision Deny(string reason)
        => new(false, Guid.Empty, false, reason);

    public static StockCommandDecision Allow(Guid correlationId, bool isDuplicate)
        => new(true, correlationId, isDuplicate, null);
}


