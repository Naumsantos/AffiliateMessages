namespace AffiliateMessages.Models;

public enum SendMode
{
    Legacy,
    DryRun,
    Send
}

public enum EvolutionSessionState
{
    Open,
    Close,
    Connecting
}

public enum OutboundBatchStatus
{
    Completed,
    CompletedWithFailures,
    Cancelled,
    Rejected
}

public sealed record OutboundBatch(
    string RunId,
    string SourcePath,
    string? Destination,
    SendMode Mode,
    IReadOnlyList<OutboundMessage> Messages,
    EvolutionSessionState? SessionState,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    OutboundBatchStatus Status);
