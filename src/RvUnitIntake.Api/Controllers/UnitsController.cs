using Microsoft.AspNetCore.Mvc;
using RvUnitIntake.Api.Domain;
using RvUnitIntake.Api.Storage;

namespace RvUnitIntake.Api.Controllers;

public sealed record CreateUnitRequest(string? Vin);

public sealed record UnitResponse(Guid Id, string Vin, DateTimeOffset ReceivedAt)
{
    public static UnitResponse From(RvUnit unit) => new(unit.Id, unit.Vin, unit.ReceivedAt);
}

[ApiController]
[Route("api/units")]
public sealed class UnitsController(IUnitRepository units, TimeProvider clock) : ControllerBase
{
    /// <summary>Takes a unit into inventory by VIN.</summary>
    [HttpPost]
    [ProducesResponseType<UnitResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public ActionResult<UnitResponse> Create(CreateUnitRequest request)
    {
        if (!Vin.TryNormalize(request.Vin, out var vin, out var error))
        {
            ModelState.AddModelError("vin", error!);
            return ValidationProblem(ModelState);
        }

        var unit = new RvUnit
        {
            Id = Guid.NewGuid(),
            Vin = vin,
            ReceivedAt = clock.GetUtcNow(),
        };

        if (!units.TryAdd(unit))
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Unit already exists",
                detail: $"A unit with VIN {vin} is already in inventory.");
        }

        return CreatedAtAction(nameof(GetById), new { id = unit.Id }, UnitResponse.From(unit));
    }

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
