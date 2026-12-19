using System.ComponentModel.DataAnnotations;

namespace RvUnitIntake.Api.Integrations.Nhtsa;

/// <summary>Settings for the NHTSA APIs, bound from the "Nhtsa" section of configuration.</summary>
public sealed class NhtsaOptions
{
    public const string SectionName = "Nhtsa";

    /// <summary>Base URL of the vPIC API, ending in a slash.</summary>
    [Required, Url]
    public string VpicBaseUrl { get; set; } = string.Empty;

    /// <summary>Base URL of the Recalls API (api.nhtsa.gov), ending in a slash.</summary>
    [Required, Url]
    public string RecallsBaseUrl { get; set; } = string.Empty;
}
