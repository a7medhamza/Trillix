using System.Threading.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Trillix.Api.Auth;
using Trillix.Api.Endpoints;
using Trillix.Application;
using Trillix.Infrastructure;
using Trillix.Infrastructure.Persistence;
using Trillix.Infrastructure.Persistence.Repositories;

var builder = WebApplication.CreateBuilder(args);

var imagesPath = Path.Combine(builder.Environment.ContentRootPath,
    builder.Configuration["Storage:ImagesPath"] ?? "uploads/products");

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration, imagesPath)
    .AddTrillixAuthentication(builder.Configuration);

// Every error response uses the RFC 9457 ProblemDetails format. Database clashes get a sentence the apps can show.
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = c => c.ProblemDetails.Detail ??= c.Exception switch
{
    DbUpdateConcurrencyException => "Someone else changed this at the same moment. Reload it and try again.",
    DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } } =>
        "Someone else saved the same thing at the same moment. Reload and try again.",
    SqlException { Number: OrderRepository.StoreLockTimeout } => "The store is busy right now. Please try again in a moment.",
    _ => null
});
builder.Services.AddValidation();       // checks the DataAnnotations on request types before the endpoint runs
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Keyed on the caller's address. Behind a proxy (Vercel, Azure, the storefront server) set
    // ASPNETCORE_FORWARDEDHEADERS_ENABLED=true so that address comes from X-Forwarded-For; otherwise everyone shares one limit.
    void PerAddress(string policy, string setting, int perMinute) =>
        o.AddPolicy(policy, http => RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Configuration.GetValue(setting, perMinute),
                Window = TimeSpan.FromMinutes(1)
            }));
    PerAddress(StorefrontEndpoints.PlaceOrderPolicy, "RateLimits:OrdersPerMinute", 10);
    PerAddress(AdminAuthEndpoints.LoginPolicy, "RateLimits:LoginsPerMinute", 10);   // each try costs ~19 MB of Argon2
});

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // A product changed by someone else between read and save is a conflict, not a server error;
    // a body that isn't valid JSON keeps the 400 ASP.NET gives it.
    StatusCodeSelector = ex => ex switch
    {
        DbUpdateConcurrencyException => StatusCodes.Status409Conflict,
        // Two saves of the same SKU, slug or email at once: the unique index stops the second one.
        DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } } => StatusCodes.Status409Conflict,
        // Waited too long for the per-store order lock: busy, not broken.
        SqlException { Number: OrderRepository.StoreLockTimeout } => StatusCodes.Status503ServiceUnavailable,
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
app.MapDashboardEndpoints();
app.Run();
