using Chat.Api.Infrastructure.Observability;
using FluentAssertions;
using Microsoft.AspNetCore.Http;

namespace Chat.Tests.Infrastructure.Observability;

public sealed class CorrelationIdMiddlewareTests
{
    [Fact]
    public async Task Adds_header_and_items_and_preserves_existing_header()
    {
        var middleware = new CorrelationIdMiddleware();
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers[CorrelationIdMiddleware.HeaderName] = "abc-123";

        await middleware.InvokeAsync(ctx, _ => Task.CompletedTask);

        ctx.Items[CorrelationIdMiddleware.ItemKey].Should().Be("abc-123");
        ctx.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString().Should().Be("abc-123");
    }

    [Fact]
    public async Task Creates_new_correlation_id_when_missing()
    {
        var middleware = new CorrelationIdMiddleware();
        var ctx = new DefaultHttpContext();

        await middleware.InvokeAsync(ctx, _ => Task.CompletedTask);

        var cid = ctx.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString();
        cid.Should().NotBeNullOrWhiteSpace();
        cid.Should().MatchRegex(@"^[0-9a-fA-F-]{36}$");
        ctx.Items[CorrelationIdMiddleware.ItemKey].Should().Be(cid);
    }
}


