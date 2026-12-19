using System.Net;
using RvUnitIntake.Api.Integrations;
using RvUnitIntake.Api.Integrations.Nhtsa;
using RvUnitIntake.Api.Tests.Infrastructure;

namespace RvUnitIntake.Api.Tests;

public class NhtsaRecallsClientTests
{
    private static NhtsaRecallsClient ClientFor(StubHttpMessageHandler stub) =>
        new(new HttpClient(stub) { BaseAddress = new Uri("https://recalls.example/") });

    [Fact]
    public async Task Calls_recallsByVehicle_with_escaped_make_model_and_year()
    {
        var stub = new StubHttpMessageHandler { Responder = _ => StubHttpMessageHandler.NoRecallsReply() };

        await ClientFor(stub).GetRecallsAsync("WINNEBAGO", "MINNIE WINNIE", 2021, CancellationToken.None);

        Assert.Equal(
            "https://recalls.example/recalls/recallsByVehicle?make=WINNEBAGO&model=MINNIE%20WINNIE&modelYear=2021",
            Assert.Single(stub.Requests).AbsoluteUri);
    }

    [Fact]
    public async Task Recalls_found_are_mapped()
    {
        var stub = new StubHttpMessageHandler
        {
            Responder = _ => StubHttpMessageHandler.Json(StubHttpMessageHandler.Fixture("recalls-e450-2021.json")),
        };

        var campaigns = await ClientFor(stub).GetRecallsAsync("FORD", "E-450", 2021, CancellationToken.None);

        Assert.Equal(6, campaigns.Count);
    }

    // Regression test: NHTSA answers "no recalls" with 400 and a success body.
    // Treating that 400 as an error turned every recall-free unit into a 500.
    [Fact]
    public async Task No_results_400_means_no_recalls()
    {
        var stub = new StubHttpMessageHandler { Responder = _ => StubHttpMessageHandler.NoRecallsReply() };

        var campaigns = await ClientFor(stub).GetRecallsAsync("FORD", "E-450", 2019, CancellationToken.None);

        Assert.Empty(campaigns);
    }

    [Fact]
    public async Task Other_400_is_still_an_error()
    {
        var stub = new StubHttpMessageHandler
        {
            Responder = _ => new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("<html>Bad Request</html>"),
            },
        };

        var error = await Assert.ThrowsAsync<DependencyUnavailableException>(
            () => ClientFor(stub).GetRecallsAsync("FORD", "E-450", 2019, CancellationToken.None));
        Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
        Assert.Equal(DependencyUnavailableException.NhtsaRecalls, error.Dependency);
    }

    [Fact]
    public async Task Server_error_is_still_an_error()
    {
        var stub = new StubHttpMessageHandler
        {
            Responder = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
        };

        var error = await Assert.ThrowsAsync<DependencyUnavailableException>(
            () => ClientFor(stub).GetRecallsAsync("FORD", "E-450", 2019, CancellationToken.None));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
    }
}
