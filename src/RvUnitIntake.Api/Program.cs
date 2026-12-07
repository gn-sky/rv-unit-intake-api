using Microsoft.Extensions.Options;
using RvUnitIntake.Api.Integrations.Nhtsa;
using RvUnitIntake.Api.Storage;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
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

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
