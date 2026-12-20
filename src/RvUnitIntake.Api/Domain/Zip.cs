namespace RvUnitIntake.Api.Domain;

/// <summary>U.S. ZIP code rules.</summary>
public static class Zip
{
    /// <summary>A 5-digit ZIP code (ZIP+4 is not accepted).</summary>
    public static bool IsValid(string? zip) => zip is { Length: 5 } && zip.All(char.IsAsciiDigit);
}
