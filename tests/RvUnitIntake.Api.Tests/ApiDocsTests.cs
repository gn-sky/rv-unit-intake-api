using System.Net;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

public class ApiDocsTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = api.CreateClient();

    [Fact]
    public async Task OpenApi_document_lists_the_vin_lookup_and_quote_with_sample_vin()
    {
        var json = await _client.GetStringAsync(ApiDocs.DocumentUrl);

        Assert.Contains("/api/vins/{vin}", json);
        Assert.Contains("/api/quotes", json);
        Assert.DoesNotContain("/api/units", json);
        Assert.DoesNotContain("/internal/", json);
        Assert.Contains(ApiDocs.SampleVin, json);
        // From the /// summary on VinsController.Decode, so the XML comments reach the document.
        Assert.Contains("Decodes a VIN with NHTSA vPIC", json);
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
