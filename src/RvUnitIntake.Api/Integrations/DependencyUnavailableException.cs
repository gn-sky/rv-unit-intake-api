using System.Net;
using System.Text.Json;
using Polly;

namespace RvUnitIntake.Api.Integrations;

/// <summary>
/// A service we depend on did not answer as expected, even after retries: an error status,
/// no answer in time, a network failure, an open circuit breaker, or a reply we could not
/// read. <see cref="DependencyUnavailableExceptionHandler"/> turns it into a 503 for the caller.
/// </summary>
public sealed class DependencyUnavailableException(string dependency, HttpStatusCode? statusCode, Exception? inner)
    : Exception(
        $"{dependency} is unavailable" + (statusCode is null ? "." : $" ({(int)statusCode} {statusCode})."),
        inner)
{
    public const string NhtsaVpic = "NHTSA vPIC";
    public const string NhtsaRecalls = "NHTSA Recalls";
    public const string Pricing = "Pricing";
    public const string Tax = "Tax";

    /// <summary>Which service failed, for example <see cref="NhtsaVpic"/>.</summary>
    public string Dependency { get; } = dependency;

    /// <summary>The service's HTTP status, when it answered at all.</summary>
    public HttpStatusCode? StatusCode { get; } = statusCode;

    /// <summary>
    /// Runs one call to a dependency and turns its transport failures into
    /// <see cref="DependencyUnavailableException"/>, so the rest of the code deals with a
    /// single exception type.
    /// </summary>
    internal static async Task<T> GuardAsync<T>(string dependency, Func<Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            return await call();
        }
        catch (HttpRequestException ex)
        {
            throw new DependencyUnavailableException(dependency, ex.StatusCode, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient's own timeout. A cancelled caller (cancellationToken) is not an outage,
            // so that cancellation passes through unchanged.
            throw new DependencyUnavailableException(dependency, null, ex);
        }
        catch (JsonException ex)
        {
            throw new DependencyUnavailableException(dependency, null, ex);
        }
        catch (ExecutionRejectedException ex)
        {
            // The resilience handler gave up without an HTTP answer: a timeout fired
            // (TimeoutRejectedException) or the circuit is open after recent failures
            // (BrokenCircuitException). Either way the service is unavailable to us right now.
            throw new DependencyUnavailableException(dependency, null, ex);
        }
    }
}
