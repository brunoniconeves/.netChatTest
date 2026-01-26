using Chat.Api.Application.Throttling;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Chat.Tests.Application.Throttling;

public sealed class ChatFloodProtectorTests
{
    [Fact]
    public void Allow_enforces_per_user_per_room_limits()
    {
        var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10_000 });
        var limiter = new SlidingWindowLimiter(cache);

        var options = new TestOptionsMonitor<ChatFloodOptions>(new ChatFloodOptions { MaxMessages = 2, WindowSeconds = 10 });
        var protector = new ChatFloodProtector(limiter, options);

        var userId = Guid.NewGuid();
        var roomId = Guid.NewGuid();
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        protector.Allow(userId, roomId, now).Should().BeTrue();
        protector.Allow(userId, roomId, now.AddSeconds(1)).Should().BeTrue();
        protector.Allow(userId, roomId, now.AddSeconds(2)).Should().BeFalse();

        // Different room should be independent
        protector.Allow(userId, Guid.NewGuid(), now.AddSeconds(2)).Should().BeTrue();
    }

    private sealed class TestOptionsMonitor<T>(T current) : IOptionsMonitor<T>
    {
        public T CurrentValue => current;
        public T Get(string? name) => current;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}


