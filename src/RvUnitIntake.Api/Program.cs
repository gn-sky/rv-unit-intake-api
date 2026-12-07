using Microsoft.Extensions.Options;
using RvUnitIntake.Api;
using RvUnitIntake.Api.Integrations.Nhtsa;
using RvUnitIntake.Api.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
// A lambda, not a method group: the OpenAPI source generator that adds the /// comments
// to the document only recognizes AddOpenApi calls written this way.
builder.Services.AddOpenApi(options => ApiDocs.Configure(options));
builder.Services.AddHealthChecks();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IUnitRepository, InMemoryUnitRepository>();

// External integration: NHTSA vPIC. Settings are validated at startup, so a bad
// URL in config fails fast instead of on the first request.
builder.Services.AddOptions<NhtsaOptions>()
    .BindConfiguration(NhtsaOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddHttpClient<NhtsaVinClient>((services, http) =>
{
    var options = services.GetRequiredService<IOptions<NhtsaOptions>>().Value;
    http.BaseAddress = new Uri(options.VpicBaseUrl);
});

builder.Services.AddHttpClient<NhtsaRecallsClient>((services, http) =>
{
    var options = services.GetRequiredService<IOptions<NhtsaOptions>>().Value;
    http.BaseAddress = new Uri(options.RecallsBaseUrl);
});

var app = builder.Build();

app.MapApiDocs();

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
