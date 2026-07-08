using Microsoft.AspNetCore.Mvc;
using SmartCity.Api.Common.Extensions;
using System.Security.Claims;

namespace SmartCity.Api.Features.Import;

public static class ImportEndpoints
{
    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/import");

        group.MapGet("/modules", (ImportModuleRegistry registry) =>
            Results.Ok(registry.Keys))
            .RequireAuthorization("OrgManage");

        group.MapPost("/{module}/preview", async (
            string module,
            IFormFile file,
            [FromForm] int? orgId,
            ImportService svc,
            CancellationToken ct) =>
        {
            if (file.Length == 0)
                return Results.BadRequest("Fayl bo'sh");

            await using var stream = file.OpenReadStream();
            try
            {
                var result = await svc.PreviewAsync(module, stream, file.FileName, orgId, ct);
                return Results.Ok(result);
            }
            catch (KeyNotFoundException ex) { return Results.NotFound(ex.Message); }
            catch (NotSupportedException ex) { return Results.BadRequest(ex.Message); }
        })
        .DisableAntiforgery()
        .RequireAuthorization("OrgManage");

        group.MapPost("/{module}/commit", async (
            string module,
            IFormFile file,
            [FromForm] string mapping,
            [FromForm] string targetScript,
            [FromForm] bool skipErrors,
            [FromForm] int orgId,
            ImportService svc,
            ClaimsPrincipal user,
            CancellationToken ct) =>
        {
            if (file.Length == 0)
                return Results.BadRequest("Fayl bo'sh");

            if (!user.CanAccessOrg(orgId))
                return Results.Forbid();

            var mappingList = System.Text.Json.JsonSerializer
                .Deserialize<List<string?>>(mapping) ?? [];

            var options = new CommitOptions(mappingList, targetScript, skipErrors);

            await using var stream = file.OpenReadStream();
            try
            {
                var result = await svc.CommitAsync(module, stream, file.FileName, options, orgId, ct);
                return Results.Ok(result);
            }
            catch (KeyNotFoundException ex) { return Results.NotFound(ex.Message); }
            catch (NotSupportedException ex) { return Results.BadRequest(ex.Message); }
        })
        .DisableAntiforgery()
        .RequireAuthorization("OrgManage");

        group.MapGet("/{module}/template", async (string module, int? orgId, ImportService svc, CancellationToken ct) =>
        {
            try
            {
                var bytes = await svc.GenerateTemplateAsync(module, orgId, ct);
                return Results.File(bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"{module}-template.xlsx");
            }
            catch (KeyNotFoundException ex) { return Results.NotFound(ex.Message); }
        })
        .RequireAuthorization("OrgManage");

        return app;
    }
}
