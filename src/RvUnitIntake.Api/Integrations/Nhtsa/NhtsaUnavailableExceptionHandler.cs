using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace RvUnitIntake.Api.Integrations.Nhtsa;

/// <summary>
/// Turns an NHTSA outage that reached the top of a request into 503 Service Unavailable,
/// with a ProblemDetails body and a Retry-After header, instead of a 500.
/// </summary>
public sealed class NhtsaUnavailableExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<NhtsaUnavailableExceptionHandler> logger) : IExceptionHandler
{
    public const int RetryAfterSeconds = 30;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not NhtsaUnavailableException outage)
        {
            return false; // anything else: the default handler answers 500 ProblemDetails
        }

        logger.LogWarning(exception, "NHTSA {Api} unavailable (status {Status})", outage.Api, outage.StatusCode);

        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        httpContext.Response.Headers.RetryAfter = RetryAfterSeconds.ToString();

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = $"NHTSA {outage.Api} is unavailable",
                Detail = $"NHTSA {outage.Api} did not answer as expected. Try again in about {RetryAfterSeconds} seconds.",
            },
        });
    }
}
