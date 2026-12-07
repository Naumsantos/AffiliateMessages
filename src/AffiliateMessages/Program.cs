using System.Diagnostics;
using System.Text.Json;
using AffiliateMessages.Api;
using AffiliateMessages.Configuration;
using AffiliateMessages.Models;
using AffiliateMessages.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

SendModeOptions sendMode;
try
{
    sendMode = SendModeOptions.Parse(args);
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 2;
}

var configurationArguments = args
    .Where(argument =>
        !string.Equals(argument, "--ui", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(argument, "--send", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(argument, "--dry-run", StringComparison.OrdinalIgnoreCase))
    .ToArray();
var argsByName = ParseArguments(configurationArguments);

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddCommandLine(configurationArguments)
    .Build();

var userSecretApiKey = sendMode.Mode == SendMode.Send
    ? new ConfigurationBuilder()
        .AddUserSecrets<EvolutionOptions>(optional: true)
        .Build()["Evolution:ApiKey"]
    : null;
var evolutionOptions = EvolutionConfigurationLoader.Load(
    configuration,
    requireLiveSend: sendMode.Mode == SendMode.Send,
    userSecretApiKey,
    Environment.GetEnvironmentVariable("Evolution__ApiKey"));

var options = new AppOptions();
options.OllamaUrl = configuration["OllamaUrl"] ?? options.OllamaUrl;
options.OllamaModel = configuration["OllamaModel"] ?? options.OllamaModel;
options.InputCsv = configuration["InputCsv"] ?? options.InputCsv;
options.OutputFile = configuration["OutputFile"] ?? options.OutputFile;
options.LogFile = configuration["LogFile"] ?? options.LogFile;
options.Divider = configuration["Divider"] ?? options.Divider;

using var loggerFactory = LoggerFactory.Create(builder =>
{
    builder.SetMinimumLevel(LogLevel.Information);
    builder.AddConsole();
});
var logger = loggerFactory.CreateLogger("AffiliateMessages");

var inputFile = GetArgument(argsByName, "input") ?? options.InputCsv;
var outputFile = GetArgument(argsByName, "output") ?? options.OutputFile;
var logFile = GetArgument(argsByName, "log") ?? options.LogFile;
var ollamaUrl = GetArgument(argsByName, "ollama-url") ?? options.OllamaUrl;
var model = GetArgument(argsByName, "model") ?? options.OllamaModel;

options.InputCsv = inputFile;
options.OutputFile = outputFile;
options.LogFile = logFile;
options.OllamaUrl = ollamaUrl;
options.OllamaModel = model;

if (sendMode.UiMode)
{
    await using var host = await LocalUiHost.StartAsync(options);
    logger.LogInformation("Interface local disponível em {Address}", host.Address);
    try
    {
        using var browser = Process.Start(new ProcessStartInfo(host.Address.ToString())
        {
            UseShellExecute = true
        });
        if (browser is null)
        {
            Console.WriteLine($"Abra esta URL no navegador: {host.Address}");
        }
    }
    catch (Exception exception)
    {
        logger.LogWarning(exception, "Não foi possível abrir o navegador automaticamente.");
        Console.WriteLine($"Abra esta URL no navegador: {host.Address}");
    }

    await host.WaitForShutdownAsync();
    return 0;
}

if (!File.Exists(inputFile))
{
    logger.LogError("Arquivo CSV nao encontrado: {InputFile}", inputFile);
    return 1;
}

File.WriteAllText(logFile, string.Empty);

using var httpClient = new HttpClient();
var processor = new MessageBatchProcessor(
    new CsvReader(),
    new OllamaClient(httpClient, options, loggerFactory.CreateLogger<OllamaClient>()),
    new InvalidLineLogger(logFile),
    new MessageWriter(),
    options.Divider);

await processor.ProcessAsync(inputFile, outputFile);
logger.LogInformation("Mensagens gravadas em {OutputFile}", outputFile);

if (sendMode.Mode == SendMode.Legacy)
{
    var completedAt = DateTimeOffset.UtcNow;
    var legacyBatch = new OutboundBatch(
        Guid.NewGuid().ToString("N"),
        Path.GetFullPath(outputFile),
        null,
        SendMode.Legacy,
        [],
        null,
        completedAt,
        completedAt,
        OutboundBatchStatus.Completed);
    new SendResultWriter().Write(legacyBatch, [], evolutionOptions, options.Divider);
    return 0;
}

IReadOnlyList<OutboundMessage> messages;
try
{
    messages = new MessageFileReader().Read(outputFile, options.Divider);
}
catch (IOException exception)
{
    logger.LogError(exception, "Nao foi possivel ler o arquivo de mensagens; nenhum envio foi iniciado.");
    return 1;
}
catch (UnauthorizedAccessException exception)
{
    logger.LogError(exception, "Sem permissao para ler o arquivo de mensagens; nenhum envio foi iniciado.");
    return 1;
}
catch (ArgumentException exception)
{
    logger.LogError(exception, "Configuracao invalida para leitura das mensagens; nenhum envio foi iniciado.");
    return 1;
}

if (sendMode.Mode == SendMode.DryRun)
{
    var startedAt = DateTimeOffset.UtcNow;
    using var cancellationSource = new CancellationTokenSource();
    ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
    {
        eventArgs.Cancel = true;
        cancellationSource.Cancel();
    };
    Console.CancelKeyPress += cancelHandler;

    IReadOnlyList<SendAttempt> attempts;
    try
    {
        var dryRunSender = new DryRunSender();
        var results = new List<SendAttempt>(messages.Count);
        for (var index = 0; index < messages.Count; index++)
        {
            if (cancellationSource.IsCancellationRequested)
            {
                AddNotProcessed(messages, index, results, "Simulacao cancelada.");
                break;
            }

            try
            {
                results.Add(await dryRunSender.SendAsync(
                    messages[index],
                    evolutionOptions.GroupId,
                    cancellationSource.Token));
            }
            catch (OperationCanceledException) when (cancellationSource.IsCancellationRequested)
            {
                AddNotProcessed(messages, index, results, "Simulacao cancelada.");
                break;
            }
        }

        attempts = results;
    }
    finally
    {
        Console.CancelKeyPress -= cancelHandler;
    }

    var dryRunStatus = attempts.Any(attempt => attempt.Status == SendAttemptStatus.NotProcessed)
        ? OutboundBatchStatus.Cancelled
        : attempts.Any(attempt => attempt.Status == SendAttemptStatus.Failed)
            ? OutboundBatchStatus.CompletedWithFailures
            : OutboundBatchStatus.Completed;
    var dryRunBatch = CreateOutboundBatch(
        outputFile,
        evolutionOptions.GroupId,
        SendMode.DryRun,
        messages,
        null,
        startedAt,
        dryRunStatus);
    new SendResultWriter().Write(dryRunBatch, attempts, evolutionOptions, options.Divider);
    new SendSummaryReporter().Write(attempts);
    return attempts.Any(attempt => attempt.Status is SendAttemptStatus.Failed or SendAttemptStatus.NotProcessed) ? 1 : 0;
}

var evolutionSender = new EvolutionSender(httpClient, evolutionOptions);
EvolutionSessionState? sessionState;
string? preflightFailureReason = null;
var liveStartedAt = DateTimeOffset.UtcNow;
using var liveCancellationSource = new CancellationTokenSource();
ConsoleCancelEventHandler liveCancelHandler = (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    liveCancellationSource.Cancel();
};
Console.CancelKeyPress += liveCancelHandler;
try
{
    sessionState = await evolutionSender.CheckConnectionStateAsync(liveCancellationSource.Token);
}
catch (HttpRequestException exception)
{
    logger.LogError(exception, "Nao foi possivel validar a sessao; nenhuma mensagem foi enviada.");
    sessionState = null;
    preflightFailureReason = "Falha ao validar a sessao; nenhuma mensagem foi processada.";
}
catch (JsonException exception)
{
    logger.LogError(exception, "Resposta invalida da verificacao de sessao; nenhuma mensagem foi enviada.");
    sessionState = null;
    preflightFailureReason = "Resposta invalida na validacao da sessao; nenhuma mensagem foi processada.";
}
catch (TaskCanceledException exception)
{
    logger.LogError(exception, "Tempo esgotado ao validar a sessao; nenhuma mensagem foi enviada.");
    sessionState = null;
    preflightFailureReason = "Tempo esgotado ao validar a sessao; nenhuma mensagem foi processada.";
}
catch (OperationCanceledException exception)
{
    logger.LogInformation(exception, "Validacao da sessao cancelada; nenhuma mensagem foi enviada.");
    sessionState = null;
    preflightFailureReason = "Validacao da sessao cancelada; nenhuma mensagem foi processada.";
}

IReadOnlyList<SendAttempt> liveAttempts;
if (preflightFailureReason is not null)
{
    liveAttempts = CreateNotProcessedAttempts(messages, preflightFailureReason);
}
else if (sessionState != EvolutionSessionState.Open)
{
    preflightFailureReason = "Sessao Evolution API nao esta aberta; nenhuma mensagem foi processada.";
    logger.LogError(
        "Sessao Evolution API nao esta aberta; lote bloqueado e nenhuma mensagem foi enviada. Estado: {State}",
        sessionState?.ToString() ?? "desconhecido");
    liveAttempts = CreateNotProcessedAttempts(messages, preflightFailureReason);
}
else
{
    var batchSender = new BatchSender(evolutionSender);
    liveAttempts = await batchSender.SendBatchAsync(
        messages,
        evolutionOptions.GroupId,
        evolutionOptions.MinDelaySeconds,
        evolutionOptions.MaxDelaySeconds,
        liveCancellationSource.Token);
}

Console.CancelKeyPress -= liveCancelHandler;
var liveStatus = liveCancellationSource.IsCancellationRequested
    ? OutboundBatchStatus.Cancelled
    : liveAttempts.Any(attempt => attempt.Status is SendAttemptStatus.Failed or SendAttemptStatus.NotProcessed)
        ? OutboundBatchStatus.CompletedWithFailures
        : OutboundBatchStatus.Completed;
var liveBatch = CreateOutboundBatch(
    outputFile,
    evolutionOptions.GroupId,
    SendMode.Send,
    messages,
    sessionState,
    liveStartedAt,
    liveStatus);
new SendResultWriter().Write(liveBatch, liveAttempts, evolutionOptions, options.Divider);
new SendSummaryReporter().Write(liveAttempts);
logger.LogInformation("Lote concluido: {AttemptCount} resultados.", liveAttempts.Count);
return preflightFailureReason is not null || liveCancellationSource.IsCancellationRequested ? 1 : 0;

static IReadOnlyDictionary<string, string> ParseArguments(string[] arguments)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var index = 0; index < arguments.Length - 1; index++)
    {
        if (arguments[index].StartsWith("--", StringComparison.Ordinal))
        {
            var name = arguments[index][2..];
            result[name] = arguments[index + 1];
        }
    }
    return result;
}

