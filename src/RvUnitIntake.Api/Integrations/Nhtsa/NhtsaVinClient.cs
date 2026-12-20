using RvUnitIntake.Api.Domain;

namespace RvUnitIntake.Api.Integrations.Nhtsa;

/// <summary>
/// Typed HttpClient for the NHTSA vPIC API. The HttpClient is created and configured
/// by IHttpClientFactory (base address in Program.cs), which also manages connection reuse.
/// </summary>
public sealed class NhtsaVinClient(HttpClient http)
{
    /// <exception cref="DependencyUnavailableException">vPIC failed or gave no usable answer.</exception>
    public Task<VinDecodeResult> DecodeAsync(string vin, CancellationToken cancellationToken) =>
        DependencyUnavailableException.GuardAsync(DependencyUnavailableException.NhtsaVpic, async () =>
        {
            var response = await http.GetFromJsonAsync<VpicDecodeResponse>(
                $"vehicles/DecodeVinValues/{Uri.EscapeDataString(vin)}?format=json",
                cancellationToken);

            var decoded = response?.Results?.FirstOrDefault()
                ?? throw new DependencyUnavailableException(DependencyUnavailableException.NhtsaVpic, null, null);

            return VpicMapper.ToResult(decoded);
        }, cancellationToken);
}
