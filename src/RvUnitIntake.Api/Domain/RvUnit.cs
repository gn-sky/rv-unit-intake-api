namespace RvUnitIntake.Api.Domain;

/// <summary>An RV taken into dealership inventory (for example a trade-in).</summary>
public sealed class RvUnit
{
    public required Guid Id { get; init; }
    public required string Vin { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }
}
