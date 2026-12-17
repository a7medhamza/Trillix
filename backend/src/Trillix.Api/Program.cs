using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Trillix.Api.Auth;
using Trillix.Api.Endpoints;
using Trillix.Application;
using Trillix.Infrastructure;
using Trillix.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var imagesPath = Path.Combine(builder.Environment.ContentRootPath,
    builder.Configuration["Storage:ImagesPath"] ?? "uploads/products");

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration, imagesPath)
    .AddTrillixAuthentication(builder.Configuration);

builder.Services.AddProblemDetails();   // every error response uses the RFC 9457 ProblemDetails format
builder.Services.AddValidation();       // checks the DataAnnotations on request types before the endpoint runs
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // shortcut: keyed on the connection address; behind a proxy (Azure, nginx) add ForwardedHeaders first, or every shopper shares one limit.
    o.AddPolicy(StorefrontEndpoints.PlaceOrderPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimits:OrdersPerMinute", 10),
            Window = TimeSpan.FromMinutes(1)
        }));
});

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // A product changed by someone else between read and save is a conflict, not a server error;
    // a body that isn't valid JSON keeps the 400 ASP.NET gives it.
    StatusCodeSelector = ex => ex switch
    {
        DbUpdateConcurrencyException => StatusCodes.Status409Conflict,
        BadHttpRequestException bad => bad.StatusCode,
        _ => StatusCodes.Status500InternalServerError
    }
});
app.UseStatusCodePages();               // gives empty 401/403/404 responses a ProblemDetails body

Directory.CreateDirectory(imagesPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(imagesPath),
    RequestPath = "/media/products"
});

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapAdminAuthEndpoints();
app.MapProductEndpoints();
app.MapTenantEndpoints();
app.MapStorefrontEndpoints();
app.MapOrderEndpoints();
app.Run();
