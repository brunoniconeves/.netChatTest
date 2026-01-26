using System.Net;
using System.Net.Http.Headers;
using Bot.Worker.Stock;
using FluentAssertions;

namespace Chat.Tests.Bot.Stock;

public sealed class StooqClientTests
{
    [Fact]
    public async Task GetQuoteAsync_returns_error_when_http_status_not_success()
    {
        var handler = new RecordingHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("oops") });
        var http = CreateHttp(handler);
        var client = new StooqClient(http);

        var result = await client.GetQuoteAsync("AAPL.US", CancellationToken.None);

        result.IsError.Should().BeTrue();
        result.ErrorMessage.Should().Contain("HTTP 500");
        handler.LastRequest!.Headers.Accept.Should().ContainSingle(x => x.MediaType == "text/csv");
        handler.LastRequest!.RequestUri!.ToString().Should().Contain("q/l/?s=AAPL.US");
    }

    [Fact]
    public async Task GetQuoteAsync_returns_error_when_csv_parse_fails()
    {
        var handler = new RecordingHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("bad") });
        var http = CreateHttp(handler);
        var client = new StooqClient(http);

        var result = await client.GetQuoteAsync("AAPL.US", CancellationToken.None);

        result.IsError.Should().BeTrue();
        result.ErrorMessage.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GetQuoteAsync_returns_success_when_csv_valid()
    {
        var csv = "Symbol,Date,Time,Open,High,Low,Close,Volume\nAAPL.US,2026-01-01,10:11:12,1,1,1,123.45,0";
        var handler = new RecordingHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(csv) });
        var http = CreateHttp(handler);
        var client = new StooqClient(http);

        var result = await client.GetQuoteAsync("AAPL.US", CancellationToken.None);

        result.IsError.Should().BeFalse();
        result.Price.Should().Be(123.45m);
        result.QuoteAtUtc.Should().Be(new DateTime(2026, 1, 1, 10, 11, 12, DateTimeKind.Utc));
        result.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public void StooqQuoteResult_factories_set_expected_fields()
    {
        var ok = StooqQuoteResult.Success(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), 1.23m);
        ok.IsError.Should().BeFalse();
        ok.Price.Should().Be(1.23m);
        ok.ErrorMessage.Should().BeNull();

        var err = StooqQuoteResult.Error("nope");
        err.IsError.Should().BeTrue();
        err.Price.Should().BeNull();
        err.ErrorMessage.Should().Be("nope");
    }

    private static HttpClient CreateHttp(RecordingHandler handler)
    {
        var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://stooq.com/")
        };
        return http;
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(responder(request));
        }
    }
}


