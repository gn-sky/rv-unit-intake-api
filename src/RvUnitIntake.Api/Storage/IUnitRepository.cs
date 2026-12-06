using RvUnitIntake.Api.Domain;

namespace RvUnitIntake.Api.Storage;

public interface IUnitRepository
{
    /// <summary>Adds the unit. Returns false if a unit with the same VIN already exists.</summary>
    bool TryAdd(RvUnit unit);

    /// <summary>
    /// Whether a unit with this VIN exists. A cheap pre-check only: <see cref="TryAdd"/>
    /// stays the authoritative check, because two requests can both pass this one.
    /// </summary>
    bool ContainsVin(string vin);

    RvUnit? GetById(Guid id);
}
