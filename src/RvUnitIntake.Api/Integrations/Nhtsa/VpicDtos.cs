namespace RvUnitIntake.Api.Integrations.Nhtsa;

// Shapes of the vPIC DecodeVinValues JSON response, kept to the fields we use.
// vPIC returns every value as a string, empty when unknown.
// See https://vpic.nhtsa.dot.gov/api/ (Decode VIN (flat format)).

public sealed record VpicDecodeResponse(int Count, List<VpicDecodedVin> Results);

public sealed record VpicDecodedVin(
    string? ErrorCode,
    string? ErrorText,
    string? Make,
    string? Model,
    string? ModelYear,
    string? BodyClass,
    string? VehicleType);
