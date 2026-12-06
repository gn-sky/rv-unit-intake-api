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
}
