using System.Text.Json.Serialization;

namespace P1Watch.Notifications;

[JsonSerializable(typeof(NtfyMessage))]
[JsonSerializable(typeof(TelegramMessage))]
internal sealed partial class NotificationJsonContext : JsonSerializerContext;
