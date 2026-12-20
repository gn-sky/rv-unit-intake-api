namespace RvUnitIntake.Api.FakeServices;

public sealed record PriceResponse(string Vin, decimal Price, decimal Fees);

/// <summary>Fake Pricing service: a made-up list price for a unit, plus the dealer's fees.</summary>
public static class PricingEndpoints
{
    public const decimal DocumentationFee = 499m;

    public static void MapPricing(this IEndpointRouteBuilder app) =>
        app.MapGet("/internal/pricing/prices/{vin}",
                async (string vin, IConfiguration config, CancellationToken cancellationToken) =>
                {
                    await FakeServiceEndpoints.SimulateLatencyAsync(config, cancellationToken);
                    return new PriceResponse(vin, PriceFor(vin), DocumentationFee);
                })
            .ExcludeFromDescription();

    /// <summary>
    /// The same VIN always gets the same price: $50 for every point of the sum of its characters.
    /// A VIN's 17 characters add up to 816 ("000...0") to 1530 ("ZZZ...Z"),
    /// so prices run from $40,800 to $76,500.
    /// </summary>
    internal static decimal PriceFor(string vin)
    {
        // A char is a number ('A' is 65, '1' is 49), so add up the VIN's characters.
        var sum = vin.Trim().ToUpper().Sum(c => (int)c);

        return sum * 50m;
    }
}
