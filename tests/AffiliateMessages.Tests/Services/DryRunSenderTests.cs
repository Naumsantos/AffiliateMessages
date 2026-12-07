using AffiliateMessages.Models;
using AffiliateMessages.Services;

namespace AffiliateMessages.Tests.Services;

public class DryRunSenderTests
{
    [Fact]
    public async Task DisplaysDestinationSequenceAndOriginalBodyAsSimulated()
    {
        using var output = new StringWriter();
        var sender = new DryRunSender(output);
        var message = new OutboundMessage(2, "Oferta\nhttps://example.test/item");

        var result = await sender.SendAsync(message, "group@g.us", CancellationToken.None);

        Assert.Equal(SendAttemptStatus.Simulated, result.Status);
        Assert.Contains("group@g.us", output.ToString());
        Assert.Contains("2", output.ToString());
        Assert.Contains(message.Text, output.ToString());
    }
}
