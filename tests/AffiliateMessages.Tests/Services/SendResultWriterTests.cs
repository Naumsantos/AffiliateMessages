using AffiliateMessages.Configuration;
using AffiliateMessages.Models;
using AffiliateMessages.Services;
using System.Text.Json;

namespace AffiliateMessages.Tests.Services;

public class SendResultWriterTests
{
    [Fact]
    public void WritesOrderedPerMessageRecordsAndOnlyUnconfirmedLiveMessages()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var options = CreateOptions(directory);
            var messages = new[]
            {
                new OutboundMessage(1, "accepted"),
                new OutboundMessage(2, "failed"),
                new OutboundMessage(3, "not processed")
            };
            var batch = CreateBatch(SendMode.Send, messages);
            var attempts = new[]
            {
                CreateAttempt(3, SendAttemptStatus.NotProcessed, "Preflight blocked"),
                CreateAttempt(1, SendAttemptStatus.AcceptedByApi),
                CreateAttempt(2, SendAttemptStatus.Failed, "HTTP 500")
            };

            new SendResultWriter().Write(batch, attempts, options, "====================");

            var records = File.ReadAllLines(options.SendLogPath);
            Assert.Equal(3, records.Length);
            Assert.Contains("\"runId\":\"run-1\"", records[0]);
            Assert.Contains("\"sequence\":1", records[0]);
            Assert.Contains("\"status\":\"ACCEPTED_BY_API\"", records[0]);
            Assert.Contains("\"status\":\"FAILED\"", records[1]);
            Assert.Contains("\"failureReason\":\"HTTP 500\"", records[1]);
            Assert.Contains("\"status\":\"NOT_PROCESSED\"", records[2]);
            Assert.Equal(
                $"failed{Environment.NewLine}===================={Environment.NewLine}not processed",
                File.ReadAllText(options.FailedMessagesPath));
            Assert.DoesNotContain("api-key", string.Join(Environment.NewLine, records));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void DryRunAndLegacyClearStaleFailureOutput()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var options = CreateOptions(directory);
            File.WriteAllText(options.FailedMessagesPath, "old failure");
            var message = new OutboundMessage(1, "simulated");
            var writer = new SendResultWriter();

            writer.Write(
                CreateBatch(SendMode.DryRun, [message]),
                [CreateAttempt(1, SendAttemptStatus.Failed, "unexpected simulation issue")],
                options,
                "====================");
            Assert.Empty(File.ReadAllText(options.FailedMessagesPath));
            Assert.Contains("\"status\":\"FAILED\"", File.ReadAllText(options.SendLogPath));

            File.WriteAllText(options.FailedMessagesPath, "old failure");
            writer.Write(CreateBatch(SendMode.Legacy, [], OutboundBatchStatus.Completed), [], options, "====================");

            Assert.Empty(File.ReadAllText(options.FailedMessagesPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void AllAcceptedRunLeavesFailureFileEmpty()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var options = CreateOptions(directory);
            File.WriteAllText(options.FailedMessagesPath, "old failure");
            var messages = new[] { new OutboundMessage(1, "accepted") };
            var attempts = new[] { CreateAttempt(1, SendAttemptStatus.AcceptedByApi) };

            new SendResultWriter().Write(
                CreateBatch(SendMode.Send, messages),
                attempts,
                options,
                "====================");

            Assert.Empty(File.ReadAllText(options.FailedMessagesPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static EvolutionOptions CreateOptions(string directory)
    {
        return new EvolutionOptions
        {
            SendLogPath = Path.Combine(directory, "send-log.txt"),
            FailedMessagesPath = Path.Combine(directory, "failed-messages.txt")
        };
    }

    private static OutboundBatch CreateBatch(
        SendMode mode,
        IReadOnlyList<OutboundMessage> messages,
        OutboundBatchStatus status = OutboundBatchStatus.CompletedWithFailures)
    {
        var now = DateTimeOffset.UtcNow;
        return new OutboundBatch(
            "run-1",
            "messages.txt",
            "group@g.us",
            mode,
            messages,
            mode == SendMode.Send ? EvolutionSessionState.Open : null,
            now,
            now,
            status);
    }

    private static SendAttempt CreateAttempt(
        int sequence,
        SendAttemptStatus status,
        string? failureReason = null)
    {
        var now = DateTimeOffset.UtcNow;
        return new SendAttempt(sequence, now, now, status, failureReason);
    }

    private static string CreateTemporaryDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"send-results-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
