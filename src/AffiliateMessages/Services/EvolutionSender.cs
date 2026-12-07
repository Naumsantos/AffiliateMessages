using System.Net;
using System.Text;
using System.Text.Json;
using AffiliateMessages.Configuration;
using AffiliateMessages.Models;

namespace AffiliateMessages.Services;

public sealed class EvolutionSender : IMessageSender
{
    private readonly HttpClient _httpClient;
    private readonly EvolutionOptions _options;
    private readonly Uri _baseUri;

    public EvolutionSender(HttpClient httpClient, EvolutionOptions options)
    {
        _httpClient = httpClient;
        _options = options;
        _baseUri = new Uri(options.ApiBaseUrl.TrimEnd('/') + "/", UriKind.Absolute);
    }

    public async Task<EvolutionSessionState?> CheckConnectionStateAsync(CancellationToken cancellationToken)
    {
        var uri = new Uri(
            _baseUri,
            $"instance/connectionState/{Uri.EscapeDataString(_options.InstanceName)}");
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        AddApiKey(request);

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new HttpRequestException(
                $"A verificacao da sessao Evolution API retornou HTTP {(int)response.StatusCode}.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (!document.RootElement.TryGetProperty("instance", out var instance)
            || !instance.TryGetProperty("state", out var state)
            || state.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return Enum.TryParse<EvolutionSessionState>(state.GetString(), ignoreCase: true, out var parsed)
            ? parsed
            : null;
    }

    public async Task<SendAttempt> SendAsync(
        OutboundMessage message,
        string destination,
        CancellationToken cancellationToken)
    {
        var startedAt = DateTimeOffset.UtcNow;
        var uri = new Uri(
            _baseUri,
            $"message/sendText/{Uri.EscapeDataString(_options.InstanceName)}");
        var payload = new
        {
            number = destination,
            textMessage = new { text = message.Text },
            linkPreview = true
        };
        var json = JsonSerializer.Serialize(payload);
        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        AddApiKey(request);

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return new SendAttempt(
                message.Sequence,
                startedAt,
                DateTimeOffset.UtcNow,
                SendAttemptStatus.Failed,
                $"A Evolution API retornou HTTP {(int)response.StatusCode}.");
        }

        var remoteMessageId = await ReadRemoteMessageIdAsync(response.Content, cancellationToken);
        return new SendAttempt(
            message.Sequence,
            startedAt,
            DateTimeOffset.UtcNow,
            SendAttemptStatus.AcceptedByApi,
            RemoteMessageId: remoteMessageId);
    }

    private void AddApiKey(HttpRequestMessage request)
    {
        if (!request.Headers.TryAddWithoutValidation("apikey", _options.ApiKey))
        {
            throw new InvalidOperationException("Nao foi possivel configurar a autenticacao da Evolution API.");
        }
    }

    private static async Task<string?> ReadRemoteMessageIdAsync(
        HttpContent content,
        CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength == 0)
        {
            return null;
        }

        try
        {
            await using var stream = await content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (document.RootElement.TryGetProperty("key", out var key)
                && key.TryGetProperty("id", out var id)
                && id.ValueKind == JsonValueKind.String)
            {
                return id.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
