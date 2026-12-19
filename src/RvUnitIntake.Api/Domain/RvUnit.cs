namespace RvUnitIntake.Api.Domain;

/// <summary>An RV taken into dealership inventory (for example a trade-in).</summary>
public sealed class RvUnit
{
    public required Guid Id { get; init; }
    public required string Vin { get; init; }
    public required VehicleDescription Vehicle { get; init; }

    /// <summary>NHTSA's warning when the VIN decoded with issues; null on a clean decode.</summary>
    public string? DecodeNote { get; init; }

    public required DateTimeOffset ReceivedAt { get; init; }

    /// <summary>
    /// The recall check done at intake; null when it could not be done
    /// (NHTSA did not give a model, and the Recalls API needs one).
    /// </summary>
    public RecallCheck? Recalls { get; init; }

    /// <summary>A unit is ready to list only when it was checked and no recalls came back.</summary>
    public ListingStatus ListingStatus =>
        Recalls is { HasRecalls: false } ? ListingStatus.ReadyToList : ListingStatus.RecallReview;
}
