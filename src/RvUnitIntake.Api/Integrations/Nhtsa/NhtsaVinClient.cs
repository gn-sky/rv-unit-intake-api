using RvUnitIntake.Api.Domain;

namespace RvUnitIntake.Api.Integrations.Nhtsa;

/// <summary>
/// Typed HttpClient for the NHTSA vPIC API. The HttpClient is created and configured
/// by IHttpClientFactory (base address in Program.cs), which also manages connection reuse.
/// </summary>
public sealed class NhtsaVinClient(HttpClient http)
{
    public async Task<VinDecodeResult> DecodeAsync(string vin, CancellationToken cancellationToken)
    {
        var response = await http.GetFromJsonAsync<VpicDecodeResponse>(
            $"vehicles/DecodeVinValues/{Uri.EscapeDataString(vin)}?format=json",
            cancellationToken);

        var decoded = response?.Results.FirstOrDefault()
            ?? throw new InvalidOperationException("NHTSA vPIC returned no results.");

        return VpicMapper.ToResult(decoded);
    }
}
