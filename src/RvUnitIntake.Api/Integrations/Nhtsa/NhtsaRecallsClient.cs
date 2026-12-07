using RvUnitIntake.Api.Domain;

namespace RvUnitIntake.Api.Integrations.Nhtsa;

/// <summary>
/// Typed HttpClient for the NHTSA Recalls API. Like <see cref="NhtsaVinClient"/>, it is
/// created by IHttpClientFactory with its base address set in Program.cs.
/// </summary>
public sealed class NhtsaRecallsClient(HttpClient http)
{
    public async Task<IReadOnlyList<RecallCampaign>> GetRecallsAsync(
        string make, string model, int modelYear, CancellationToken cancellationToken)
    {
        var response = await http.GetFromJsonAsync<NhtsaRecallsResponse>(
            $"recalls/recallsByVehicle?make={Uri.EscapeDataString(make)}" +
            $"&model={Uri.EscapeDataString(model)}&modelYear={modelYear}",
            cancellationToken)
            ?? throw new InvalidOperationException("NHTSA Recalls returned an empty response.");

        return RecallsMapper.ToCampaigns(response.Results);
    }
}
