using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using RvUnitIntake.Api.Controllers;

namespace RvUnitIntake.Api;

/// <summary>
/// OpenAPI document settings and the Swagger UI page that reads it. The document comes from
/// Microsoft.AspNetCore.OpenApi; Swashbuckle supplies only the interactive page.
/// </summary>
public static class ApiDocs
{
    public const string DocumentUrl = "/openapi/v1.json";
    public const string UiPath = "/swagger";

    /// <summary>A real VIN (2019 Ford E-450 cutaway, a Class C RV chassis), so "Try it out" works as is.</summary>
    public const string SampleVin = "1FDXE4FS6KDC00002";

    /// <summary>A 2021 Ford E-450, which NHTSA lists recalls for. vPIC decodes it with a "VIN corrected" note.</summary>
    public const string SampleVinWithRecalls = "1FDXE4FS2MDC00002";

    public static void Configure(OpenApiOptions options)
    {
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "RV Unit Intake API";
            document.Info.Description =
                "Decodes an RV's VIN with NHTSA vPIC, the first step of taking a trade-in into dealership inventory. " +
                $"The pre-filled VIN ({SampleVin}) is a 2019 Ford E-450, a common Class C motorhome chassis. " +
                "A malformed VIN is rejected with 400 before NHTSA is called; a VIN NHTSA can't decode " +
                "(try ZZZZZZZZZZZZZZZZZ) gets 400 with NHTSA's reason. " +
                "GET /api/quotes is a gateway call: it asks a Pricing service and a Tax service at the same time " +
                "and adds up an out-the-door price. Press Execute a few times and watch timings.firstToAnswer change. " +
                "Each caller is limited to 5 requests every 15 seconds (429 after that), and if a service we call is " +
                "down the answer is 503 with Retry-After, after retries.";
            return Task.CompletedTask;
        });

        options.AddSchemaTransformer((schema, context, _) =>
        {
            if (context.JsonTypeInfo.Type == typeof(CreateUnitRequest))
            {
                schema.Examples = [new JsonObject { ["vin"] = SampleVin }];
            }
            return Task.CompletedTask;
        });
    }

    public static void MapApiDocs(this WebApplication app)
    {
        // Served in every environment: once deployed, this page is how people try the API.
        app.MapOpenApi();
        app.UseSwaggerUI(ui =>
        {
            ui.SwaggerEndpoint(DocumentUrl, "RV Unit Intake API");
            ui.RoutePrefix = UiPath.TrimStart('/');
        });
        app.MapGet("/", () => Results.Redirect(UiPath)).ExcludeFromDescription();
    }
}
