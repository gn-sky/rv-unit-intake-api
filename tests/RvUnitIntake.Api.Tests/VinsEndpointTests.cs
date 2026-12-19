using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using RvUnitIntake.Api.Controllers;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

// GET /api/vins/{vin}: decode only. vPIC is stubbed with real saved responses;
// the Recalls stub is never set up, and the tests check it is never called.
public class VinsEndpointTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;
    private readonly HttpClient _client;

    public VinsEndpointTests(ApiFactory api)
    {
        _api = api;
        _api.Vpic.Responder = _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.Fixture("vpic-decode-clean.json"));
        _client = api.CreateClient();
    }

    [Fact]
    public async Task Get_valid_vin_returns_decoded_vehicle_without_checking_recalls()
    {
        var recallCallsBefore = _api.Recalls.Requests.Count;

        var response = await _client.GetAsync("/api/vins/1fdxe4fs6kdc00002");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var decoded = await response.Content.ReadFromJsonAsync<VinDecodeResponse>();
        Assert.Equal("1FDXE4FS6KDC00002", decoded!.Vin);
        Assert.Equal("FORD", decoded.Make);
        Assert.Equal("E-450", decoded.Model);
        Assert.Equal(2019, decoded.ModelYear);
        Assert.Equal("Incomplete - Cutaway", decoded.BodyClass);
        Assert.Null(decoded.DecodeNote);
        Assert.Equal(recallCallsBefore, _api.Recalls.Requests.Count);
    }

    [Fact]
    public async Task Get_does_not_store_a_unit()
    {
        await _client.GetAsync("/api/vins/1FDXE4FS6KDC00021");

        // The same VIN can still be taken in: the lookup did not claim it.
        _api.Recalls.Responder = _ => StubHttpMessageHandler.NoRecallsReply();
        var intake = await _client.PostAsJsonAsync("/api/units", new { vin = "1FDXE4FS6KDC00021" });
        Assert.Equal(HttpStatusCode.Created, intake.StatusCode);
    }

    [Fact]
    public async Task Get_malformed_vin_returns_400_without_calling_nhtsa()
    {
        var callsBefore = _api.Vpic.Requests.Count;

        var response = await _client.GetAsync("/api/vins/1FDXE45S5YHB0000O");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.True(problem!.Errors.ContainsKey("vin"));
        Assert.Equal(callsBefore, _api.Vpic.Requests.Count);
    }

    [Fact]
    public async Task Get_vin_nhtsa_cannot_decode_returns_400_with_nhtsa_reason()
    {
        _api.Vpic.Responder = _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.Fixture("vpic-decode-unknown.json"));

        var response = await _client.GetAsync("/api/vins/ZZZZZZZZZZZZZZZZZ");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("Manufacturer is not registered", Assert.Single(problem!.Errors["vin"]));
    }
}
