using RvUnitIntake.Api.Integrations.Nhtsa;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

public class NhtsaRecallsClientTests
{
    [Fact]
    public async Task Calls_recallsByVehicle_with_escaped_make_model_and_year()
    {
        var stub = new StubHttpMessageHandler
        {
            Responder = _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.NoRecallsJson),
        };
        var client = new NhtsaRecallsClient(new HttpClient(stub) { BaseAddress = new Uri("https://recalls.example/") });

        var campaigns = await client.GetRecallsAsync("WINNEBAGO", "MINNIE WINNIE", 2021, CancellationToken.None);

        Assert.Empty(campaigns);
        Assert.Equal(
            "https://recalls.example/recalls/recallsByVehicle?make=WINNEBAGO&model=MINNIE%20WINNIE&modelYear=2021",
            Assert.Single(stub.Requests).AbsoluteUri);
    }
}
