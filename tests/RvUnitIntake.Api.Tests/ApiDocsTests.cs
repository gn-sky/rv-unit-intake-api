using System.Net;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

public class ApiDocsTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = api.CreateClient();

    [Fact]
    public async Task OpenApi_document_describes_units_endpoints_with_sample_vin()
    {
        var json = await _client.GetStringAsync(ApiDocs.DocumentUrl);

        Assert.Contains("/api/units", json);
        Assert.Contains(ApiDocs.SampleVin, json);
        // From the /// summary on UnitsController.Create, so the XML comments reach the document.
        Assert.Contains("Takes a unit into inventory by VIN", json);
    }

    [Fact]
    public async Task Swagger_page_is_served()
    {
        var response = await _client.GetAsync($"{ApiDocs.UiPath}/index.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Root_redirects_to_swagger_page()
    {
        var client = api.CreateClient(new() { AllowAutoRedirect = false });

        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(ApiDocs.UiPath, response.Headers.Location?.ToString());
    }
}
