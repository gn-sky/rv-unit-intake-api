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

    /// <summary>How long to wait before answering, to play a slow service. Zero by default.</summary>
    public TimeSpan Delay { get; set; } = TimeSpan.Zero;

    private int _cancellations;

    /// <summary>How many requests were cancelled while waiting out <see cref="Delay"/>.</summary>
    public int Cancellations => Volatile.Read(ref _cancellations);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request.RequestUri!);
        if (Delay > TimeSpan.Zero)
        {
            // Honors cancellation, like a real connection does when the caller gives up on it.
            try
            {
                await Task.Delay(Delay, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                Interlocked.Increment(ref _cancellations);
                throw;
            }
        }
        return Responder(request);
    }

    // IHttpClientFactory disposes handlers when it rotates them; this one is shared
    // by a whole test class, so it ignores that.
    protected override void Dispose(bool disposing) { }

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    /// <summary>
    /// NHTSA Recalls' real answer when nothing matches: status 400 with a success body,
    /// saved from the live API (2019 Ford E-450). See NhtsaRecallsClient for the quirk.
    /// </summary>
    public static HttpResponseMessage NoRecallsReply() =>
        Json(Fixture("recalls-e450-2019-none.json"), HttpStatusCode.BadRequest);

    /// <summary>
    /// A real outage reply, saved while NHTSA Recalls was down (2026-12-06): Akamai's HTML
    /// error page with status 503. Works for either NHTSA API, since both sit behind Akamai.
    /// </summary>
    public static HttpResponseMessage AkamaiOutage() =>
        new(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent(Fixture("nhtsa-503-akamai.html"), Encoding.UTF8, "text/html"),
        };

    public static string Fixture(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));
}
