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
                "Takes a trade-in or used RV into dealership inventory by VIN: decodes it with NHTSA vPIC, " +
                "checks NHTSA Recalls, and holds units with possible recalls for review before listing. " +
                $"The pre-filled VIN ({SampleVin}, a 2019 Ford E-450) has no recalls and comes back ReadyToList; " +
                $"try {SampleVinWithRecalls} (a 2021 E-450) to see a unit held for RecallReview with its recalls. " +
                "Demo only: storage is in memory, so units are lost when the app restarts, " +
                "and each caller is limited to 5 API requests every 15 seconds.";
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
