namespace Wms.Api.Infrastructure;

internal static class ApiErrors
{
    public static Task WriteAsync(HttpContext context, int statusCode, string message)
    {
        context.Response.StatusCode = statusCode;
        context.Response.Headers.CacheControl = "no-store";
        return context.Response.WriteAsJsonAsync(new ErrorResponse(statusCode, message), context.RequestAborted);
    }
}

internal sealed record ErrorResponse(int StatusCode, string Message);
