namespace RvUnitIntake.Api.FakeServices;

/// <summary>
/// Two fake microservices, Pricing and Tax, hosted inside this app for now so the demo needs
/// no extra deployments. The gateway still calls them over HTTP, through typed clients whose
/// base URLs come from config ("QuoteServices"), so moving them into their own apps later is
/// a hosting and config change, not a code change in the gateway.
/// </summary>
public static class FakeServiceEndpoints
{
    public static void MapFakeServices(this IEndpointRouteBuilder app)
    {
        // Not part of the public API: left off the Swagger page, and mapped outside
        // MapControllers, so the rate limit doesn't apply to the gateway's own calls.
        app.MapPricing();
        app.MapTax();
    }

    /// <summary>
    /// Waits a random time, so the two services answer in a different order from one call to
    /// the next. Read from config on every call ("FakeServices:MinDelayMs"/"MaxDelayMs"), so
    /// tests can turn it off.
    /// </summary>
    internal static Task SimulateLatencyAsync(IConfiguration config, CancellationToken cancellationToken)
    {
        var min = config.GetValue("FakeServices:MinDelayMs", 100);
        var max = config.GetValue("FakeServices:MaxDelayMs", 1500);
        return max <= 0
            ? Task.CompletedTask
            : Task.Delay(Random.Shared.Next(min, max + 1), cancellationToken);
    }
}
