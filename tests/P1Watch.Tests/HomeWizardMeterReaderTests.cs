using System.Net;
using System.Text;
using P1Watch.Meter;

namespace P1Watch.Tests;

public sealed class HomeWizardMeterReaderTests
{
    // Trimmed sample of a real HWE-P1 /api/v1/data payload.
    private const string SamplePayload = """
        {
          "wifi_ssid": "home",
          "wifi_strength": 78,
          "smr_version": 50,
          "meter_model": "Landis + Gyr",
          "unique_id": "00112233445566778899AABBCCDDEEFF",
          "active_tariff": 1,
          "total_power_import_kwh": 13779.338,
          "total_power_export_kwh": 0,
          "active_power_w": 6123.5,
          "active_power_l1_w": 2041,
          "active_power_l2_w": 2040,
          "active_power_l3_w": 2042.5
        }
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Parses_active_power_and_stamps_with_time_provider()
    {
        var reader = CreateReader(_ => Json(SamplePayload));

        var reading = await reader.ReadAsync(CancellationToken.None);

        Assert.Equal(6123.5, reading.ActivePowerW);
        Assert.Equal(Now, reading.Timestamp);
    }

    [Fact]
    public async Task Requests_the_v1_data_endpoint()
    {
        Uri? requested = null;
        var reader = CreateReader(request =>
        {
            requested = request.RequestUri;
            return Json(SamplePayload);
        });

        await reader.ReadAsync(CancellationToken.None);

        Assert.Equal(new Uri("http://192.168.0.23/api/v1/data"), requested);
    }

    [Fact]
    public async Task Missing_field_is_a_meter_read_exception()
    {
        var reader = CreateReader(_ => Json("""{"wifi_ssid":"home"}"""));

        await Assert.ThrowsAsync<MeterReadException>(() => reader.ReadAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Http_error_is_a_meter_read_exception()
    {
        var reader = CreateReader(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        await Assert.ThrowsAsync<MeterReadException>(() => reader.ReadAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Invalid_json_is_a_meter_read_exception()
    {
        var reader = CreateReader(_ => Json("<html>"));

        await Assert.ThrowsAsync<MeterReadException>(() => reader.ReadAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Connection_failure_is_a_meter_read_exception()
    {
        var reader = CreateReader(_ => throw new HttpRequestException("No route to host"));

        await Assert.ThrowsAsync<MeterReadException>(() => reader.ReadAsync(CancellationToken.None));
    }

    private static HomeWizardMeterReader CreateReader(Func<HttpRequestMessage, HttpResponseMessage> respond) =>
        new(new StubHttpClientFactory(respond), new FixedTimeProvider(Now));

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class StubHttpClientFactory(Func<HttpRequestMessage, HttpResponseMessage> respond) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(new StubHandler(respond)) { BaseAddress = new Uri("http://192.168.0.23/") };
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
