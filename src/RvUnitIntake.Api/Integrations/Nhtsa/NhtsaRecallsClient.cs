using System.Net;
using System.Text.Json;
using RvUnitIntake.Api.Domain;

namespace RvUnitIntake.Api.Integrations.Nhtsa;

/// <summary>
/// Typed HttpClient for the NHTSA Recalls API. Like <see cref="NhtsaVinClient"/>, it is
/// created by IHttpClientFactory with its base address set in Program.cs.
/// </summary>
public sealed class NhtsaRecallsClient(HttpClient http)
{
    /// <exception cref="DependencyUnavailableException">The Recalls API failed or gave no usable answer.</exception>
    public Task<IReadOnlyList<RecallCampaign>> GetRecallsAsync(
        string make, string model, int modelYear, CancellationToken cancellationToken) =>
        DependencyUnavailableException.GuardAsync(
            DependencyUnavailableException.NhtsaRecalls,
            () => FetchAsync(make, model, modelYear, cancellationToken),
            cancellationToken);

    private async Task<IReadOnlyList<RecallCampaign>> FetchAsync(
        string make, string model, int modelYear, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(
            $"recalls/recallsByVehicle?make={Uri.EscapeDataString(make)}" +
            $"&model={Uri.EscapeDataString(model)}&modelYear={modelYear}",
            cancellationToken);

        // NHTSA quirk (seen live 2026-12-06, not in their docs): when no recalls match, the API
        // answers 400 Bad Request with a normal success body:
        //   {"Count":0,"Message":"Results returned successfully","results":[]}
        // With matches it answers 200. So a 400 carrying that body means "no recalls";
        // any other 400, and every other failure status, is still an error.
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            return await IsNoResultsReplyAsync(response, cancellationToken)
                ? []
                : throw new HttpRequestException(
                    "NHTSA Recalls rejected the request.", null, response.StatusCode);
        }

        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<NhtsaRecallsResponse>(cancellationToken)
            ?? throw new DependencyUnavailableException(DependencyUnavailableException.NhtsaRecalls, response.StatusCode, null);

        return RecallsMapper.ToCampaigns(body.Results);
    }

    private static async Task<bool> IsNoResultsReplyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<NhtsaRecallsResponse>(cancellationToken);
            return body is { Count: 0 };
        }
        catch (JsonException)
        {
            return false; // not JSON (an HTML error page, for example): a real error
        }
    }
}
