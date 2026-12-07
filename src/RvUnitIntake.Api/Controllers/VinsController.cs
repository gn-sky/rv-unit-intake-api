using Microsoft.AspNetCore.Mvc;
using RvUnitIntake.Api.Domain;
using RvUnitIntake.Api.Integrations.Nhtsa;

namespace RvUnitIntake.Api.Controllers;

public sealed record VinDecodeResponse(
    string Vin,
    string Make,
    string? Model,
    int ModelYear,
    string? BodyClass,
    string? VehicleType,
    string? DecodeNote);

[ApiController]
[Route("api/vins")]
public sealed class VinsController(NhtsaVinClient vinDecoder) : ControllerBase
{
    /// <summary>
    /// Decodes a VIN with NHTSA vPIC and returns what it says about the vehicle.
    /// Read-only lookup: nothing is stored and no recall check is made.
    /// </summary>
    /// <param name="vin" example="1FDXE4FS6KDC00002">The 17-character VIN.</param>
    /// <param name="cancellationToken">Cancelled when the caller disconnects.</param>
    [HttpGet("{vin}")]
    [ProducesResponseType<VinDecodeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<VinDecodeResponse>> Decode(string vin, CancellationToken cancellationToken)
    {
        // Same rules as intake: reject a malformed VIN locally, before calling NHTSA.
        if (!Vin.TryNormalize(vin, out var normalized, out var error))
        {
            ModelState.AddModelError("vin", error!);
            return ValidationProblem(ModelState);
        }

        var decoded = await vinDecoder.DecodeAsync(normalized, cancellationToken);
        if (!decoded.IsDecoded)
        {
            ModelState.AddModelError("vin", $"NHTSA could not decode this VIN: {decoded.Note}");
            return ValidationProblem(ModelState);
        }

        var vehicle = decoded.Vehicle!;
        return new VinDecodeResponse(
            normalized,
            vehicle.Make,
            vehicle.Model,
            vehicle.ModelYear,
            vehicle.BodyClass,
            vehicle.VehicleType,
            decoded.Note);
    }
}
