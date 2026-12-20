using System.ComponentModel.DataAnnotations;

namespace RvUnitIntake.Api.Integrations.Quotes;

/// <summary>
/// Where the Pricing and Tax services are, bound from the "QuoteServices" section of
/// configuration and validated at startup. Today both point at this app's own /internal
/// endpoints; pointing them at separate apps needs only a config change.
/// </summary>
public sealed class QuoteServicesOptions
{
    public const string SectionName = "QuoteServices";

    /// <summary>Base URL of the Pricing service, ending in a slash.</summary>
    [Required, Url]
    public string PricingBaseUrl { get; set; } = string.Empty;

    /// <summary>Base URL of the Tax service, ending in a slash.</summary>
    [Required, Url]
    public string TaxBaseUrl { get; set; } = string.Empty;
}
