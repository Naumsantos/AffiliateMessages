using AffiliateMessages.Models;

namespace AffiliateMessages.Services;

public sealed class SendSummaryReporter
{
    private readonly TextWriter _output;

    public SendSummaryReporter(TextWriter? output = null)
    {
        _output = output ?? Console.Out;
    }

    public void Write(IReadOnlyCollection<SendAttempt> attempts)
    {
        var accepted = attempts.Count(attempt => attempt.Status == SendAttemptStatus.AcceptedByApi);
        var failed = attempts.Count(attempt => attempt.Status == SendAttemptStatus.Failed);
        var notProcessed = attempts.Count(attempt => attempt.Status == SendAttemptStatus.NotProcessed);
        var simulated = attempts.Count(attempt => attempt.Status == SendAttemptStatus.Simulated);

        _output.WriteLine("Resumo do lote:");
        _output.WriteLine($"Aceitas pela Evolution API: {accepted}");
        _output.WriteLine($"Falhas: {failed}");
        _output.WriteLine($"Não processadas: {notProcessed}");
        if (simulated > 0)
        {
            _output.WriteLine($"Simuladas: {simulated}");
        }
    }
}
