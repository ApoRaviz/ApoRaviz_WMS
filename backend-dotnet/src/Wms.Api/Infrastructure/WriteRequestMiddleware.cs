namespace Wms.Api.Infrastructure;

internal sealed class WriteRequestMiddleware(RequestDelegate next, IConfiguration configuration)
{
    private readonly string? _allowedOrigin = configuration["APP_ORIGIN"];

    public Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method))
            return next(context);

        var marker = request.Headers["X-WMS-Request"];
        if (marker.Count != 1 || marker[0] != "1")
            return ApiErrors.WriteAsync(context, StatusCodes.Status403Forbidden, "X-WMS-Request header required");

        var origin = request.Headers.Origin;
        if (origin.Count > 1 || (origin.Count == 1 && !string.IsNullOrEmpty(origin[0]) && origin[0] != _allowedOrigin))
            return ApiErrors.WriteAsync(context, StatusCodes.Status403Forbidden, "Origin not allowed");

        return next(context);
    }
}
