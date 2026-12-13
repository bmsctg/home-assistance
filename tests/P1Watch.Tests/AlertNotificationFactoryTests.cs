using P1Watch.Notifications;

namespace P1Watch.Tests;

public sealed class AlertNotificationFactoryTests
{
    [Theory]
    [InlineData(30, "under 1 min")]
    [InlineData(180, "3 min")]
    [InlineData(3_599, "59 min")]
    [InlineData(3_900, "1 h 05 min")]
    public void Formats_durations_for_humans(int seconds, string expected) =>
        Assert.Equal(expected, AlertNotificationFactory.FormatDuration(TimeSpan.FromSeconds(seconds)));
}
