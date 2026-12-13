using System.Net;
using Microsoft.Extensions.Options;
using P1Watch.Notifications;

namespace P1Watch.Tests;

public sealed class TelegramNotifierTests
{
    // Real bot tokens have the form "<bot id>:<secret>"; the colon is what once broke URI building.
    private const string BotToken = "123456789:AAH-test_Secret";

    [Fact]
    public async Task Posts_to_sendMessage_under_the_api_base_address()
    {
        HttpRequestMessage? sent = null;
        string? body = null;
        var notifier = CreateNotifier(request =>
        {
            sent = request;
            body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await notifier.SendAsync(
            new Notification("High power usage: 4.5 kW", "Above 4.0 kW", NotificationSeverity.Warning),
            CancellationToken.None);

        Assert.Equal(HttpMethod.Post, sent!.Method);
        Assert.Equal(new Uri($"https://api.telegram.org/bot{BotToken}/sendMessage"), sent.RequestUri);
        Assert.Contains("\"chat_id\":\"42\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Http_error_throws()
    {
        var notifier = CreateNotifier(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        await Assert.ThrowsAsync<HttpRequestException>(() => notifier.SendAsync(
            new Notification("t", "m", NotificationSeverity.Info), CancellationToken.None));
    }

    private static TelegramNotifier CreateNotifier(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        new(new StubHttpClientFactory(respond), Options.Create(new TelegramOptions { BotToken = BotToken, ChatId = "42" }));

    private sealed class StubHttpClientFactory(Func<HttpRequestMessage, HttpResponseMessage> respond) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(new StubHandler(respond)) { BaseAddress = TelegramNotifier.ApiBaseAddress };
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
