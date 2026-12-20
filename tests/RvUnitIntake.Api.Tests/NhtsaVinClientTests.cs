using System.Net;
using RvUnitIntake.Api.Integrations;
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

        var result = await ClientFor(stub).DecodeAsync("1FDXE4FS6KDC00002", CancellationToken.None);

        Assert.True(result.IsDecoded);
        Assert.Equal(
            "https://vpic.example/api/vehicles/DecodeVinValues/1FDXE4FS6KDC00002?format=json",
            Assert.Single(stub.Requests).ToString());
    }

    [Fact]
    public async Task Outage_page_becomes_DependencyUnavailableException()
    {
        var stub = new StubHttpMessageHandler { Responder = _ => StubHttpMessageHandler.AkamaiOutage() };

        var error = await Assert.ThrowsAsync<DependencyUnavailableException>(
            () => ClientFor(stub).DecodeAsync("1FDXE4FS6KDC00002", CancellationToken.None));

        Assert.Equal(DependencyUnavailableException.NhtsaVpic, error.Dependency);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
    }

    [Fact]
    public async Task Network_error_becomes_DependencyUnavailableException()
    {
        var stub = new StubHttpMessageHandler { Responder = _ => throw new HttpRequestException("No such host is known.") };

        var error = await Assert.ThrowsAsync<DependencyUnavailableException>(
            () => ClientFor(stub).DecodeAsync("1FDXE4FS6KDC00002", CancellationToken.None));

        Assert.Null(error.StatusCode);
    }

    [Fact]
    public async Task Timeout_becomes_DependencyUnavailableException()
    {
        var stub = new StubHttpMessageHandler { Responder = _ => throw new TaskCanceledException("timed out") };

        await Assert.ThrowsAsync<DependencyUnavailableException>(
            () => ClientFor(stub).DecodeAsync("1FDXE4FS6KDC00002", CancellationToken.None));
    }

    [Fact]
    public async Task Unreadable_reply_becomes_DependencyUnavailableException()
    {
        var stub = new StubHttpMessageHandler { Responder = _ => StubHttpMessageHandler.Json("<html>not json</html>") };

        await Assert.ThrowsAsync<DependencyUnavailableException>(
            () => ClientFor(stub).DecodeAsync("1FDXE4FS6KDC00002", CancellationToken.None));
    }

    // The caller giving up (browser closed, request aborted) is not an NHTSA outage.
    [Fact]
    public async Task Caller_cancellation_is_not_reported_as_an_outage()
    {
        var stub = new StubHttpMessageHandler { Responder = _ => throw new TaskCanceledException() };
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ClientFor(stub).DecodeAsync("1FDXE4FS6KDC00002", cancelled.Token));
        Assert.IsNotType<DependencyUnavailableException>(error);
    }

    private static NhtsaVinClient ClientFor(StubHttpMessageHandler stub) =>
        new(new HttpClient(stub) { BaseAddress = new Uri("https://vpic.example/api/") });
}
