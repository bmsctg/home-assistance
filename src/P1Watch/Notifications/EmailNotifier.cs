using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Text;

namespace P1Watch.Notifications;

/// <summary>
/// Sends plain-text email over SMTP with MailKit (System.Net.Mail.SmtpClient is not recommended for new code).
/// Connects per message: alerts are rare, and this avoids managing a long-lived, idle-timed-out connection.
/// </summary>
public sealed class EmailNotifier(IOptions<EmailOptions> options) : INotifier
{
    private static readonly TimeSpan SmtpTimeout = TimeSpan.FromSeconds(20);

    private readonly EmailOptions _options = options.Value;

    public string Name => "email";

    public async Task SendAsync(Notification notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        using var message = BuildMessage(notification);
        using var smtp = new SmtpClient { Timeout = (int)SmtpTimeout.TotalMilliseconds };

        await smtp.ConnectAsync(_options.Host, _options.Port, _options.Security, cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrEmpty(_options.Username))
        {
            await smtp.AuthenticateAsync(_options.Username, _options.Password ?? string.Empty, cancellationToken).ConfigureAwait(false);
        }

        await smtp.SendAsync(message, cancellationToken).ConfigureAwait(false);
        await smtp.DisconnectAsync(quit: true, cancellationToken).ConfigureAwait(false);
    }

    private MimeMessage BuildMessage(Notification notification)
    {
        var message = new MimeMessage
        {
            Subject = $"[P1Watch] {notification.Title}",
            Body = new TextPart(TextFormat.Plain) { Text = notification.Message },
        };

        message.From.Add(MailboxAddress.Parse(_options.From));
        foreach (var recipient in _options.To)
        {
            message.To.Add(MailboxAddress.Parse(recipient));
        }

        if (notification.Severity == NotificationSeverity.Warning)
        {
            message.Priority = MessagePriority.Urgent;
        }

        return message;
    }
}
