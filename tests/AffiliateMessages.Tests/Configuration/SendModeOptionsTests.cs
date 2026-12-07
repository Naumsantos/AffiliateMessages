using AffiliateMessages.Configuration;
using AffiliateMessages.Models;

namespace AffiliateMessages.Tests.Configuration;

public class SendModeOptionsTests
{
    [Fact]
    public void NoSendFlagSelectsLegacyMode()
    {
        var options = SendModeOptions.Parse([]);

        Assert.Equal(SendMode.Legacy, options.Mode);
        Assert.False(options.UiMode);
    }

    [Fact]
    public void SendAndDryRunAreMutuallyExclusive()
    {
        Assert.Throws<ArgumentException>(() => SendModeOptions.Parse(["--send", "--dry-run"]));
    }

    [Theory]
    [InlineData("--ui", "--send")]
    [InlineData("--ui", "--dry-run")]
    public void UiModeRejectsSending(string uiFlag, string sendFlag)
    {
        Assert.Throws<ArgumentException>(() => SendModeOptions.Parse([uiFlag, sendFlag]));
    }
}
