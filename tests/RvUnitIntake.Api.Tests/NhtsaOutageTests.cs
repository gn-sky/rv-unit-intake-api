using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

// What callers see when NHTSA is down: 503 Service Unavailable with a ProblemDetails body
// and Retry-After, never a 500. The outage is the real Akamai 503 page saved while NHTSA
// Recalls was down.
public class NhtsaOutageTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;
    private readonly HttpClient _client;

    public NhtsaOutageTests(ApiFactory api)
    {
        _api = api;
        _api.Vpic.Responder = _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.Fixture("vpic-decode-clean.json"));
        _api.Recalls.Responder = _ => StubHttpMessageHandler.NoRecallsReply();
        _client = api.CreateClient();
    }

    [Fact]
    public async Task Intake_when_vpic_is_down_returns_503_and_stores_nothing()
    {
        _api.Vpic.Responder = _ => StubHttpMessageHandler.AkamaiOutage();

        var response = await _client.PostAsJsonAsync("/api/units", new { vin = "1FDXE4FS6KDC00201" });

        await AssertServiceUnavailable(response, "NHTSA vPIC is unavailable");

        // Nothing was stored: once vPIC is back, the same VIN is taken in (201, not 409).
        _api.Vpic.Responder = _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.Fixture("vpic-decode-clean.json"));
        var retry = await _client.PostAsJsonAsync("/api/units", new { vin = "1FDXE4FS6KDC00201" });
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
    }

    // For now a Recalls outage also fails intake, with the same clear 503. The next step
    // takes the unit in anyway and holds it for recall review.
    [Fact]
    public async Task Intake_when_recalls_is_down_returns_503_and_stores_nothing()
    {
        _api.Recalls.Responder = _ => StubHttpMessageHandler.AkamaiOutage();

        var response = await _client.PostAsJsonAsync("/api/units", new { vin = "1FDXE4FS6KDC00202" });

        await AssertServiceUnavailable(response, "NHTSA Recalls is unavailable");
    }

    [Fact]
    public async Task Vin_lookup_when_vpic_is_unreachable_returns_503()
    {
        _api.Vpic.Responder = _ => throw new HttpRequestException("No such host is known.");

        var response = await _client.GetAsync("/api/vins/1FDXE4FS6KDC00002");

        await AssertServiceUnavailable(response, "NHTSA vPIC is unavailable");
    }

    private static async Task AssertServiceUnavailable(HttpResponseMessage response, string expectedTitle)
    {
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(30), response.Headers.RetryAfter?.Delta);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(503, problem!.Status);
        Assert.Equal(expectedTitle, problem.Title);
    }
}
