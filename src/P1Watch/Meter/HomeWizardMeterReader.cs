using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using P1Watch.Domain;

namespace P1Watch.Meter;

/// <summary>Reads live power from the HomeWizard P1 meter local API v1 (<c>GET /api/v1/data</c>).</summary>
public sealed class HomeWizardMeterReader(IHttpClientFactory httpClientFactory, TimeProvider timeProvider) : IMeterReader
{
    public const string HttpClientName = "HomeWizardP1";

    private static readonly Uri DataEndpoint = new("api/v1/data", UriKind.Relative);

    public async Task<PowerReading> ReadAsync(CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);

        try
        {
            using var response = await client.GetAsync(DataEndpoint, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var data = await response.Content
                .ReadFromJsonAsync(HomeWizardJsonContext.Default.HomeWizardData, cancellationToken)
                .ConfigureAwait(false);

            return data?.ActivePowerW is { } activePowerW
                ? new PowerReading(activePowerW, timeProvider.GetUtcNow())
                : throw new MeterReadException("Meter response did not contain 'active_power_w'.");
        }
        catch (HttpRequestException ex)
        {
            throw new MeterReadException($"HTTP request to the meter failed: {ex.Message}", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MeterReadException("HTTP request to the meter timed out.", ex);
        }
        catch (JsonException ex)
        {
            throw new MeterReadException("Meter returned invalid JSON.", ex);
        }
    }
}

/// <summary>Subset of the v1 data payload this app needs. Unknown fields are ignored.</summary>
internal sealed record HomeWizardData(
    [property: JsonPropertyName("active_power_w")] double? ActivePowerW);

[JsonSerializable(typeof(HomeWizardData))]
internal sealed partial class HomeWizardJsonContext : JsonSerializerContext;
