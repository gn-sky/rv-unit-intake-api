using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using RvUnitIntake.Api;
using RvUnitIntake.Api.Integrations;
using RvUnitIntake.Api.Integrations.Nhtsa;
using RvUnitIntake.Api.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
// A lambda, not a method group: the OpenAPI source generator that adds the /// comments
// to the document only recognizes AddOpenApi calls written this way.
builder.Services.AddOpenApi(options => ApiDocs.Configure(options));
builder.Services.AddHealthChecks();

// Errors as ProblemDetails (RFC 9457). An NHTSA outage becomes 503 with Retry-After;
// anything else unhandled becomes a plain 500, without a stack trace outside Development.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DependencyUnavailableExceptionHandler>();

// The API is public and each intake calls NHTSA, so limit each caller (by IP): by default
// 5 requests per 15-second window. Both numbers come from config ("RateLimiting:PermitLimit",
// "RateLimiting:WindowSeconds"), so they can change on Azure without a redeploy, and in tests.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimits.PerClient, context =>
    {
        var config = context.RequestServices.GetRequiredService<IConfiguration>();
        return RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = config.GetValue("RateLimiting:PermitLimit", 5),
                Window = TimeSpan.FromSeconds(config.GetValue("RateLimiting:WindowSeconds", 15)),
                QueueLimit = 0,
            });
    });
});

// Azure App Service sits in front of the app: the caller's real IP and scheme arrive in
// X-Forwarded-For / X-Forwarded-Proto. Without this, every caller would share Azure's
// proxy IP (one rate limit for everyone) and HTTPS redirection could loop.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IUnitRepository, InMemoryUnitRepository>();

// External integration: NHTSA vPIC. Settings are validated at startup, so a bad
// URL in config fails fast instead of on the first request.
builder.Services.AddOptions<NhtsaOptions>()
    .BindConfiguration(NhtsaOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Resilience for every NHTSA call, from config ("Nhtsa:Resilience"): a total timeout, a few
// retries with backoff for transient failures (5xx, 408, 429, network errors, timeouts), a
// circuit breaker that stops calling NHTSA for a while during an outage, and a per-attempt
// timeout. What still fails reaches GuardAsync and becomes a 503 for the caller.
var resilience = builder.Configuration.GetSection("Nhtsa:Resilience");

builder.Services.AddHttpClient<NhtsaVinClient>((services, http) =>
{
    var options = services.GetRequiredService<IOptions<NhtsaOptions>>().Value;
    http.BaseAddress = new Uri(options.VpicBaseUrl);
})
.AddStandardResilienceHandler(resilience);

builder.Services.AddHttpClient<NhtsaRecallsClient>((services, http) =>
{
    var options = services.GetRequiredService<IOptions<NhtsaOptions>>().Value;
    http.BaseAddress = new Uri(options.RecallsBaseUrl);
})
.AddStandardResilienceHandler(resilience);

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();

app.MapApiDocs();

app.UseHttpsRedirection();

app.UseRateLimiter();
app.UseAuthorization();

// Only the API endpoints are limited; the Swagger page and /health are not.
app.MapControllers().RequireRateLimiting(RateLimits.PerClient);
app.MapHealthChecks("/health");

app.Run();
