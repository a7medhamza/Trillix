using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Trillix.Application.Identity;
using Trillix.Domain.Common;
using Trillix.Domain.Identity;

namespace Trillix.Infrastructure.Persistence;

public static class AdminSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var admins = scope.ServiceProvider.GetRequiredService<IAdminRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordService>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();

        if (await admins.AnyAsync(CancellationToken.None)) return;

        var email = config["SeedAdmin:Email"];
        var password = config["SeedAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || password.Length < 12)
        {
            logger.LogWarning("No admin exists and SeedAdmin settings are missing or too weak (min 12 chars). Skipping seed.");
            return;
        }

        admins.Add(new Admin
        {
            Email = email.Trim().ToLowerInvariant(),
            FullName = config["SeedAdmin:FullName"] ?? "Administrator",
            PasswordHash = hasher.Hash(password)
        });
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation("Initial admin {Email} created.", email);
    }
}
