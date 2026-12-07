namespace AffiliateMessages.Configuration;

public sealed class EvolutionOptions
{
    public string ApiBaseUrl { get; set; } = "http://localhost:8080";
    public string InstanceName { get; set; } = string.Empty;
    public string GroupId { get; set; } = string.Empty;
    public string? ApiKey { get; set; }
    public int MinDelaySeconds { get; set; } = 10;
    public int MaxDelaySeconds { get; set; } = 15;
    public string SendLogPath { get; set; } = "send-log.txt";
    public string FailedMessagesPath { get; set; } = "failed-messages.txt";

    public void Validate(bool requireLiveSend)
    {
        if (!requireLiveSend)
        {
            return;
        }

        if (MinDelaySeconds < 10)
        {
            throw new InvalidOperationException("O intervalo minimo de envio deve ser de pelo menos 10 segundos.");
        }

        if (MaxDelaySeconds < MinDelaySeconds)
        {
            throw new InvalidOperationException("O intervalo maximo deve ser maior ou igual ao intervalo minimo.");
        }

        if (!Uri.TryCreate(ApiBaseUrl, UriKind.Absolute, out _))
        {
            throw new InvalidOperationException("A URL base da Evolution API deve ser absoluta.");
        }

        if (string.IsNullOrWhiteSpace(InstanceName))
        {
            throw new InvalidOperationException("O nome da instancia da Evolution API e obrigatorio para envio.");
        }

        if (string.IsNullOrWhiteSpace(GroupId))
        {
            throw new InvalidOperationException("O identificador do grupo e obrigatorio para envio.");
        }

        if (string.IsNullOrWhiteSpace(ApiKey))
        {
            throw new InvalidOperationException("Configure a chave da Evolution API via user-secrets ou variavel de ambiente.");
        }

        if (!IsLocalOutputPath(SendLogPath) || !IsLocalOutputPath(FailedMessagesPath))
        {
            throw new InvalidOperationException("Os arquivos de resultado devem usar caminhos locais.");
        }
    }

    private static bool IsLocalOutputPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return !Uri.TryCreate(path, UriKind.Absolute, out var uri) || uri.IsFile;
    }
}
