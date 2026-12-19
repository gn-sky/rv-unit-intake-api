namespace RvUnitIntake.Api.Domain;

/// <summary>A safety recall campaign that NHTSA lists for the unit's make, model and year.</summary>
public sealed record RecallCampaign(
    string CampaignNumber,
    string? Component,
    string? Summary,
    string? Consequence,
    string? Remedy,
    bool ParkIt,
    bool ParkOutside);

/// <summary>
/// Result of checking NHTSA for recalls when the unit was taken in.
/// </summary>
/// <remarks>
/// NHTSA's public Recalls API answers by make, model and year, not by VIN, so it lists every
/// recall that may apply to this unit. Whether the remedy was already done on this particular
/// unit is known only to the manufacturer, which is why a unit with recalls goes to review
/// instead of being rejected.
/// </remarks>
public sealed record RecallCheck(DateTimeOffset CheckedAt, IReadOnlyList<RecallCampaign> Campaigns)
{
    public bool HasRecalls => Campaigns.Count > 0;
}
