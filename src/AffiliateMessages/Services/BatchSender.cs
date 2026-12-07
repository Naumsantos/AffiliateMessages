using AffiliateMessages.Models;

namespace AffiliateMessages.Services;

public sealed class BatchSender
{
    private readonly IMessageSender _sender;
    private readonly IDelayProvider _delayProvider;
    private readonly IRandomSource _randomSource;

    public BatchSender(
        IMessageSender sender,
        IDelayProvider? delayProvider = null,
        IRandomSource? randomSource = null)
    {
        _sender = sender;
        _delayProvider = delayProvider ?? new TaskDelayProvider();
        _randomSource = randomSource ?? new SystemRandomSource();
    }

    public async Task<IReadOnlyList<SendAttempt>> SendBatchAsync(
        IReadOnlyList<OutboundMessage> messages,
        string destination,
        int minDelaySeconds,
        int maxDelaySeconds,
        CancellationToken cancellationToken)
    {
        if (minDelaySeconds < 10)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minDelaySeconds),
                "O intervalo minimo deve ser de pelo menos 10 segundos.");
        }

        if (maxDelaySeconds < minDelaySeconds)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxDelaySeconds),
                "O intervalo maximo deve ser maior ou igual ao minimo.");
        }

        var results = new List<SendAttempt>(messages.Count);
        for (var index = 0; index < messages.Count; index++)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                AddNotProcessed(messages, index, results);
                break;
            }

            var message = messages[index];
            SendAttempt result;
            try
            {
                result = await _sender.SendAsync(message, destination, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                result = CreateFailure(message, "Envio cancelado; o resultado remoto pode ser incerto.");
                results.Add(result);
                AddNotProcessed(messages, index + 1, results);
                break;
            }
            catch (TaskCanceledException)
            {
                result = CreateFailure(message, "A requisicao expirou; verifique o grupo antes de reprocessar.");
            }
            catch (HttpRequestException exception)
            {
                result = CreateFailure(message, exception.Message);
            }

            results.Add(result);

            if (index == messages.Count - 1)
            {
                continue;
            }

            var delaySeconds = _randomSource.NextInclusive(minDelaySeconds, maxDelaySeconds);
            if (delaySeconds < minDelaySeconds || delaySeconds > maxDelaySeconds)
            {
                throw new InvalidOperationException("A fonte aleatoria retornou um intervalo fora dos limites configurados.");
            }

            try
            {
                await _delayProvider.DelayAsync(TimeSpan.FromSeconds(delaySeconds), cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                AddNotProcessed(messages, index + 1, results);
                break;
            }
        }

        return results;
    }

    private static SendAttempt CreateFailure(OutboundMessage message, string reason)
    {
        var now = DateTimeOffset.UtcNow;
        return new SendAttempt(
            message.Sequence,
            now,
            now,
            SendAttemptStatus.Failed,
            reason);
    }

    private static void AddNotProcessed(
        IReadOnlyList<OutboundMessage> messages,
        int startIndex,
        ICollection<SendAttempt> results)
    {
        for (var index = startIndex; index < messages.Count; index++)
        {
            results.Add(new SendAttempt(
                messages[index].Sequence,
                StartedAtUtc: null,
                DateTimeOffset.UtcNow,
                SendAttemptStatus.NotProcessed,
                "Mensagem nao processada devido ao cancelamento do lote."));
        }
    }

    private sealed class TaskDelayProvider : IDelayProvider
    {
        public async Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
        {
            var chunk = TimeSpan.FromDays(1);
            while (delay > TimeSpan.Zero)
            {
                var currentDelay = delay > chunk ? chunk : delay;
                await Task.Delay(currentDelay, cancellationToken);
                delay -= currentDelay;
            }
        }
    }

    private sealed class SystemRandomSource : IRandomSource
    {
        public int NextInclusive(int minInclusive, int maxInclusive)
        {
            return (int)Random.Shared.NextInt64(minInclusive, (long)maxInclusive + 1);
        }
    }
}
