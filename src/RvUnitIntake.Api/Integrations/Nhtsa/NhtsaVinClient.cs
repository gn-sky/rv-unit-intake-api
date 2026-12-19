using RvUnitIntake.Api.Domain;

namespace RvUnitIntake.Api.Integrations.Nhtsa;

/// <summary>
/// Typed HttpClient for the NHTSA vPIC API. The HttpClient is created and configured
/// by IHttpClientFactory (base address in Program.cs), which also manages connection reuse.
/// </summary>
public sealed class NhtsaVinClient(HttpClient http)
{
    /// <exception cref="NhtsaUnavailableException">vPIC failed or gave no usable answer.</exception>
    public Task<VinDecodeResult> DecodeAsync(string vin, CancellationToken cancellationToken) =>
        NhtsaUnavailableException.GuardAsync(NhtsaUnavailableException.Vpic, async () =>
        {
            var response = await http.GetFromJsonAsync<VpicDecodeResponse>(
                $"vehicles/DecodeVinValues/{Uri.EscapeDataString(vin)}?format=json",
                cancellationToken);

            var decoded = response?.Results?.FirstOrDefault()
                ?? throw new NhtsaUnavailableException(NhtsaUnavailableException.Vpic, null, null);

            return VpicMapper.ToResult(decoded);
        }, cancellationToken);
}
