namespace P1Watch.Notifications;

public interface INotifier
{
    /// <summary>Short channel name for logs, e.g. "ntfy".</summary>
    string Name { get; }

    Task SendAsync(Notification notification, CancellationToken cancellationToken);
}
