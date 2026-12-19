namespace RvUnitIntake.Api.Integrations.Nhtsa;

// Shapes of the NHTSA Recalls "recallsByVehicle" JSON response, kept to the fields we use.
// Property casing in the JSON is mixed ("Count", "results", "parkIt"); System.Text.Json's
// web defaults match names case-insensitively, so plain C# names work.
// See https://www.nhtsa.gov/nhtsa-datasets-and-apis (Recalls).

public sealed record NhtsaRecallsResponse(int Count, string? Message, List<NhtsaRecall>? Results);

public sealed record NhtsaRecall(
    string? NHTSACampaignNumber,
    string? Component,
    string? Summary,
    string? Consequence,
    string? Remedy,
    bool? ParkIt,
    bool? ParkOutSide);
