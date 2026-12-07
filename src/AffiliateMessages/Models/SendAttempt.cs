namespace AffiliateMessages.Models;

public enum SendAttemptStatus
{
    Simulated,
    AcceptedByApi,
    Failed,
    NotProcessed
}

public sealed record SendAttempt(
    int Sequence,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset CompletedAtUtc,
    SendAttemptStatus Status,
    string? FailureReason = null,
    string? RemoteMessageId = null);
