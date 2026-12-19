using System.Net;
using System.Text.Json;
using Polly;

namespace RvUnitIntake.Api.Integrations.Nhtsa;

/// <summary>
/// NHTSA did not answer as expected, even after retries: an error status, no answer in time,
/// a network failure, an open circuit breaker, or a reply we could not read. <see cref="NhtsaUnavailableExceptionHandler"/> turns it into
/// a 503 for the caller.
/// </summary>
public sealed class NhtsaUnavailableException(string api, HttpStatusCode? statusCode, Exception? inner)
    : Exception(
        $"NHTSA {api} is unavailable" + (statusCode is null ? "." : $" ({(int)statusCode} {statusCode})."),
        inner)
{
    public const string Vpic = "vPIC";
    public const string Recalls = "Recalls";

    /// <summary>Which NHTSA API failed: <see cref="Vpic"/> or <see cref="Recalls"/>.</summary>
    public string Api { get; } = api;

    /// <summary>NHTSA's HTTP status, when it answered at all.</summary>
    public HttpStatusCode? StatusCode { get; } = statusCode;

    /// <summary>
    /// Runs one NHTSA call and turns its transport failures into <see cref="NhtsaUnavailableException"/>,
    /// so the rest of the code deals with a single exception type.
    /// </summary>
    internal static async Task<T> GuardAsync<T>(string api, Func<Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            return await call();
        }
        catch (HttpRequestException ex)
        {
            throw new NhtsaUnavailableException(api, ex.StatusCode, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient's own timeout. A cancelled caller (cancellationToken) is not an outage,
            // so that cancellation passes through unchanged.
            throw new NhtsaUnavailableException(api, null, ex);
        }
        catch (JsonException ex)
        {
            throw new NhtsaUnavailableException(api, null, ex);
        }
        catch (ExecutionRejectedException ex)
        {
            // The resilience handler gave up without an HTTP answer: a timeout fired
            // (TimeoutRejectedException) or the circuit is open after recent failures
            // (BrokenCircuitException). Either way NHTSA is unavailable to us right now.
            throw new NhtsaUnavailableException(api, null, ex);
        }
    }
}
