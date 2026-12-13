using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace P1Watch.Notifications;

/// <summary>Publishes to ntfy (https://ntfy.sh or self-hosted) using the JSON publish API.</summary>
/// <remarks>JSON rather than header-based publishing avoids non-ASCII issues in HTTP headers.</remarks>
public sealed class NtfyNotifier(IHttpClientFactory httpClientFactory, IOptions<NtfyOptions> options) : INotifier
{
    public const string HttpClientName = "ntfy";

    private readonly NtfyOptions _options = options.Value;

    public string Name => "ntfy";

    public async Task SendAsync(Notification notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        var message = new NtfyMessage(
            Topic: _options.Topic,
            Title: notification.Title,
            Message: notification.Message,
            Priority: notification.Severity == NotificationSeverity.Warning ? 4 : 3,
            Tags: [notification.Severity == NotificationSeverity.Warning ? "zap" : "white_check_mark"]);

        using var request = new HttpRequestMessage(HttpMethod.Post, _options.ServerUrl)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(message, NotificationJsonContext.Default.NtfyMessage),
                Encoding.UTF8,
                MediaTypeNames.Application.Json),
        };

        if (!string.IsNullOrWhiteSpace(_options.AccessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.AccessToken);
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }
}

internal sealed record NtfyMessage(
    [property: JsonPropertyName("topic")] string Topic,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("priority")] int Priority,
    [property: JsonPropertyName("tags")] IReadOnlyList<string> Tags);
