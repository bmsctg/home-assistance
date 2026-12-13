using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using P1Watch.Alerting;
using P1Watch.Meter;
using P1Watch.Notifications;
using P1Watch.Worker;

namespace P1Watch.DependencyInjection;

/// <summary>Composition root for the P1Watch worker.</summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddP1Watch(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);

        services.AddMeter(configuration);
        services.AddAlerting(configuration);
        services.AddNotifications(configuration);

        services.AddHostedService<PowerMonitorWorker>();
        return services;
    }

    private static void AddMeter(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddValidatedOptions<MeterOptions>(configuration, MeterOptions.SectionName);

        // LAN call every few seconds: no retries (the next tick is the retry), just a tight timeout.
        services.AddHttpClient(HomeWizardMeterReader.HttpClientName, (sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<MeterOptions>>().Value;
            client.BaseAddress = options.BaseAddress;
            client.Timeout = options.RequestTimeout;
        });

        services.AddSingleton<IMeterReader, HomeWizardMeterReader>();
        services.AddSingleton<MeterHealthMonitor>();
    }

    private static void AddAlerting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddValidatedOptions<AlertOptions>(configuration, AlertOptions.SectionName);
        services.AddSingleton<IAlertPolicy, ThresholdAlertPolicy>();
        services.AddSingleton<AlertNotificationFactory>();
    }

    private static void AddNotifications(this IServiceCollection services, IConfiguration configuration)
    {
        var enabledChannels = 0;

        if (IsEnabled(configuration, NtfyOptions.SectionName))
        {
            services.AddValidatedOptions<NtfyOptions>(configuration, NtfyOptions.SectionName);
            services.AddHttpClient(NtfyNotifier.HttpClientName).AddStandardResilienceHandler();
            services.AddKeyedSingleton<INotifier, NtfyNotifier>(CompositeNotifier.ChannelKey);
            enabledChannels++;
        }

        if (IsEnabled(configuration, TelegramOptions.SectionName))
        {
            services.AddValidatedOptions<TelegramOptions>(configuration, TelegramOptions.SectionName);
            services.AddHttpClient(TelegramNotifier.HttpClientName, client => client.BaseAddress = TelegramNotifier.ApiBaseAddress)
                .RemoveAllLoggers() // request URIs contain the bot token
                .AddStandardResilienceHandler();
            services.AddKeyedSingleton<INotifier, TelegramNotifier>(CompositeNotifier.ChannelKey);
            enabledChannels++;
        }

        if (IsEnabled(configuration, EmailOptions.SectionName))
        {
            services.AddValidatedOptions<EmailOptions>(configuration, EmailOptions.SectionName);
            services.AddKeyedSingleton<INotifier, EmailNotifier>(CompositeNotifier.ChannelKey);
            enabledChannels++;
        }

        if (enabledChannels == 0)
        {
            throw new InvalidOperationException(
                "No notification channel is enabled. Set P1Watch:Notifications:{Ntfy|Telegram|Email}:Enabled=true.");
        }

        services.AddSingleton<INotifier, CompositeNotifier>();
    }

    private static bool IsEnabled(IConfiguration configuration, string sectionName) =>
        configuration.GetValue<bool>($"{sectionName}:Enabled");

    private static void AddValidatedOptions<TOptions>(this IServiceCollection services, IConfiguration configuration, string sectionName)
        where TOptions : class =>
        services.AddOptions<TOptions>()
            .Bind(configuration.GetSection(sectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
}
