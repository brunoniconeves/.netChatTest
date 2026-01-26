using System.Net;
using System.Text.Json;
using Chat.Api.Infrastructure.Observability;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace Chat.Tests.Infrastructure.Observability;

public sealed class GlobalExceptionHandlingMiddlewareTests
{
    [Fact]
    public async Task When_next_throws_it_returns_problem_details_500_and_includes_trace_and_correlation()
    {
        var middleware = new GlobalExceptionHandlingMiddleware(new NullLogger<GlobalExceptionHandlingMiddleware>());
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        ctx.TraceIdentifier = "trace-1";
        ctx.Items[CorrelationIdMiddleware.ItemKey] = "cid-1";
        ctx.Request.Path = "/api/test";

        await middleware.InvokeAsync(ctx, _ => throw new InvalidOperationException("boom"));

        ctx.Response.StatusCode.Should().Be((int)HttpStatusCode.InternalServerError);
        ctx.Response.ContentType.Should().Contain("application/problem+json");

        ctx.Response.Body.Position = 0;
        var problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            ctx.Response.Body,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        problem.Should().NotBeNull();
        problem!.Status.Should().Be(500);
        problem.Instance.Should().Be("/api/test");
        problem.Extensions["traceId"]!.ToString().Should().Be("trace-1");
        problem.Extensions["correlationId"]!.ToString().Should().Be("cid-1");
    }
}


