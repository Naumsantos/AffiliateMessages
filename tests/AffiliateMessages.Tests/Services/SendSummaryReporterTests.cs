using AffiliateMessages.Models;
using AffiliateMessages.Services;

namespace AffiliateMessages.Tests.Services;

public class SendSummaryReporterTests
{
    [Fact]
    public void ReportsOutcomeCountsWithoutClaimingDeliveryOrRead()
    {
        using var output = new StringWriter();
        var reporter = new SendSummaryReporter(output);
        var now = DateTimeOffset.UtcNow;
        var attempts = new[]
        {
            new SendAttempt(1, now, now, SendAttemptStatus.AcceptedByApi),
            new SendAttempt(2, now, now, SendAttemptStatus.Failed, "HTTP 500"),
            new SendAttempt(3, null, now, SendAttemptStatus.NotProcessed),
            new SendAttempt(4, now, now, SendAttemptStatus.Simulated)
        };

        reporter.Write(attempts);

        var summary = output.ToString();
        Assert.Contains("Aceitas pela Evolution API: 1", summary);
        Assert.Contains("Falhas: 1", summary);
        Assert.Contains("Não processadas: 1", summary);
        Assert.Contains("Simuladas: 1", summary);
        Assert.DoesNotContain("entregue", summary, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("lida", summary, StringComparison.OrdinalIgnoreCase);
    }
}
