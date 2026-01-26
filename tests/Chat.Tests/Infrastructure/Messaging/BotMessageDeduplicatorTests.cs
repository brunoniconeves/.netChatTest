using Chat.Api.Infrastructure.Messaging;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;

namespace Chat.Tests.Infrastructure.Messaging;

public sealed class BotMessageDeduplicatorTests
{
    [Fact]
    public void TryMarkSeen_returns_true_first_time_then_false()
    {
        var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 10_000 });
        var dedupe = new BotMessageDeduplicator(cache);

        var cid = Guid.NewGuid();
        dedupe.TryMarkSeen(cid).Should().BeTrue();
        dedupe.TryMarkSeen(cid).Should().BeFalse();
    }
}


