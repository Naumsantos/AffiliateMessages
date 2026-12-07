using AffiliateMessages.Models;

namespace AffiliateMessages.Configuration;

public sealed record SendModeOptions(SendMode Mode, bool UiMode)
{
    private static readonly HashSet<string> ValueOptions = new(StringComparer.OrdinalIgnoreCase)
    {
        "--input",
        "--output",
        "--log",
        "--model",
        "--ollama-url"
    };

    public static SendModeOptions Parse(IReadOnlyList<string> arguments)
    {
        var send = false;
        var dryRun = false;
        var uiMode = false;

        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];

            if (string.Equals(argument, "--send", StringComparison.OrdinalIgnoreCase))
            {
                send = true;
                continue;
            }

            if (string.Equals(argument, "--dry-run", StringComparison.OrdinalIgnoreCase))
            {
                dryRun = true;
                continue;
            }

            if (string.Equals(argument, "--ui", StringComparison.OrdinalIgnoreCase))
            {
                uiMode = true;
                continue;
            }

            if (ValueOptions.Contains(argument))
            {
                if (index + 1 >= arguments.Count || arguments[index + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    throw new ArgumentException($"A opcao {argument} exige um valor.");
                }

                index++;
                continue;
            }

            throw new ArgumentException($"Opcao desconhecida ou malformada: {argument}");
        }

        if (send && dryRun)
        {
            throw new ArgumentException("Escolha apenas uma opcao: --send ou --dry-run.");
        }

        if (uiMode && (send || dryRun))
        {
            throw new ArgumentException("O modo --ui nao pode ser combinado com --send ou --dry-run.");
        }

        var mode = send
            ? SendMode.Send
            : dryRun
                ? SendMode.DryRun
                : SendMode.Legacy;

        return new SendModeOptions(mode, uiMode);
    }
}
