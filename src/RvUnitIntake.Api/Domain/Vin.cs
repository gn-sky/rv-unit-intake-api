using System.Text.RegularExpressions;

namespace RvUnitIntake.Api.Domain;

/// <summary>
/// Vehicle Identification Number rules (North America, model year 1981+):
/// exactly 17 characters, digits and capital letters, never I, O or Q
/// (they're too easy to confuse with 1 and 0).
/// </summary>
public static partial class Vin
{
    public const int Length = 17;

    [GeneratedRegex("^[A-HJ-NPR-Z0-9]{17}$")]
    private static partial Regex ValidFormat();

    /// <summary>Trims and upper-cases the input, then checks the format.</summary>
    public static bool TryNormalize(string? input, out string vin, out string? error)
    {
        vin = (input ?? string.Empty).Trim().ToUpperInvariant();

        if (vin.Length == 0)
        {
            error = "VIN is required.";
            return false;
        }

        if (vin.Length != Length)
        {
            error = $"VIN must be exactly {Length} characters (got {vin.Length}).";
            return false;
        }

        if (!ValidFormat().IsMatch(vin))
        {
            error = "VIN may contain only digits and letters A-Z, excluding I, O and Q.";
            return false;
        }

        error = null;
        return true;
    }
}
