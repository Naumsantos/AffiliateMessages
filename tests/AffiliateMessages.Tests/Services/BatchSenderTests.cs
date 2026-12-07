using AffiliateMessages.Models;
using AffiliateMessages.Services;

namespace AffiliateMessages.Tests.Services;

public class BatchSenderTests
{
    [Fact]
    public async Task SendsSequentiallyAndUsesInclusiveJitterWithoutFinalDelay()
    {
        var sender = new RecordingSender((message, _) =>
            Task.FromResult(CreateAttempt(message, SendAttemptStatus.AcceptedByApi)));
        var delay = new RecordingDelayProvider();
        var random = new RecordingRandomSource(10, 15);
        var batchSender = new BatchSender(sender, delay, random);
        var messages = new[]
        {
            new OutboundMessage(1, "first"),
            new OutboundMessage(2, "second"),
            new OutboundMessage(3, "third")
        };

        var results = await batchSender.SendBatchAsync(
            messages,
            "group@g.us",
            minDelaySeconds: 10,
            maxDelaySeconds: 15,
            CancellationToken.None);

        Assert.Equal(new[] { 1, 2, 3 }, sender.Sequences);
        Assert.Equal(new[] { 10, 15 }, delay.Delays.Select(value => (int)value.TotalSeconds));
        Assert.Equal(new[] { (10, 15), (10, 15) }, random.Ranges);
        Assert.Equal(3, results.Count);
    }

    [Fact]
    public async Task FailedMessageDoesNotStopLaterMessagesAndStillGetsDelay()
    {
        var sender = new RecordingSender((message, count) =>
        {
            if (count == 1)
            {
                throw new HttpRequestException("temporary failure");
            }

            return Task.FromResult(CreateAttempt(message, SendAttemptStatus.AcceptedByApi));
        });
        var delay = new RecordingDelayProvider();
        var batchSender = new BatchSender(sender, delay, new RecordingRandomSource(12));

        var results = await batchSender.SendBatchAsync(
            new[] { new OutboundMessage(1, "first"), new OutboundMessage(2, "second") },
            "group@g.us",
            minDelaySeconds: 10,
            maxDelaySeconds: 15,
            CancellationToken.None);

        Assert.Equal(new[] { 1, 2 }, sender.Sequences);
        Assert.Equal(SendAttemptStatus.Failed, results[0].Status);
        Assert.Equal(SendAttemptStatus.AcceptedByApi, results[1].Status);
        Assert.Single(delay.Delays);
    }

    [Fact]
    public async Task RejectsDelayMinimumBelowTenSeconds()
    {
        var batchSender = new BatchSender(
            new RecordingSender((message, _) => Task.FromResult(CreateAttempt(message, SendAttemptStatus.AcceptedByApi))),
            new RecordingDelayProvider(),
            new RecordingRandomSource(5));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            batchSender.SendBatchAsync(
                new[] { new OutboundMessage(1, "first") },
                "group@g.us",
                minDelaySeconds: 5,
                maxDelaySeconds: 10,
                CancellationToken.None));
    }

    private static SendAttempt CreateAttempt(OutboundMessage message, SendAttemptStatus status)
    {
        var now = DateTimeOffset.UtcNow;
        return new SendAttempt(message.Sequence, now, now, status);
    }

    private sealed class RecordingSender : IMessageSender
    {
        private readonly Func<OutboundMessage, int, Task<SendAttempt>> _send;

        public RecordingSender(Func<OutboundMessage, int, Task<SendAttempt>> send)
        {
            _send = send;
        }

        public List<int> Sequences { get; } = [];

        public Task<SendAttempt> SendAsync(
            OutboundMessage message,
            string destination,
            CancellationToken cancellationToken)
        {
            Sequences.Add(message.Sequence);
            return _send(message, Sequences.Count);
        }
    }

    private sealed class RecordingDelayProvider : IDelayProvider
    {
        public List<TimeSpan> Delays { get; } = [];

        public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            Delays.Add(delay);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingRandomSource : IRandomSource
    {
        private readonly Queue<int> _values;

        public RecordingRandomSource(params int[] values)
        {
            _values = new Queue<int>(values);
        }

        public List<(int MinInclusive, int MaxExclusive)> Ranges { get; } = [];

        public int NextInclusive(int minInclusive, int maxInclusive)
        {
            Ranges.Add((minInclusive, maxInclusive));
            return _values.Dequeue();
        }
    }
}
