using FluentAssertions;
using Shared.Contracts.Stock;

namespace Chat.Tests.Shared.Contracts;

public sealed class SharedContractsTests
{
    [Fact]
    public void StockCommandRequestedV1_parameterless_ctor_sets_occurred_at()
    {
        var m = new StockCommandRequestedV1();
        m.OccurredAtUtc.Should().Be(m.RequestedAtUtc);
    }

    [Fact]
    public void StockQuoteMessageV1_parameterless_ctor_sets_occurred_at()
    {
        var m = new StockQuoteMessageV1();
        m.OccurredAtUtc.Should().Be(m.PublishedAtUtc);
    }
}


