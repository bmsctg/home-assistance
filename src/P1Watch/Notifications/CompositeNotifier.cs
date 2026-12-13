using Microsoft.Extensions.DependencyInjection;

namespace P1Watch.Notifications;

/// <summary>
/// Fans a notification out to every enabled channel in parallel. A failing channel is logged
/// and isolated so one broken channel (e.g. SMTP down) never blocks the others or the polling loop.
/// </summary>
public sealed partial class CompositeNotifier(
    [FromKeyedServices(CompositeNotifier.ChannelKey)] IEnumerable<INotifier> channels,
    ILogger<CompositeNotifier> logger) : INotifier
{
    /// <summary>DI key under which concrete channels are registered.</summary>
    public const string ChannelKey = "notification-channel";

    private readonly INotifier[] _channels = [.. channels];

    public string Name => "composite";

    public Task SendAsync(Notification notification, CancellationToken cancellationToken) =>
        Task.WhenAll(_channels.Select(channel => SendSafelyAsync(channel, notification, cancellationToken)));

    private async Task SendSafelyAsync(INotifier channel, Notification notification, CancellationToken cancellationToken)
    {
        try
        {
            await channel.SendAsync(notification, cancellationToken).ConfigureAwait(false);
            LogSent(channel.Name, notification.Title);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogFailed(ex, channel.Name, notification.Title);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Notification sent via {Channel}: {Title}")]
    private partial void LogSent(string channel, string title);

    [LoggerMessage(Level = LogLevel.Error, Message = "Notification via {Channel} failed: {Title}")]
    private partial void LogFailed(Exception exception, string channel, string title);
}
