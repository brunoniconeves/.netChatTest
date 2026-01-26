using Bot.Worker.Stock;
using FluentAssertions;

namespace Chat.Tests.Bot.Stock;

public sealed class StooqCsvParserTests
{
    [Fact]
    public void TryParse_returns_false_for_empty_csv()
    {
        StooqCsvParser.TryParse("", out _, out _, out var error).Should().BeFalse();
        error.Should().Be("Empty quote response.");
    }

    [Fact]
    public void TryParse_returns_false_for_invalid_csv_lines()
    {
        StooqCsvParser.TryParse("onlyheader", out _, out _, out var error).Should().BeFalse();
        error.Should().Be("Invalid quote CSV.");
    }

    [Fact]
    public void TryParse_returns_false_for_invalid_row()
    {
        var csv = "Symbol,Date,Time,Open,High,Low,Close,Volume\nAAPL.US,2026-01-01";
        StooqCsvParser.TryParse(csv, out _, out _, out var error).Should().BeFalse();
        error.Should().Be("Invalid quote CSV row.");
    }

    [Fact]
    public void TryParse_returns_false_for_nd_close()
    {
        var csv = "Symbol,Date,Time,Open,High,Low,Close,Volume\nAAPL.US,2026-01-01,10:00:00,1,1,1,N/D,0";
        StooqCsvParser.TryParse(csv, out _, out _, out var error).Should().BeFalse();
        error.Should().Be("Invalid stock code or quote not available.");
    }

    [Fact]
    public void TryParse_returns_false_for_invalid_price()
    {
        var csv = "Symbol,Date,Time,Open,High,Low,Close,Volume\nAAPL.US,2026-01-01,10:00:00,1,1,1,not-a-number,0";
        StooqCsvParser.TryParse(csv, out _, out _, out var error).Should().BeFalse();
        error.Should().Be("Invalid quote price.");
    }

    [Fact]
    public void TryParse_parses_timestamp_when_present()
    {
        var csv = "Symbol,Date,Time,Open,High,Low,Close,Volume\nAAPL.US,2026-01-01,10:11:12,1,1,1,123.45,0";
        StooqCsvParser.TryParse(csv, out var quoteAtUtc, out var close, out var error).Should().BeTrue();
        error.Should().BeNull();
        close.Should().Be(123.45m);
        quoteAtUtc.Kind.Should().Be(DateTimeKind.Utc);
        quoteAtUtc.Should().Be(new DateTime(2026, 1, 1, 10, 11, 12, DateTimeKind.Utc));
    }

    [Fact]
    public void TryParse_parses_date_only_when_time_missing()
    {
        var csv = "Symbol,Date,Time,Open,High,Low,Close,Volume\nAAPL.US,2026-01-01,,1,1,1,1.00,0";
        StooqCsvParser.TryParse(csv, out var quoteAtUtc, out var close, out var error).Should().BeTrue();
        error.Should().BeNull();
        close.Should().Be(1.00m);
        quoteAtUtc.Date.Should().Be(new DateTime(2026, 1, 1).Date);
        quoteAtUtc.Kind.Should().Be(DateTimeKind.Utc);
    }
}


