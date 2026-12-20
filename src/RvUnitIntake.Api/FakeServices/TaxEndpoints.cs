namespace RvUnitIntake.Api.FakeServices;

public sealed record TaxRateResponse(string Zip, decimal Rate);

/// <summary>Fake Tax service: a made-up sales-tax rate for a ZIP code.</summary>
public static class TaxEndpoints
{
    // By the ZIP's first digit (roughly a region of the U.S.). Made up, but in a realistic range.
    private static readonly decimal[] RatesByRegion =
        [0.0625m, 0.0600m, 0.0700m, 0.0600m, 0.0650m, 0.0550m, 0.0725m, 0.0825m, 0.0560m, 0.0400m];

    public static void MapTax(this IEndpointRouteBuilder app) =>
        app.MapGet("/internal/tax/rates/{zip}",
                async (string zip, IConfiguration config, CancellationToken cancellationToken) =>
                {
                    if (!IsZip(zip))
                    {
                        return Results.BadRequest();
                    }

                    await FakeServiceEndpoints.SimulateLatencyAsync(config, cancellationToken);
                    return Results.Ok(new TaxRateResponse(zip, RatesByRegion[zip[0] - '0']));
                })
            .ExcludeFromDescription();

    /// <summary>A U.S. ZIP code: exactly 5 digits.</summary>
    public static bool IsZip(string? zip) => zip is { Length: 5 } && zip.All(char.IsAsciiDigit);
}
