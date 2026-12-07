using System.Text;
using System.Text.Json;
using AffiliateMessages.Configuration;
using AffiliateMessages.Models;

namespace AffiliateMessages.Services;

public sealed class SendResultWriter
{
    public void Write(
        OutboundBatch batch,
        IReadOnlyList<SendAttempt> attempts,
        EvolutionOptions options,
        string divider)
    {
        if (batch.Mode == SendMode.Legacy)
        {
            WriteLocalFile(options.FailedMessagesPath, string.Empty);
            return;
        }

        var messagesBySequence = batch.Messages.ToDictionary(message => message.Sequence);
        var orderedAttempts = attempts.OrderBy(attempt => attempt.Sequence).ToArray();
        if (orderedAttempts.Length != batch.Messages.Count
            || orderedAttempts.Select(attempt => attempt.Sequence).Distinct().Count() != batch.Messages.Count
            || orderedAttempts.Any(attempt => !messagesBySequence.ContainsKey(attempt.Sequence)))
        {
            throw new InvalidOperationException("O resultado deve conter exatamente uma entrada por mensagem do lote.");
        }

        var records = orderedAttempts.Select(attempt => JsonSerializer.Serialize(new
        {
            runId = batch.RunId,
            timestampUtc = attempt.CompletedAtUtc,
            sequence = attempt.Sequence,
            status = ToLogStatus(attempt.Status),
            failureReason = attempt.FailureReason
        }));
        WriteLocalFile(options.SendLogPath, string.Join(Environment.NewLine, records));

        var failedContents = string.Empty;
        if (batch.Mode == SendMode.Send)
        {
            var unconfirmedSequences = orderedAttempts
                .Where(attempt => attempt.Status is SendAttemptStatus.Failed or SendAttemptStatus.NotProcessed)
                .Select(attempt => attempt.Sequence)
                .ToHashSet();
            var failedMessages = batch.Messages
                .Where(message => unconfirmedSequences.Contains(message.Sequence))
                .Select(message => message.Text);
            failedContents = string.Join(
                $"{Environment.NewLine}{divider}{Environment.NewLine}",
                failedMessages);
        }

        WriteLocalFile(options.FailedMessagesPath, failedContents);
    }

    private static string ToLogStatus(SendAttemptStatus status)
    {
        return status switch
        {
            SendAttemptStatus.Simulated => "SIMULATED",
            SendAttemptStatus.AcceptedByApi => "ACCEPTED_BY_API",
            SendAttemptStatus.Failed => "FAILED",
            SendAttemptStatus.NotProcessed => "NOT_PROCESSED",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Estado de envio desconhecido.")
        };
    }

    private static void WriteLocalFile(string path, string contents)
    {
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(fullPath, contents, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
