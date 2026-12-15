using Vision.Desktop.Core.Diagnostics;

namespace Vision.Desktop.Core.Tests;

public class HeadlessVerifyCommandTests
{
    [Theory]
    [InlineData(new[] { "--headless-verify", "in.jpg", "out.png" }, true)]
    [InlineData(new[] { "--minimized" }, false)]
    [InlineData(new string[0], false)]
    public void IsRequested_OnlyForLeadingFlag(string[] args, bool expected) =>
        Assert.Equal(expected, HeadlessVerifyCommand.IsRequested(args));

    [Fact]
    public async Task MissingPaths_ReturnsUsageError() =>
        Assert.Equal(2, await HeadlessVerifyCommand.RunAsync(["--headless-verify", "in.jpg"]));

    [Fact]
    public async Task UnknownOption_ReturnsUsageError() =>
        Assert.Equal(2, await HeadlessVerifyCommand.RunAsync(["--headless-verify", "in.jpg", "out.png", "--bogus"]));

    [Fact]
    public async Task NoBackgroundWithoutRoom_ReturnsUsageError() =>
        Assert.Equal(2, await HeadlessVerifyCommand.RunAsync(["--headless-verify", "in.jpg", "out.png", "--background", "none"]));
}
