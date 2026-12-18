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
    DateTimeOffset ReceivedAt,
    ListingStatus ListingStatus,
    DateTimeOffset? RecallsCheckedAt,
    IReadOnlyList<RecallCampaign> Recalls)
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
        unit.ReceivedAt,
        unit.ListingStatus,
        unit.Recalls?.CheckedAt,
        unit.Recalls?.Campaigns ?? []);
}

// Left out of the OpenAPI document (and so the Swagger page), which shows only the VIN lookup
// for now. The endpoints still work; remove this attribute to list them again.
[ApiExplorerSettings(IgnoreApi = true)]
[ApiController]
[Route("api/units")]
public sealed class UnitsController(
    IUnitRepository units,
    NhtsaVinClient vinDecoder,
    NhtsaRecallsClient recallLookup,
    TimeProvider clock) : ControllerBase
{
    /// <summary>
    /// Takes a unit into inventory by VIN: decodes it with NHTSA vPIC, then checks NHTSA
    /// Recalls. A unit with possible recalls is still taken in, but held for recall review.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<UnitResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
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

        var vehicle = decoded.Vehicle!;

        // The Recalls API needs a model. Without one we skip the check, and the unit
        // goes to recall review rather than being marked ready to list.
        RecallCheck? recalls = null;
        if (vehicle.Model is not null)
        {
            var campaigns = await recallLookup.GetRecallsAsync(
                vehicle.Make, vehicle.Model, vehicle.ModelYear, cancellationToken);
            recalls = new RecallCheck(clock.GetUtcNow(), campaigns);
        }

        var unit = new RvUnit
        {
            Id = Guid.NewGuid(),
            Vin = vin,
            Vehicle = vehicle,
            DecodeNote = decoded.Note,
            ReceivedAt = clock.GetUtcNow(),
            Recalls = recalls,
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
