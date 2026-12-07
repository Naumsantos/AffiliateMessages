using AffiliateMessages.Models;

namespace AffiliateMessages.Services;

public sealed class DryRunSender : IMessageSender
{
    private readonly TextWriter _output;

    public DryRunSender(TextWriter? output = null)
    {
        _output = output ?? Console.Out;
    }

    public Task<SendAttempt> SendAsync(
        OutboundMessage message,
        string destination,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _output.WriteLine($"Simulacao - destino: {destination} - mensagem {message.Sequence}");
        _output.WriteLine(message.Text);

        var now = DateTimeOffset.UtcNow;
        return Task.FromResult(new SendAttempt(
            message.Sequence,
            now,
            now,
            SendAttemptStatus.Simulated));
    }
}
