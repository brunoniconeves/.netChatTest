using System.Globalization;
using System.Net.Http.Headers;
using Shared.Contracts.Stock;

namespace Bot.Worker.Stock;

public interface IStooqClient
{
    Task<StooqQuoteResult> GetQuoteAsync(string stockCodeNormalized, CancellationToken ct);
}

public sealed class StooqClient
    : IStooqClient
{
    private readonly HttpClient _http;

    public StooqClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<StooqQuoteResult> GetQuoteAsync(string stockCodeNormalized, CancellationToken ct)
    {
        // Stooq expects lowercase/upper works; we just pass normalized.
        var url = $"q/l/?s={Uri.EscapeDataString(stockCodeNormalized)}&f=sd2t2ohlcv&h&e=csv";

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/csv"));

        using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);

        if (!resp.IsSuccessStatusCode)
        {
            return StooqQuoteResult.Error($"Stooq error: HTTP {(int)resp.StatusCode}");
        }

        if (!StooqCsvParser.TryParse(body, out var quoteAtUtc, out var closePrice, out var error))
        {
            return StooqQuoteResult.Error(error ?? "Invalid quote response.");
        }

        return StooqQuoteResult.Success(quoteAtUtc, closePrice);
    }
}

public sealed record StooqQuoteResult(
    bool IsError,
    decimal? Price,
    DateTime QuoteAtUtc,
    string? ErrorMessage)
{
    public static StooqQuoteResult Success(DateTime quoteAtUtc, decimal price)
        => new(false, price, quoteAtUtc, null);

    public static StooqQuoteResult Error(string message)
        => new(true, null, DateTime.UtcNow, message);
}


