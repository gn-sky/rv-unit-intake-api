using RvUnitIntake.Api.Domain;

namespace RvUnitIntake.Api.Integrations.Nhtsa;

/// <summary>Translates NHTSA Recalls results into our domain model.</summary>
public static class RecallsMapper
{
    /// <remarks>
    /// An entry without a campaign number cannot be looked up or tracked, so it is dropped.
    /// Missing "park it" flags count as false: NHTSA sets them only on the urgent recalls.
    /// </remarks>
    public static IReadOnlyList<RecallCampaign> ToCampaigns(IEnumerable<NhtsaRecall>? results) =>
        (results ?? [])
            .Select(r => (Recall: r, Number: Clean(r.NHTSACampaignNumber)))
            .Where(x => x.Number is not null)
            .Select(x => new RecallCampaign(
                x.Number!,
                Clean(x.Recall.Component),
                Clean(x.Recall.Summary),
                Clean(x.Recall.Consequence),
                Clean(x.Recall.Remedy),
                x.Recall.ParkIt ?? false,
                x.Recall.ParkOutSide ?? false))
            .ToList();

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
