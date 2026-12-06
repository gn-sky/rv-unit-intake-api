using System.Text.Json;
using RvUnitIntake.Api.Integrations.Nhtsa;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

// The fixtures are real vPIC responses, saved from the live API.
public class VpicMapperTests
{
    private static VpicDecodedVin LoadFixture(string fileName) =>
        JsonSerializer.Deserialize<VpicDecodeResponse>(
            StubHttpMessageHandler.Fixture(fileName), JsonSerializerOptions.Web)!.Results[0];

    [Fact]
    public void Clean_decode_maps_vehicle_without_note()
    {
        var result = VpicMapper.ToResult(LoadFixture("vpic-decode-clean.json"));

        Assert.True(result.IsDecoded);
        Assert.Equal("FORD", result.Vehicle!.Make);
        Assert.Equal("E-450", result.Vehicle.Model);
        Assert.Equal(2019, result.Vehicle.ModelYear);
        Assert.Equal("Incomplete - Cutaway", result.Vehicle.BodyClass);
        Assert.Equal("INCOMPLETE VEHICLE", result.Vehicle.VehicleType);
        Assert.Null(result.Note);
    }

    [Fact]
    public void Unknown_vin_is_not_decoded_and_explains_why()
    {
        var result = VpicMapper.ToResult(LoadFixture("vpic-decode-unknown.json"));

        Assert.False(result.IsDecoded);
        Assert.Contains("Manufacturer is not registered", result.Note);
    }

    [Fact]
    public void Decode_with_warning_keeps_vehicle_and_passes_warning_on()
    {
        var decoded = new VpicDecodedVin(
            ErrorCode: "1",
            ErrorText: "1 - Check Digit (9th position) does not calculate properly",
            Make: "FORD", Model: "E-450", ModelYear: "2000",
            BodyClass: "Incomplete - Cutaway", VehicleType: "INCOMPLETE VEHICLE");

        var result = VpicMapper.ToResult(decoded);

        Assert.True(result.IsDecoded);
        Assert.Equal(2000, result.Vehicle!.ModelYear);
        Assert.Contains("Check Digit", result.Note);
    }

    [Fact]
    public void Empty_strings_become_nulls()
    {
        var decoded = new VpicDecodedVin("0", "0 - VIN decoded clean", "JAYCO", Model: "", "2021", BodyClass: " ", VehicleType: "");

        var vehicle = VpicMapper.ToResult(decoded).Vehicle!;

        Assert.Null(vehicle.Model);
        Assert.Null(vehicle.BodyClass);
        Assert.Null(vehicle.VehicleType);
    }
}
