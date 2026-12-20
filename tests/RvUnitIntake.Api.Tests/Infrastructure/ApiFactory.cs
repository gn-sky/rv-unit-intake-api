using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RvUnitIntake.Api.Integrations.Nhtsa;
using RvUnitIntake.Api.Integrations.Quotes;

namespace RvUnitIntake.Api.Tests.Infrastructure;

/// <summary>
/// Runs the real API in memory, with NHTSA, Pricing and Tax replaced by stubs, so tests never
/// touch the network.
/// Everything else (routing, validation, DI, the typed HttpClient and its configuration) is real.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public StubHttpMessageHandler Vpic { get; } = new();

    public StubHttpMessageHandler Recalls { get; } = new();

    public StubHttpMessageHandler Pricing { get; } = new();

    public StubHttpMessageHandler Tax { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // High enough that ordinary tests never hit it; RateLimitingTests lowers it.
        builder.UseSetting("RateLimiting:PermitLimit", "10000");

        // Added after appsettings.json, so these win over it. ResilienceTests overrides them
        // the same way.
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            // Retries still happen, but without the real backoff, so outage tests stay fast.
            ["Nhtsa:Resilience:Retry:Delay"] = "00:00:00.001",

            // The circuit breaker's state lives as long as the app, which a test class shares.
            // So it never opens here; ResilienceTests checks it on a fresh app per test.
            ["Nhtsa:Resilience:CircuitBreaker:MinimumThroughput"] = "100000",

            // The same for the quote's two services.
            ["QuoteServices:Resilience:Retry:Delay"] = "00:00:00.001",
            ["QuoteServices:Resilience:CircuitBreaker:MinimumThroughput"] = "100000",

            // The fake services answer at once when a test calls them directly.
            ["FakeServices:MaxDelayMs"] = "0",
        }));

        builder.ConfigureTestServices(services =>
        {
            services.AddHttpClient<NhtsaVinClient>()
                .ConfigurePrimaryHttpMessageHandler(() => Vpic);
            services.AddHttpClient<NhtsaRecallsClient>()
                .ConfigurePrimaryHttpMessageHandler(() => Recalls);
            services.AddHttpClient<PricingClient>()
                .ConfigurePrimaryHttpMessageHandler(() => Pricing);
            services.AddHttpClient<TaxClient>()
                .ConfigurePrimaryHttpMessageHandler(() => Tax);
        });
    }
}
