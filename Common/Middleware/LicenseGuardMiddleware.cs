using Microsoft.Extensions.Options;
using SmartCity.Api.Features.License;

namespace SmartCity.Api.Common.Middleware;

public class LicenseGuardMiddleware(
    RequestDelegate next,
    LicenseState state,
    IOptions<LicenseConfig> cfg)
{
    private static readonly string[] ExemptPrefixes =
        ["/api/auth/login", "/api/auth/me", "/api/telegram/status", "/health", "/swagger"];

    public async Task InvokeAsync(HttpContext context)
    {
        var config = cfg.Value;
        if (!config.Enabled)
        {
            await next(context);
            return;
        }

        var path = context.Request.Path.Value ?? "";
        var exempt = ExemptPrefixes.Any(p =>
            path.StartsWith(p, StringComparison.OrdinalIgnoreCase));

        if (exempt)
        {
            await next(context);
            return;
        }

        var effective = state.GetEffectiveStatus(config.GraceHours);

        if (effective == LicenseStatus.Active || effective == LicenseStatus.Unknown)
        {
            await next(context);
            return;
        }

        var message = effective == LicenseStatus.Terminated
            ? "Xizmat doimiy to'xtatildi"
            : state.Message ?? "Xizmat vaqtincha to'xtatildi. Keyinroq urinib ko'ring.";

        context.Response.StatusCode  = 503;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error = message, status = 503 });
    }
}
