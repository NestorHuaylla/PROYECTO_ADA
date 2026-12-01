using System.Net;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace SupermercadoSCM.Api.Middleware;

public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Excepción controlada en pipeline HTTP: {Message}", ex.Message);
            await WriteErrorResponseAsync(context, ex);
        }
    }

    private static Task WriteErrorResponseAsync(HttpContext context, Exception exception)
    {
        var statusCode = exception switch
        {
            KeyNotFoundException => HttpStatusCode.NotFound,
            InvalidOperationException => HttpStatusCode.BadRequest,
            SqlException sqlEx when sqlEx.Number is >= 50000 and <= 59999 => HttpStatusCode.Conflict,
            _ => HttpStatusCode.InternalServerError
        };

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)statusCode;

        var payload = JsonSerializer.Serialize(new
        {
            ok = false,
            message = exception.Message,
            code = exception is SqlException s ? s.Number : (int)statusCode
        });

        return context.Response.WriteAsync(payload);
    }
}
