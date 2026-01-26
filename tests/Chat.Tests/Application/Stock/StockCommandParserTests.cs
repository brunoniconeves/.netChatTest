using Chat.Api.Application.Stock;
using FluentAssertions;

namespace Chat.Tests.Application.Stock;

public sealed class StockCommandParserTests
{
    [Theory]
    [InlineData("/stock=AAPL.US", "AAPL.US")]
    [InlineData(" /stock=googl.us ", "GOOGL.US")]
    [InlineData("/stock=BRK.B", "BRK.B")]
    [InlineData("/stock=abc_def-12", "ABC_DEF-12")]
    public void TryParse_valid_command_normalizes_to_upper(string input, string expected)
    {
        StockCommandParser.TryParse(input, out var code).Should().BeTrue();
        code.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/stock=")]
    [InlineData("/stock=    ")]
    [InlineData("/stock=toolongtoolongtoolongtoolong")]
    [InlineData("/stock=AAA@BBB")] // invalid char
    [InlineData("/stock=AAA BBB")] // space not allowed
    [InlineData("/stock=AAA/BBB")] // slash not allowed
    [InlineData("/Stock=AAPL")] // case-sensitive prefix
    [InlineData("/stock=AAPL.US extra")] // extra text
    public void TryParse_invalid_command_returns_false(string? input)
    {
        StockCommandParser.TryParse(input ?? "", out var code).Should().BeFalse();
        code.Should().BeEmpty();
    }
}


