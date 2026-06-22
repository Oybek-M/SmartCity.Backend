using Microsoft.AspNetCore.Mvc;

namespace SmartCity.Api.Features.Import;

public static class ImportEndpoints
{
    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/import");

        group.MapGet("/modules", (ImportModuleRegistry registry) =>
            Results.Ok(registry.Keys))
            .RequireAuthorization("AdminUp");

        group.MapPost("/{module}/preview", async (
            string module,
            IFormFile file,
            ImportService svc,
            CancellationToken ct) =>
        {
            if (file.Length == 0)
                return Results.BadRequest("Fayl bo'sh");

            await using var stream = file.OpenReadStream();
            try
            {
                var result = await svc.PreviewAsync(module, stream, file.FileName, ct);
                return Results.Ok(result);
            }
            catch (KeyNotFoundException ex) { return Results.NotFound(ex.Message); }
            catch (NotSupportedException ex) { return Results.BadRequest(ex.Message); }
        })
        .DisableAntiforgery()
        .RequireAuthorization("AdminUp");

        group.MapPost("/{module}/commit", async (
            string module,
            IFormFile file,
            [FromForm] string mapping,
            [FromForm] string targetScript,
            [FromForm] bool skipErrors,
            ImportService svc,
            CancellationToken ct) =>
        {
            if (file.Length == 0)
                return Results.BadRequest("Fayl bo'sh");

            var mappingList = System.Text.Json.JsonSerializer
                .Deserialize<List<string?>>(mapping) ?? [];

            var options = new CommitOptions(mappingList, targetScript, skipErrors);

            await using var stream = file.OpenReadStream();
            try
            {
                var result = await svc.CommitAsync(module, stream, file.FileName, options, ct);
                return Results.Ok(result);
            }
            catch (KeyNotFoundException ex) { return Results.NotFound(ex.Message); }
            catch (NotSupportedException ex) { return Results.BadRequest(ex.Message); }
        })
        .DisableAntiforgery()
        .RequireAuthorization("AdminUp");

        group.MapGet("/{module}/template", (string module, ImportService svc) =>
        {
            try
            {
                var bytes = svc.GenerateTemplate(module);
                return Results.File(bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"{module}-template.xlsx");
            }
            catch (KeyNotFoundException ex) { return Results.NotFound(ex.Message); }
        })
        .RequireAuthorization("AdminUp");

        return app;
    }
}
