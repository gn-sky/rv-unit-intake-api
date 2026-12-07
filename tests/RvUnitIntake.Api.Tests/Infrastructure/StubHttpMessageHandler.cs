using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace RvUnitIntake.Api.Tests.Infrastructure;

/// <summary>
/// Stands in for the network: answers HTTP requests with whatever the test sets up,
/// and records the requests so tests can check what was sent.
/// </summary>
public sealed class StubHttpMessageHandler : HttpMessageHandler
{
    public Func<HttpRequestMessage, HttpResponseMessage> Responder { get; set; } =
        _ => new HttpResponseMessage(HttpStatusCode.NotFound);

    public ConcurrentQueue<Uri> Requests { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request.RequestUri!);
        return Task.FromResult(Responder(request));
    }

    // IHttpClientFactory disposes handlers when it rotates them; this one is shared
    // by a whole test class, so it ignores that.
    protected override void Dispose(bool disposing) { }

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    /// <summary>
    /// NHTSA Recalls' answer when nothing is listed. Written from the documented response
    /// shape; the field names are covered by the real saved response with recalls.
    /// </summary>
    public const string NoRecallsJson = """{"Count":0,"Message":"Results returned successfully","results":[]}""";

    public static string Fixture(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));
}
