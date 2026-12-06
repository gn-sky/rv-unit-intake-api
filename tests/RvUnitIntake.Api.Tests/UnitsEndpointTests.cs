using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using RvUnitIntake.Api.Controllers;

namespace RvUnitIntake.Api.Tests;

// The API (and its in-memory store) is shared by the tests in this class,
// so each test uses its own VIN.
public class UnitsEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Post_valid_vin_returns_201_with_location_and_unit()
    {
        var response = await _client.PostAsJsonAsync("/api/units", new { vin = "1fdxe45s5yhb00001" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var unit = await response.Content.ReadFromJsonAsync<UnitResponse>();
        Assert.NotNull(unit);
        Assert.Equal("1FDXE45S5YHB00001", unit.Vin);
        Assert.NotEqual(Guid.Empty, unit.Id);
        Assert.EndsWith($"/api/units/{unit.Id}", response.Headers.Location?.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Created_unit_can_be_read_back_by_id()
    {
        var created = await (await _client.PostAsJsonAsync("/api/units", new { vin = "4V4NC9EH5EN000002" }))
            .Content.ReadFromJsonAsync<UnitResponse>();

        var response = await _client.GetAsync($"/api/units/{created!.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(created, await response.Content.ReadFromJsonAsync<UnitResponse>());
    }

    [Theory]
    [InlineData("TOO-SHORT")]
    [InlineData("1FDXE45S5YHB0000O")]
    [InlineData(null)]
    public async Task Post_invalid_vin_returns_400_with_vin_error(string? vin)
    {
        var response = await _client.PostAsJsonAsync("/api/units", new { vin });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.True(problem!.Errors.ContainsKey("vin"));
    }

    [Fact]
    public async Task Post_same_vin_twice_returns_409()
    {
        await _client.PostAsJsonAsync("/api/units", new { vin = "1GBJG31U851000003" });

        var response = await _client.PostAsJsonAsync("/api/units", new { vin = "1GBJG31U851000003" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Get_unknown_id_returns_404()
    {
        var response = await _client.GetAsync($"/api/units/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
