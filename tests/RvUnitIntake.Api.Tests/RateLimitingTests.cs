using System.Net;
using Microsoft.AspNetCore.Hosting;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

public class RateLimitingTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private const int Limit = 3;

    // Its own copy of the API with a low limit, so other tests' requests don't count.
    private HttpClient CreateClientWithLowLimit() =>
        api.WithWebHostBuilder(b => b.UseSetting("RateLimiting:PermitsPerMinute", Limit.ToString()))
            .CreateClient(new() { AllowAutoRedirect = false });

    [Fact]
    public async Task Api_answers_429_once_the_per_minute_limit_is_used_up()
    {
        var client = CreateClientWithLowLimit();

        // GET of an unknown unit: limited like any API call, but needs no NHTSA stub.
        for (var i = 0; i < Limit; i++)
        {
            var allowed = await client.GetAsync($"/api/units/{Guid.NewGuid()}");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        var rejected = await client.GetAsync($"/api/units/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
    }

    [Fact]
    public async Task Health_and_api_docs_are_not_limited()
    {
        var client = CreateClientWithLowLimit();

        for (var i = 0; i < Limit + 2; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(ApiDocs.DocumentUrl)).StatusCode);
        }
    }

    // On Azure every request reaches the app from Azure's proxy, with the caller's IP in
    // X-Forwarded-For. The limit must follow that IP, or all callers would share one limit.
    [Fact]
    public async Task Limit_is_per_caller_ip_from_x_forwarded_for()
    {
        var client = CreateClientWithLowLimit();

        for (var i = 0; i < Limit; i++)
        {
            await SendAs(client, "203.0.113.10");
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await SendAs(client, "203.0.113.10")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAs(client, "203.0.113.20")).StatusCode);
    }

    private static Task<HttpResponseMessage> SendAs(HttpClient client, string callerIp)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/units/{Guid.NewGuid()}");
        request.Headers.Add("X-Forwarded-For", callerIp);
        return client.SendAsync(request);
    }
}
