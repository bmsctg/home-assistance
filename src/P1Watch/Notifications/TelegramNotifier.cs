using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace P1Watch.Notifications;

/// <summary>Sends via the Telegram Bot API <c>sendMessage</c> method as plain text (no markup escaping needed).</summary>
public sealed class TelegramNotifier(IHttpClientFactory httpClientFactory, IOptions<TelegramOptions> options) : INotifier
{
    public const string HttpClientName = "telegram";
    public static readonly Uri ApiBaseAddress = new("https://api.telegram.org/");

    private readonly TelegramOptions _options = options.Value;

    public string Name => "telegram";

    public async Task SendAsync(Notification notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        var prefix = notification.Severity == NotificationSeverity.Warning ? "⚡ " : "✅ ";
        var message = new TelegramMessage(_options.ChatId, $"{prefix}{notification.Title}\n{notification.Message}");

        // The bot token is part of the path; the named client has HTTP logging removed so it never reaches logs.
        // The "./" prefix is required: tokens look like "123:ABC", so "bot123:ABC/..." would parse as a URI scheme.
        var endpoint = new Uri($"./bot{_options.BotToken}/sendMessage", UriKind.Relative);

        using var content = new StringContent(
            JsonSerializer.Serialize(message, NotificationJsonContext.Default.TelegramMessage),
            Encoding.UTF8,
            MediaTypeNames.Application.Json);

        var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.PostAsync(endpoint, content, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }
}

internal sealed record TelegramMessage(
    [property: JsonPropertyName("chat_id")] string ChatId,
    [property: JsonPropertyName("text")] string Text);