static string? GetArgument(IReadOnlyDictionary<string, string> arguments, string name)
{
    return arguments.TryGetValue(name, out var value) ? value : null;
}

static OutboundBatch CreateOutboundBatch(
    string sourcePath,
    string? destination,
    SendMode mode,
    IReadOnlyList<OutboundMessage> messages,
    EvolutionSessionState? sessionState,
    DateTimeOffset startedAt,
    OutboundBatchStatus status)
{
    var completedAt = DateTimeOffset.UtcNow;
    return new OutboundBatch(
        Guid.NewGuid().ToString("N"),
        Path.GetFullPath(sourcePath),
        destination,
        mode,
        messages,
        sessionState,
        startedAt,
        completedAt,
        status);
}

static IReadOnlyList<SendAttempt> CreateNotProcessedAttempts(
    IReadOnlyList<OutboundMessage> messages,
    string reason)
{
    var now = DateTimeOffset.UtcNow;
    return messages
        .Select(message => new SendAttempt(
            message.Sequence,
            StartedAtUtc: null,
            now,
            SendAttemptStatus.NotProcessed,
            reason))
        .ToArray();
}

static void AddNotProcessed(
    IReadOnlyList<OutboundMessage> messages,
    int startIndex,
    ICollection<SendAttempt> results,
    string reason)
{
    var now = DateTimeOffset.UtcNow;
    for (var index = startIndex; index < messages.Count; index++)
    {
        results.Add(new SendAttempt(
            messages[index].Sequence,
            StartedAtUtc: null,
            now,
            SendAttemptStatus.NotProcessed,
            reason));
    }
}
