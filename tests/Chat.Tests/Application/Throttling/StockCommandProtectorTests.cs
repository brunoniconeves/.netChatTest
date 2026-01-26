using Chat.Api.Application.Throttling;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Chat.Tests.Application.Throttling;

public sealed class StockCommandProtectorTests
{
    [Fact]
    public void Decide_denies_when_same_code_is_within_cooldown()
    {
        var (protector, _) = CreateProtector(new StockCommandOptions
        {
            MaxCommands = 10,
            WindowSeconds = 60,
            CooldownSecondsSameCode = 15,
            IdempotencyBucketSeconds = 10
        });

        var userId = Guid.NewGuid();
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        protector.Decide(userId, "AAPL.US", now).Allowed.Should().BeTrue();
        var deny = protector.Decide(userId, "AAPL.US", now.AddSeconds(5));
        deny.Allowed.Should().BeFalse();
        deny.Reason.Should().Contain("too fast");
    }

    [Fact]
    public void Decide_denies_when_user_exceeds_rate_limit_in_window()
    {
        var (protector, _) = CreateProtector(new StockCommandOptions
        {
            MaxCommands = 2,
            WindowSeconds = 60,
            CooldownSecondsSameCode = 0,
            IdempotencyBucketSeconds = 10
        });

        var userId = Guid.NewGuid();
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        protector.Decide(userId, "AAPL.US", now).Allowed.Should().BeTrue();
        protector.Decide(userId, "MSFT.US", now.AddSeconds(1)).Allowed.Should().BeTrue();
        var third = protector.Decide(userId, "GOOG.US", now.AddSeconds(2));
        third.Allowed.Should().BeFalse();
        third.Reason.Should().Contain("Too many stock requests");
    }

    [Fact]
    public void Decide_returns_duplicate_with_same_correlation_id_within_bucket()
    {
        var (protector, opt) = CreateProtector(new StockCommandOptions
        {
            MaxCommands = 10,
            WindowSeconds = 60,
            CooldownSecondsSameCode = 0,
            IdempotencyBucketSeconds = 10
        });

        var userId = Guid.NewGuid();
        // Pick timestamps safely inside the same idempotency bucket.
        var now = new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Utc); // bucket start at 00:00:00

        var first = protector.Decide(userId, "AAPL.US", now);
        first.Allowed.Should().BeTrue();
        first.IsDuplicate.Should().BeFalse();
        first.CorrelationId.Should().NotBe(Guid.Empty);

        var dupe = protector.Decide(userId, "AAPL.US", now.AddSeconds(2));
        dupe.Allowed.Should().BeTrue();
        dupe.IsDuplicate.Should().BeTrue();
        dupe.CorrelationId.Should().Be(first.CorrelationId);
    }

    [Fact]
    public void Decide_uses_deterministic_correlation_id_for_same_user_code_bucket()
    {
        var (protector, opt) = CreateProtector(new StockCommandOptions
        {
            MaxCommands = 10,
            WindowSeconds = 60,
            CooldownSecondsSameCode = 0,
            IdempotencyBucketSeconds = 10
        });

        var userId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var now1 = new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Utc);
        var now2 = now1.AddSeconds(opt.IdempotencyBucketSeconds); // next bucket

        var a = protector.Decide(userId, "AAPL.US", now1);
        var b = protector.Decide(userId, "AAPL.US", now2);

        a.Allowed.Should().BeTrue();
        b.Allowed.Should().BeTrue();
        b.CorrelationId.Should().NotBe(a.CorrelationId);
    }

    private static (StockCommandProtector Protector, StockCommandOptions Opt) CreateProtector(StockCommandOptions opt)
    {
        var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10_000 });
        var limiter = new SlidingWindowLimiter(cache);
        var monitor = new TestOptionsMonitor<StockCommandOptions>(opt);
        return (new StockCommandProtector(limiter, cache, monitor), opt);
    }

    private sealed class TestOptionsMonitor<T>(T current) : IOptionsMonitor<T>
    {
        public T CurrentValue => current;
        public T Get(string? name) => current;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}


