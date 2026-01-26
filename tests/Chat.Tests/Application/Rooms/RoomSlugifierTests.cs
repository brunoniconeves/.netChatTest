using Chat.Api.Application.Rooms;
using FluentAssertions;

namespace Chat.Tests.Application.Rooms;

public sealed class RoomSlugifierTests
{
    [Theory]
    [InlineData("General", "general")]
    [InlineData("Tech Talk", "tech-talk")]
    [InlineData("  Multiple   spaces ", "multiple-spaces")]
    [InlineData("A_B_C", "a-b-c")]
    [InlineData("Hello!!! World??", "hello-world")]
    public void TrySlugify_valid_names_return_slug(string input, string expected)
    {
        RoomSlugifier.TrySlugify(input, out var slug).Should().BeTrue();
        slug.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("!!!")]
    [InlineData("___")]
    public void TrySlugify_invalid_names_return_false(string? input)
    {
        RoomSlugifier.TrySlugify(input ?? "", out _).Should().BeFalse();
    }

    [Fact]
    public void TrySlugify_truncates_to_max_length()
    {
        var input = new string('a', RoomSlugifier.MaxSlugLength + 20);
        RoomSlugifier.TrySlugify(input, out var slug).Should().BeTrue();
        slug.Length.Should().BeLessThanOrEqualTo(RoomSlugifier.MaxSlugLength);
    }
}


