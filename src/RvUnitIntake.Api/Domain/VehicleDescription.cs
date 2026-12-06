namespace RvUnitIntake.Api.Domain;

/// <summary>What the VIN tells us about the vehicle, as decoded by NHTSA.</summary>
public sealed record VehicleDescription(
    string Make,
    string? Model,
    int ModelYear,
    string? BodyClass,
    string? VehicleType);

/// <summary>
/// Result of decoding a VIN. <see cref="Vehicle"/> is null when the VIN could not be decoded;
/// <see cref="Note"/> carries NHTSA's explanation (a failure reason, or a warning on success).
/// </summary>
public sealed record VinDecodeResult(VehicleDescription? Vehicle, string? Note)
{
    public bool IsDecoded => Vehicle is not null;
}
