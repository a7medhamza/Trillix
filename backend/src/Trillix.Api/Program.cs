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

var app = builder.Build();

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
await SuperAdminSeeder.SeedAsync(app.Services);
app.Run();
