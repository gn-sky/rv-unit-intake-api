using RvUnitIntake.Api.Domain;

namespace RvUnitIntake.Api.Integrations.Nhtsa;

/// <summary>Translates vPIC's all-strings response into our domain model.</summary>
public static class VpicMapper
{
    private const string CleanDecodeCode = "0";

    /// <remarks>
    /// The policy: a VIN is usable when NHTSA can identify at least the make and model year.
    /// Anything else NHTSA reports (for example a wrong check digit) is passed on as a note
    /// rather than rejected, because small RV and trailer manufacturers often decode
    /// with warnings.
    /// </remarks>
    public static VinDecodeResult ToResult(VpicDecodedVin decoded)
    {
        var make = Clean(decoded.Make);
        var hasYear = int.TryParse(decoded.ModelYear, out var modelYear);
        var errorText = Clean(decoded.ErrorText);

        if (make is null || !hasYear)
        {
            return new VinDecodeResult(null, errorText ?? "NHTSA could not identify the make and model year.");
        }

        var vehicle = new VehicleDescription(
            make,
            Clean(decoded.Model),
            modelYear,
            Clean(decoded.BodyClass),
            Clean(decoded.VehicleType));

        var note = Clean(decoded.ErrorCode) == CleanDecodeCode ? null : errorText;
        return new VinDecodeResult(vehicle, note);
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
