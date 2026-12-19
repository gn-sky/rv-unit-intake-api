using System.Text.Json.Serialization;

namespace RvUnitIntake.Api.Domain;

/// <summary>Whether a unit can be listed for sale. Sent as text in JSON ("ReadyToList").</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ListingStatus>))]
public enum ListingStatus
{
    /// <summary>Checked with NHTSA and no recalls are listed.</summary>
    ReadyToList,

    /// <summary>Recalls may apply, or the check could not be done: a person must review first.</summary>
    RecallReview,
}
