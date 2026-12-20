using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using RvUnitIntake.Api.Controllers;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

// GET /api/quotes: the gateway calls Pricing and Tax and combines their answers. Both are
// stubbed; each stub's Delay decides which one answers first, so tests don't rely on luck.
public class QuotesEndpointTests : IClassFixture<ApiFactory>
{
    private const string Url = "/api/quotes?vin=1FDXE4FS6KDC00002&zip=85004";

    private readonly ApiFactory _api;
    private readonly HttpClient _client;

    public QuotesEndpointTests(ApiFactory api)
    {
        _api = api;
        _api.Pricing.Delay = TimeSpan.Zero;
        _api.Tax.Delay = TimeSpan.Zero;
        _api.Pricing.Responder = _ => StubHttpMessageHandler.Json("""{"vin":"1FDXE4FS6KDC00002","price":58900,"fees":499}""");
        _api.Tax.Responder = _ => StubHttpMessageHandler.Json("""{"zip":"85004","rate":0.056}""");
        _client = api.CreateClient();
    }

    [Fact]
    public async Task Quote_adds_price_fees_and_tax()
    {
        var quote = await GetQuoteAsync();

        Assert.Equal("1FDXE4FS6KDC00002", quote.Vin);
        Assert.Equal("85004", quote.Zip);
        Assert.Equal(58900m, quote.Price);
        Assert.Equal(499m, quote.Fees);
        Assert.Equal(0.056m, quote.TaxRate);
        Assert.Equal(3326.34m, quote.Tax);      // (58,900 + 499) × 5.6% = 3,326.344
        Assert.Equal(62725.34m, quote.Total);
    }

    [Fact]
    public async Task Tax_answers_first_when_pricing_is_slower()
    {
        _api.Pricing.Delay = TimeSpan.FromMilliseconds(300);

        var quote = await GetQuoteAsync();

        Assert.Equal("Tax", quote.Timings.FirstToAnswer);
        Assert.Equal(62725.34m, quote.Total);
    }

    [Fact]
    public async Task Pricing_answers_first_when_tax_is_slower()
    {
        _api.Tax.Delay = TimeSpan.FromMilliseconds(300);

        var quote = await GetQuoteAsync();

        Assert.Equal("Pricing", quote.Timings.FirstToAnswer);
        Assert.Equal(62725.34m, quote.Total);
    }

    [Fact]
    public async Task Both_services_are_called_at_the_same_time()
    {
        _api.Pricing.Delay = TimeSpan.FromSeconds(1);
        _api.Tax.Delay = TimeSpan.FromSeconds(1);
        var stopwatch = Stopwatch.StartNew();

        var quote = await GetQuoteAsync();

        // One after the other would take 2 s; at the same time, about 1 s. The margin is for CI.
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1.8),
            $"The quote took {stopwatch.Elapsed.TotalMilliseconds:F0} ms, so the calls weren't made in parallel.");
        Assert.InRange(quote.Timings.TotalMs, 0, 1800);
    }

    [Fact]
    public async Task When_tax_fails_the_pricing_call_is_cancelled_and_the_caller_gets_503()
    {
        _api.Tax.Responder = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        _api.Pricing.Delay = TimeSpan.FromSeconds(2);
        var cancellationsBefore = _api.Pricing.Cancellations;
        var stopwatch = Stopwatch.StartNew();

        var response = await _client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Tax is unavailable", problem!.Title);

        // No waiting for Pricing's answer, which would be thrown away anyway.
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1.5),
            $"The 503 took {stopwatch.Elapsed.TotalMilliseconds:F0} ms: the gateway waited for Pricing.");
        Assert.True(_api.Pricing.Cancellations > cancellationsBefore, "The Pricing call wasn't cancelled.");
    }

    [Fact]
    public async Task When_pricing_is_down_the_caller_gets_503()
    {
        _api.Pricing.Responder = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        var response = await _client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Pricing is unavailable", problem!.Title);
    }

    [Theory]
    [InlineData("NOT-A-VIN", "85004", "vin")]
    [InlineData("1FDXE4FS6KDC00002", "8500", "zip")]
    [InlineData("1FDXE4FS6KDC00002", "ABCDE", "zip")]
    [InlineData("1FDXE4FS6KDC00002", "", "zip")]
    public async Task Bad_input_is_rejected_before_either_service_is_called(string vin, string zip, string badField)
    {
        var pricingCallsBefore = _api.Pricing.Requests.Count;
        var taxCallsBefore = _api.Tax.Requests.Count;

        var response = await _client.GetAsync($"/api/quotes?vin={vin}&zip={zip}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Contains(badField, problem!.Errors.Keys);
        Assert.Equal(pricingCallsBefore, _api.Pricing.Requests.Count);
        Assert.Equal(taxCallsBefore, _api.Tax.Requests.Count);
    }

    [Theory]
    [InlineData(100, 0.10, 0.05, 5.01)]   // 5.005: halves round up, not to even (which gives 5.00)
    [InlineData(58900, 499, 0.056, 3326.34)]
    public void Tax_is_rounded_to_the_cent_with_halves_up(decimal price, decimal fees, decimal rate, decimal expected)
    {
        Assert.Equal(expected, QuoteResponse.TaxFor(price, fees, rate));
    }

    private async Task<QuoteResponse> GetQuoteAsync()
    {
        var response = await _client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<QuoteResponse>())!;
    }
}
