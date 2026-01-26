using Chat.Api.Application.Throttling;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;

namespace Chat.Tests.Application.Throttling;

public sealed class SlidingWindowLimiterTests
{
    private static SlidingWindowLimiter CreateLimiter()
    {
        var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10_000 });
        return new SlidingWindowLimiter(cache);
    }

    [Fact]
    public void TryAcquire_allows_up_to_limit_within_window_then_denies()
    {
        var limiter = CreateLimiter();
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        limiter.TryAcquire("k", 2, TimeSpan.FromSeconds(10), now).Should().BeTrue();
        limiter.TryAcquire("k", 2, TimeSpan.FromSeconds(10), now.AddSeconds(1)).Should().BeTrue();
        limiter.TryAcquire("k", 2, TimeSpan.FromSeconds(10), now.AddSeconds(2)).Should().BeFalse();
    }

    [Fact]
    public void TryAcquire_prunes_old_events_outside_window()
    {
        var limiter = CreateLimiter();
        var window = TimeSpan.FromSeconds(10);
        var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        limiter.TryAcquire("k", 1, window, t0).Should().BeTrue();
        limiter.TryAcquire("k", 1, window, t0.AddSeconds(1)).Should().BeFalse();

        // Outside window => should prune and allow
        limiter.TryAcquire("k", 1, window, t0.AddSeconds(11)).Should().BeTrue();
    }
}


