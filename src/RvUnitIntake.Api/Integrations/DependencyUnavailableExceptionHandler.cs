using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace RvUnitIntake.Api.Integrations;

/// <summary>
/// Turns an outage of a service we depend on, once it reaches the top of a request, into
/// 503 Service Unavailable with a ProblemDetails body and a Retry-After header, instead of a 500.
/// </summary>
public sealed class DependencyUnavailableExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<DependencyUnavailableExceptionHandler> logger) : IExceptionHandler
{
    public const int RetryAfterSeconds = 30;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DependencyUnavailableException outage)
        {
            return false; // anything else: the default handler answers 500 ProblemDetails
        }

        logger.LogWarning(exception, "{Dependency} unavailable (status {Status})", outage.Dependency, outage.StatusCode);

        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        httpContext.Response.Headers.RetryAfter = RetryAfterSeconds.ToString();

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = $"{outage.Dependency} is unavailable",
                Detail = $"{outage.Dependency} did not answer as expected. Try again in about {RetryAfterSeconds} seconds.",
            },
        });
    }
}
