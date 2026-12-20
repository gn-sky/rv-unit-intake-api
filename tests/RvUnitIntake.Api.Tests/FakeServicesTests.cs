using System.Net;
using System.Net.Http.Json;
using RvUnitIntake.Api.FakeServices;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

// The fake Pricing and Tax services themselves, called directly (ApiFactory turns their
// random delay off).
public class FakeServicesTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = api.CreateClient();

    [Fact]
    public async Task Pricing_gives_the_same_vin_the_same_price()
    {
        var first = await _client.GetFromJsonAsync<PriceResponse>("/internal/pricing/prices/1FDXE4FS6KDC00002");
        var second = await _client.GetFromJsonAsync<PriceResponse>("/internal/pricing/prices/1FDXE4FS6KDC00002");

        Assert.Equal(first!.Price, second!.Price);
        Assert.InRange(first.Price, 40_800m, 76_500m);
        Assert.Equal(PricingEndpoints.DocumentationFee, first.Fees);
    }

    [Fact]
    public async Task Tax_gives_a_rate_for_a_zip()
    {
        var rate = await _client.GetFromJsonAsync<TaxRateResponse>("/internal/tax/rates/85004");

        Assert.Equal("85004", rate!.Zip);
        Assert.InRange(rate.Rate, 0.04m, 0.0825m);
    }

    [Fact]
    public async Task Tax_rejects_a_bad_zip()
    {
        var response = await _client.GetAsync("/internal/tax/rates/8500X");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
