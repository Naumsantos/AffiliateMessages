using AffiliateMessages.Models;

namespace AffiliateMessages.Services;

public sealed class MessageFileReader
{
    public IReadOnlyList<OutboundMessage> Read(string filePath, string divider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(divider);

        var contents = File.ReadAllText(filePath);
        var lines = contents.Split(
            ["\r\n", "\n", "\r"],
            StringSplitOptions.None);
        var messages = new List<OutboundMessage>();
        var currentLines = new List<string>();

        foreach (var line in lines)
        {
            if (string.Equals(line, divider, StringComparison.Ordinal))
            {
                AddCurrentMessage();
                currentLines.Clear();
                continue;
            }

            currentLines.Add(line);
        }

        AddCurrentMessage();

        if (messages.Count == 0)
        {
            throw new InvalidDataException("O arquivo de mensagens nao contem mensagens validas.");
        }

        return messages;

        void AddCurrentMessage()
        {
            var text = string.Join(Environment.NewLine, currentLines);
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            messages.Add(new OutboundMessage(messages.Count + 1, text));
        }
    }
}
