using RvUnitIntake.Api.Integrations.Nhtsa;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

public class NhtsaVinClientTests
{
    [Fact]
    public async Task Calls_DecodeVinValues_with_vin_and_json_format()
    {
        var stub = new StubHttpMessageHandler
        {
            Responder = _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.Fixture("vpic-decode-clean.json")),
        };
        var client = new NhtsaVinClient(new HttpClient(stub) { BaseAddress = new Uri("https://vpic.example/api/") });

        var result = await client.DecodeAsync("1FDXE4FS6KDC00002", CancellationToken.None);

        Assert.True(result.IsDecoded);
        Assert.Equal(
            "https://vpic.example/api/vehicles/DecodeVinValues/1FDXE4FS6KDC00002?format=json",
            Assert.Single(stub.Requests).ToString());
    }
}
