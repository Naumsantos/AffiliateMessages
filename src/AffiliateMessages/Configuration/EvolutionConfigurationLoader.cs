using Microsoft.Extensions.Configuration;

namespace AffiliateMessages.Configuration;

public static class EvolutionConfigurationLoader
{
    public static EvolutionOptions Load(
        IConfiguration configuration,
        bool requireLiveSend,
        string? userSecretApiKey,
        string? environmentApiKey)
    {
        var options = new EvolutionOptions
        {
            ApiBaseUrl = configuration["Evolution:ApiBaseUrl"] ?? "http://localhost:8080",
            InstanceName = configuration["Evolution:InstanceName"] ?? string.Empty,
            GroupId = configuration["Evolution:GroupId"] ?? string.Empty,
            ApiKey = FirstConfigured(environmentApiKey, userSecretApiKey),
            MinDelaySeconds = requireLiveSend ? ReadInteger(configuration, "Evolution:MinDelaySeconds", 10) : 10,
            MaxDelaySeconds = requireLiveSend ? ReadInteger(configuration, "Evolution:MaxDelaySeconds", 15) : 15,
            SendLogPath = configuration["Evolution:SendLogPath"] ?? "send-log.txt",
            FailedMessagesPath = configuration["Evolution:FailedMessagesPath"] ?? "failed-messages.txt"
        };

        options.Validate(requireLiveSend);
        return options;
    }

    private static string? FirstConfigured(params string?[] values)
    {
        return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
    }

    private static int ReadInteger(IConfiguration configuration, string key, int defaultValue)
    {
        var value = configuration[key];
        if (value is null)
        {
            return defaultValue;
        }

        if (int.TryParse(value, out var parsed))
        {
            return parsed;
        }

        throw new InvalidOperationException($"A configuracao {key} deve ser um numero inteiro.");
    }
}
