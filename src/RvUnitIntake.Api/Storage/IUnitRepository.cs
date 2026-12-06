using RvUnitIntake.Api.Domain;

namespace RvUnitIntake.Api.Storage;

public interface IUnitRepository
{
    /// <summary>Adds the unit. Returns false if a unit with the same VIN already exists.</summary>
    bool TryAdd(RvUnit unit);

    RvUnit? GetById(Guid id);
}
