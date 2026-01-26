using Serilog.Context;
using Microsoft.Extensions.Primitives;

namespace Chat.Api.Infrastructure.Observability;

public sealed class CorrelationIdMiddleware : IMiddleware
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemKey = "CorrelationId";

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var correlationId = GetOrCreateCorrelationId(context);

        context.Items[ItemKey] = correlationId;
        context.Response.Headers[HeaderName] = correlationId;

        using (LogContext.PushProperty("correlationId", correlationId))
        using (LogContext.PushProperty("traceId", context.TraceIdentifier))
        {
            await next(context);
        }
    }

    private static string GetOrCreateCorrelationId(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue(HeaderName, out var header) &&
            !StringValues.IsNullOrEmpty(header) &&
            header.Count > 0 &&
            !string.IsNullOrWhiteSpace(header[0]))
        {
            return header[0]!;
        }

        return Guid.NewGuid().ToString("D");
    }
}


