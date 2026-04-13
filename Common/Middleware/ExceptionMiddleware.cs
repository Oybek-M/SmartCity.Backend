using System.Net;
using System.Text.Json;

namespace SmartCity.Api.Common.Middleware;

public class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    private static readonly JsonSerializerOptions _jsonOpts =
        new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Kutilmagan xatolik: {Path}", context.Request.Path);
            await HandleExceptionAsync(context, ex);
        }
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (statusCode, message) = exception switch
        {
            ArgumentNullException      => (HttpStatusCode.BadRequest,           "Majburiy parametr yo'q"),
            ArgumentException          => (HttpStatusCode.BadRequest,           exception.Message),
            UnauthorizedAccessException=> (HttpStatusCode.Unauthorized,         "Ruxsat yo'q"),
            KeyNotFoundException       => (HttpStatusCode.NotFound,             "Ma'lumot topilmadi"),
            InvalidOperationException  => (HttpStatusCode.UnprocessableEntity,  exception.Message),
            _                          => (HttpStatusCode.InternalServerError,  "Server xatosi yuz berdi")
        };

        var response = new
        {
            error   = message,
            status  = (int)statusCode,
            path    = context.Request.Path.Value,
            timestamp = DateTime.UtcNow
        };

        context.Response.ContentType = "application/json";
        context.Response.StatusCode  = (int)statusCode;

        return context.Response.WriteAsync(
            JsonSerializer.Serialize(response, _jsonOpts));
    }
}
