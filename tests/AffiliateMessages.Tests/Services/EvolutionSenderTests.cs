using System.Net;
using System.Text;
using System.Text.Json;
using AffiliateMessages.Configuration;
using AffiliateMessages.Models;
using AffiliateMessages.Services;
using AffiliateMessages.Tests.Support;

namespace AffiliateMessages.Tests.Services;

public class EvolutionSenderTests
{
    [Fact]
    public async Task ConnectionPreflightReadsOpenState()
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse(HttpStatusCode.OK, """{"instance":{"state":"open"}}""")));
        using var client = new HttpClient(handler);
        var sender = new EvolutionSender(client, CreateOptions());

        var state = await sender.CheckConnectionStateAsync(CancellationToken.None);

        Assert.Equal(EvolutionSessionState.Open, state);
        Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, handler.Requests[0].Method);
        Assert.EndsWith("/instance/connectionState/test-instance", handler.Requests[0].RequestUri!.AbsolutePath);
        Assert.Equal("test-api-key", handler.Requests[0].Headers.GetValues("apikey").Single());
    }

    [Theory]
    [InlineData("close", EvolutionSessionState.Close)]
    [InlineData("connecting", EvolutionSessionState.Connecting)]
    public async Task ConnectionPreflightReturnsNonOpenStates(string state, EvolutionSessionState expected)
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse(
                HttpStatusCode.OK,
                JsonSerializer.Serialize(new { instance = new { state } }))));
        using var client = new HttpClient(handler);
        var sender = new EvolutionSender(client, CreateOptions());

        var result = await sender.CheckConnectionStateAsync(CancellationToken.None);

        Assert.Equal(expected, result);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task UnknownConnectionStateIsNotTreatedAsOpen()
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse(HttpStatusCode.OK, """{"instance":{"state":"unknown"}}""")));
        using var client = new HttpClient(handler);
        var sender = new EvolutionSender(client, CreateOptions());

        var result = await sender.CheckConnectionStateAsync(CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task FailedConnectionPreflightThrowsBeforeAnyMessageRequest()
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse(HttpStatusCode.ServiceUnavailable, """{"error":"offline"}""")));
        using var client = new HttpClient(handler);
        var sender = new EvolutionSender(client, CreateOptions());

        await Assert.ThrowsAsync<HttpRequestException>(
            () => sender.CheckConnectionStateAsync(CancellationToken.None));

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task SendTextPreservesBodyEnablesPreviewAndRecordsApiAcceptance()
    {
        string? requestBody = null;
        var handler = new FakeHttpMessageHandler(async (request, cancellationToken) =>
        {
            requestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return JsonResponse(
                HttpStatusCode.OK,
                """{"key":{"id":"remote-id"},"message":{},"status":"PENDING"}""");
        });
        using var client = new HttpClient(handler);
        var sender = new EvolutionSender(client, CreateOptions());
        var message = new OutboundMessage(1, "Oferta\nhttps://example.test/item");

        var result = await sender.SendAsync(message, "group@g.us", CancellationToken.None);

        Assert.Equal(SendAttemptStatus.AcceptedByApi, result.Status);
        Assert.Equal("remote-id", result.RemoteMessageId);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("test-api-key", request.Headers.GetValues("apikey").Single());
        Assert.Equal(
            """{"number":"group@g.us","textMessage":{"text":"Oferta\nhttps://example.test/item"},"linkPreview":true}""",
            requestBody);
    }

    private static EvolutionOptions CreateOptions()
    {
        return new EvolutionOptions
        {
            ApiBaseUrl = "https://evolution.test",
            InstanceName = "test-instance",
            GroupId = "group@g.us",
            ApiKey = "test-api-key"
        };
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, string body)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
    }
}
