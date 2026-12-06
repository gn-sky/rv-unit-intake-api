using Microsoft.AspNetCore.Mvc;
using RvUnitIntake.Api.Domain;
using RvUnitIntake.Api.Integrations.Nhtsa;
using RvUnitIntake.Api.Storage;

namespace RvUnitIntake.Api.Controllers;

public sealed record CreateUnitRequest(string? Vin);

public sealed record UnitResponse(
    Guid Id,
    string Vin,
    string Make,
    string? Model,
    int ModelYear,
    string? BodyClass,
    string? VehicleType,
    string? DecodeNote,
    DateTimeOffset ReceivedAt)
{
    public static UnitResponse From(RvUnit unit) => new(
        unit.Id,
        unit.Vin,
        unit.Vehicle.Make,
        unit.Vehicle.Model,
        unit.Vehicle.ModelYear,
        unit.Vehicle.BodyClass,
        unit.Vehicle.VehicleType,
        unit.DecodeNote,
        unit.ReceivedAt);
}

[ApiController]
[Route("api/units")]
public sealed class UnitsController(
    IUnitRepository units,
    NhtsaVinClient vinDecoder,
    TimeProvider clock) : ControllerBase
{
    /// <summary>Takes a unit into inventory by VIN, decoding it with NHTSA vPIC.</summary>
    [HttpPost]
    [ProducesResponseType<UnitResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UnitResponse>> Create(CreateUnitRequest request, CancellationToken cancellationToken)
    {
        // Check the format locally first: no point calling NHTSA with a VIN we know is malformed.
        if (!Vin.TryNormalize(request.Vin, out var vin, out var error))
        {
            ModelState.AddModelError("vin", error!);
            return ValidationProblem(ModelState);
        }

        // Check for a duplicate before the outside call: cheaper, and a duplicate
        // still gets 409 when NHTSA is down.
        if (units.ContainsVin(vin))
        {
            return DuplicateVin(vin);
        }

        var decoded = await vinDecoder.DecodeAsync(vin, cancellationToken);
        if (!decoded.IsDecoded)
        {
            ModelState.AddModelError("vin", $"NHTSA could not decode this VIN: {decoded.Note}");
            return ValidationProblem(ModelState);
        }

        var unit = new RvUnit
        {
            Id = Guid.NewGuid(),
            Vin = vin,
            Vehicle = decoded.Vehicle!,
            DecodeNote = decoded.Note,
            ReceivedAt = clock.GetUtcNow(),
        };

        // Still needed: two concurrent requests for the same VIN can both pass ContainsVin.
        if (!units.TryAdd(unit))
        {
            return DuplicateVin(vin);
        }

        return CreatedAtAction(nameof(GetById), new { id = unit.Id }, UnitResponse.From(unit));
    }

    private ObjectResult DuplicateVin(string vin) => Problem(
        statusCode: StatusCodes.Status409Conflict,
        title: "Unit already exists",
        detail: $"A unit with VIN {vin} is already in inventory.");

    /// <summary>Gets a unit by its id.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<UnitResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<UnitResponse> GetById(Guid id)
    {
        var unit = units.GetById(id);
        return unit is null ? NotFound() : UnitResponse.From(unit);
    }
}
