using System.Net.Http.Json;

namespace RvUnitIntake.Api.Integrations.Quotes;

/// <summary>What the gateway needs from the Tax service's answer.</summary>
public sealed record SalesTaxRate(decimal Rate);

/// <summary>
/// Typed HttpClient for the Tax service, set up in Program.cs like the NHTSA clients:
/// base URL from config, plus the standard resilience handler.
/// </summary>
public sealed class TaxClient(HttpClient http)
{
    /// <exception cref="DependencyUnavailableException">Tax failed or gave no usable answer.</exception>
    public Task<SalesTaxRate> GetRateAsync(string zip, CancellationToken cancellationToken) =>
        DependencyUnavailableException.GuardAsync(DependencyUnavailableException.Tax, async () =>
            await http.GetFromJsonAsync<SalesTaxRate>($"rates/{Uri.EscapeDataString(zip)}", cancellationToken)
                ?? throw new DependencyUnavailableException(DependencyUnavailableException.Tax, null, null),
            cancellationToken);
}
