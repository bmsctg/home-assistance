namespace P1Watch.Notifications;

public enum NotificationSeverity
{
    Info,
    Warning,
}

/// <summary>Channel-agnostic message. Keep <see cref="Title"/> short; channels decide presentation.</summary>
public sealed record Notification(string Title, string Message, NotificationSeverity Severity);
