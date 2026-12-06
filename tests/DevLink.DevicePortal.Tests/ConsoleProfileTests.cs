using DevLink.DevicePortal;

namespace DevLink.DevicePortal.Tests;

public class ConsoleProfileTests
{
    [Theory]
    [InlineData("192.0.2.5", "https://192.0.2.5:11443/")]
    [InlineData("192.0.2.5:11443", "https://192.0.2.5:11443/")]
    [InlineData(" 192.0.2.5:8443/ ", "https://192.0.2.5:8443/")]
    [InlineData("https://xbox.lan:11443", "https://xbox.lan:11443/")]
    [InlineData("xbox.lan", "https://xbox.lan:11443/")]
    public void ParsesAddresses(string input, string expected) =>
        Assert.Equal(expected, ConsoleProfile.ParseAddress(input).ToString());
}
