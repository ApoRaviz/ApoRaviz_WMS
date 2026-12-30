using Wms.Api.Auth;
using Wms.Api.Health;
using Wms.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders().AddJsonConsole();
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 100 * 1024; // Nest's default JSON body limit.
});
builder.Services.AddWmsTelemetry(builder.Configuration);
builder.Services.AddFoundationDatabase();
builder.Services.AddHealthModule(builder.Configuration);
builder.Services.AddAuthModule();

var app = builder.Build();
app.UseExceptionHandler(error => error.Run(context =>
    ApiErrors.WriteAsync(context, StatusCodes.Status500InternalServerError, "Internal server error")));
app.UseRouting();
app.UseMiddleware<WriteRequestMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthModule();
app.MapAuthModule();
app.Run();

public partial class Program;
