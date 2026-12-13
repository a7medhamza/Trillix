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

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // A product changed by someone else between read and save is a conflict, not a server error.
    StatusCodeSelector = ex => ex is DbUpdateConcurrencyException ? StatusCodes.Status409Conflict : StatusCodes.Status500InternalServerError
});
app.UseStatusCodePages();               // gives empty 401/403/404 responses a ProblemDetails body

Directory.CreateDirectory(imagesPath);
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(imagesPath),
    RequestPath = "/media/products"
});

app.UseAuthentication();
app.UseAuthorization();

app.MapAdminAuthEndpoints();
app.MapProductEndpoints();
app.MapTenantEndpoints();
app.Run();
