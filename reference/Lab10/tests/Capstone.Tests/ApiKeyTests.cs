using Capstone.Api;

namespace Capstone.Tests;

/// <summary>
/// The key check is one small pure function, so it gets tested like one — including the case that
/// matters most and is easiest to get wrong: nothing configured.
/// </summary>
public class ApiKeyTests
{
    [Fact]
    public void The_configured_key_matches() => Assert.True(ApiKey.Matches("s3cret-and-long", "s3cret-and-long"));

    [Theory]
    [InlineData("s3cret-and-long", "s3cret-and-lonG")]
    [InlineData("s3cret-and-long", "s3cret")]
    [InlineData("s3cret-and-long", "")]
    [InlineData("s3cret-and-long", null)]
    public void Anything_else_does_not(string configured, string? presented) =>
        Assert.False(ApiKey.Matches(configured, presented));

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("", "anything")]
    public void With_no_key_configured_nothing_matches(string? configured, string? presented) =>
        Assert.False(ApiKey.Matches(configured, presented));
}
