using System.Collections.Concurrent;
using RvUnitIntake.Api.Domain;

namespace RvUnitIntake.Api.Storage;

/// <summary>
/// Thread-safe in-memory store. Data is lost on restart; a database
/// (SQLite via EF Core) replaces this later behind the same interface.
/// </summary>
public sealed class InMemoryUnitRepository : IUnitRepository
{
    private readonly ConcurrentDictionary<Guid, RvUnit> _byId = new();
    private readonly ConcurrentDictionary<string, Guid> _idByVin = new();

    public bool TryAdd(RvUnit unit)
    {
        // Claiming the VIN first makes duplicate detection safe under concurrent requests.
        if (!_idByVin.TryAdd(unit.Vin, unit.Id))
        {
            return false;
        }

        _byId[unit.Id] = unit;
        return true;
    }

    public bool ContainsVin(string vin) => _idByVin.ContainsKey(vin);

    public RvUnit? GetById(Guid id) => _byId.GetValueOrDefault(id);
}
