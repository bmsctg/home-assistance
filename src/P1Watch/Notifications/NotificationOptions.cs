using System.ComponentModel.DataAnnotations;
using MailKit.Security;

namespace P1Watch.Notifications;

// Channel options are only bound and validated when that channel is enabled,
// so [Required] here means "required if Enabled=true".

public sealed class NtfyOptions
{
    public const string SectionName = "P1Watch:Notifications:Ntfy";

    public bool Enabled { get; set; }

    [Required]
    public Uri ServerUrl { get; set; } = new("https://ntfy.sh/");

    /// <summary>On public ntfy.sh anyone who knows the topic can read it: use a long random name.</summary>
    [Required, RegularExpression("^[A-Za-z0-9_-]{1,64}$")]
    public string Topic { get; set; } = string.Empty;

    /// <summary>Optional access token (tk_...) for protected topics or self-hosted servers.</summary>
    public string? AccessToken { get; set; }
}

public sealed class TelegramOptions
{
    public const string SectionName = "P1Watch:Notifications:Telegram";

    public bool Enabled { get; set; }

    [Required]
    public string BotToken { get; set; } = string.Empty;

    [Required]
    public string ChatId { get; set; } = string.Empty;
}

public sealed class EmailOptions
{
    public const string SectionName = "P1Watch:Notifications:Email";

    public bool Enabled { get; set; }

    [Required]
    public string Host { get; set; } = string.Empty;

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.StartTls;

    public string? Username { get; set; }

    public string? Password { get; set; }

    [Required, EmailAddress]
    public string From { get; set; } = string.Empty;

    [Required, MinLength(1)]
    public IList<string> To { get; init; } = [];
}
