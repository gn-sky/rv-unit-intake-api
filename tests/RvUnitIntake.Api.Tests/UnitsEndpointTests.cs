using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using RvUnitIntake.Api.Controllers;
using RvUnitIntake.Api.Domain;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

// The API (and its in-memory store) is shared by the tests in this class,
// so each test uses its own VIN. NHTSA is stubbed: by default vPIC answers every
// VIN with a real saved response for a 2019 Ford E-450 cutaway (a Class C RV chassis),
// and Recalls answers that nothing is listed.
public class UnitsEndpointTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _api;
    private readonly HttpClient _client;

    public UnitsEndpointTests(ApiFactory api)
    {
        _api = api;
        _api.Vpic.Responder = _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.Fixture("vpic-decode-clean.json"));
        _api.Recalls.Responder = _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.NoRecallsJson);
        _client = api.CreateClient();
    }

    [Fact]
    public async Task Post_valid_vin_returns_201_with_location_and_decoded_vehicle()
    {
        var response = await _client.PostAsJsonAsync("/api/units", new { vin = "1fdxe4fs6kdc00002" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var unit = await response.Content.ReadFromJsonAsync<UnitResponse>();
        Assert.NotNull(unit);
        Assert.Equal("1FDXE4FS6KDC00002", unit.Vin);
        Assert.Equal("FORD", unit.Make);
        Assert.Equal("E-450", unit.Model);
        Assert.Equal(2019, unit.ModelYear);
        Assert.Null(unit.DecodeNote);
        Assert.EndsWith($"/api/units/{unit.Id}", response.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Post_vin_without_recalls_is_ready_to_list()
    {
        var unit = await (await _client.PostAsJsonAsync("/api/units", new { vin = "1FDXE4FS6KDC00011" }))
            .Content.ReadFromJsonAsync<UnitResponse>();

        Assert.Equal(ListingStatus.ReadyToList, unit!.ListingStatus);
        Assert.NotNull(unit.RecallsCheckedAt);
        Assert.Empty(unit.Recalls);
    }

    [Fact]
    public async Task Post_vin_with_recalls_is_held_for_recall_review()
    {
        // Hand-made from NHTSA's docs until a real response can be saved (see RecallsMapperTests).
        _api.Recalls.Responder = _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.Fixture("recalls-sample-from-docs.json"));

        var response = await _client.PostAsJsonAsync("/api/units", new { vin = "1FDXE4FS6KDC00012" });

        // Still taken in (201): a recall may already be fixed on this unit, so a person decides.
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var unit = await response.Content.ReadFromJsonAsync<UnitResponse>();
        Assert.Equal(ListingStatus.RecallReview, unit!.ListingStatus);
        Assert.NotEmpty(unit.Recalls);
        Assert.Contains("make=FORD&model=E-450&modelYear=2019", _api.Recalls.Requests.Last().Query);
    }

    [Fact]
    public async Task Post_vin_nhtsa_decodes_without_model_skips_recall_check_and_holds_for_review()
    {
        _api.Vpic.Responder = _ => StubHttpMessageHandler.Json("""
            {"Count":1,"Results":[{"ErrorCode":"0","ErrorText":"0 - VIN decoded clean","Make":"JAYCO","Model":"","ModelYear":"2021","BodyClass":"Trailer","VehicleType":"TRAILER"}]}
            """);
        var recallCallsBefore = _api.Recalls.Requests.Count;

        var unit = await (await _client.PostAsJsonAsync("/api/units", new { vin = "1UJBJ0BN1M1000013" }))
            .Content.ReadFromJsonAsync<UnitResponse>();

        Assert.Equal(ListingStatus.RecallReview, unit!.ListingStatus);
        Assert.Null(unit.RecallsCheckedAt);
        Assert.Equal(recallCallsBefore, _api.Recalls.Requests.Count);
    }

    [Fact]
    public async Task Created_unit_can_be_read_back_by_id()
    {
        var created = await (await _client.PostAsJsonAsync("/api/units", new { vin = "4V4NC9EH5EN000002" }))
            .Content.ReadFromJsonAsync<UnitResponse>();

        var response = await _client.GetAsync($"/api/units/{created!.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Equivalent, not Equal: record equality compares the Recalls list by reference.
        Assert.Equivalent(created, await response.Content.ReadFromJsonAsync<UnitResponse>());
    }

    [Theory]
    [InlineData("TOO-SHORT")]
    [InlineData("1FDXE45S5YHB0000O")]
    [InlineData(null)]
    public async Task Post_malformed_vin_returns_400_without_calling_nhtsa(string? vin)
    {
        var callsBefore = _api.Vpic.Requests.Count;

        var response = await _client.PostAsJsonAsync("/api/units", new { vin });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.True(problem!.Errors.ContainsKey("vin"));
        Assert.Equal(callsBefore, _api.Vpic.Requests.Count);
    }

    [Fact]
    public async Task Post_vin_nhtsa_cannot_decode_returns_400_with_nhtsa_reason()
    {
        _api.Vpic.Responder = _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.Fixture("vpic-decode-unknown.json"));

        var response = await _client.PostAsJsonAsync("/api/units", new { vin = "ZZZZZZZZZZZZZZZZZ" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains("Manufacturer is not registered", Assert.Single(problem!.Errors["vin"]));
    }

    [Fact]
    public async Task Post_same_vin_twice_returns_409_without_calling_nhtsa_again()
    {
        await _client.PostAsJsonAsync("/api/units", new { vin = "1GBJG31U851000003" });
        var callsAfterFirst = _api.Vpic.Requests.Count;

        var response = await _client.PostAsJsonAsync("/api/units", new { vin = "1GBJG31U851000003" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(callsAfterFirst, _api.Vpic.Requests.Count);
    }

    [Fact]
    public async Task Get_unknown_id_returns_404()
    {
        var response = await _client.GetAsync($"/api/units/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
