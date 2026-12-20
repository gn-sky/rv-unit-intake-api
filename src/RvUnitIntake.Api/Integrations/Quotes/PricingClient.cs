namespace RvUnitIntake.Api.Integrations.Quotes;

/// <summary>What the gateway needs from the Pricing service's answer.</summary>
public sealed record UnitPrice(decimal Price, decimal Fees);

/// <summary>
/// Typed HttpClient for the Pricing service, set up in Program.cs like the NHTSA clients:
/// base URL from config, plus the standard resilience handler.
/// </summary>
public sealed class PricingClient(HttpClient http)
{
    /// <exception cref="DependencyUnavailableException">Pricing failed or gave no usable answer.</exception>
    public Task<UnitPrice> GetPriceAsync(string vin, CancellationToken cancellationToken) =>
        DependencyUnavailableException.GuardAsync(DependencyUnavailableException.Pricing, async () =>
            await http.GetFromJsonAsync<UnitPrice>($"prices/{Uri.EscapeDataString(vin)}", cancellationToken)
                ?? throw new DependencyUnavailableException(DependencyUnavailableException.Pricing, null, null),
            cancellationToken);
}
