using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

// Retry, timeouts and the circuit breaker around NHTSA calls, seen from the caller and from
// the stub (how many requests actually went out). Each test gets a fresh app (xUnit creates
// the class per test), because the circuit breaker remembers failures for the app's lifetime.
public sealed class ResilienceTests : IDisposable
{
    private const string Vin = "1FDXE4FS6KDC00002";

    // One try plus Retry:MaxRetryAttempts (2) from appsettings.json.
    private const int AttemptsPerCall = 3;

    private readonly ApiFactory _api = new();
    private readonly HttpClient _client;

    public ResilienceTests()
    {
        _api.Vpic.Responder = _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.Fixture("vpic-decode-clean.json"));
        _api.Recalls.Responder = _ => StubHttpMessageHandler.NoRecallsReply();

        _client = _api.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration(config =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    // The real threshold from appsettings.json, instead of ApiFactory's "never".
                    ["Nhtsa:Resilience:CircuitBreaker:MinimumThroughput"] = "5",
                    // Short timeouts, so the slow-NHTSA test takes a fraction of a second.
                    ["Nhtsa:Resilience:AttemptTimeout:Timeout"] = "00:00:00.2",
                    ["Nhtsa:Resilience:TotalRequestTimeout:Timeout"] = "00:00:05",
                })))
            .CreateClient();
    }

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task A_brief_outage_is_retried_and_the_caller_never_sees_it()
    {
        var calls = 0;
        _api.Vpic.Responder = _ => ++calls < 3
            ? StubHttpMessageHandler.AkamaiOutage()
            : StubHttpMessageHandler.Json(StubHttpMessageHandler.Fixture("vpic-decode-clean.json"));

        var response = await _client.GetAsync($"/api/vins/{Vin}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, _api.Vpic.Requests.Count);
    }

    [Fact]
    public async Task A_lasting_outage_is_retried_then_answered_with_503()
    {
        _api.Vpic.Responder = _ => StubHttpMessageHandler.AkamaiOutage();

        var response = await _client.GetAsync($"/api/vins/{Vin}");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(AttemptsPerCall, _api.Vpic.Requests.Count);
    }

    [Fact]
    public async Task A_slow_answer_is_abandoned_retried_then_answered_with_503()
    {
        _api.Vpic.Delay = TimeSpan.FromSeconds(10);

        var response = await _client.GetAsync($"/api/vins/{Vin}");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(AttemptsPerCall, _api.Vpic.Requests.Count);
    }

    // Recalls answers "no recalls" with 400. That's an answer, not a transient failure,
    // so it must not be retried.
    [Fact]
    public async Task Recalls_no_results_400_is_not_retried()
    {
        var response = await _client.PostAsJsonAsync("/api/units", new { vin = Vin });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(_api.Recalls.Requests);
    }

    [Fact]
    public async Task Repeated_failures_open_the_circuit_and_calls_stop_reaching_nhtsa()
    {
        _api.Vpic.Responder = _ => StubHttpMessageHandler.AkamaiOutage();

        // 2 calls = up to 6 attempts; the circuit opens after 5 failures (MinimumThroughput).
        await _client.GetAsync($"/api/vins/{Vin}");
        await _client.GetAsync($"/api/vins/{Vin}");
        var requestsBefore = _api.Vpic.Requests.Count;

        var response = await _client.GetAsync($"/api/vins/{Vin}");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(requestsBefore, _api.Vpic.Requests.Count);
    }
}
