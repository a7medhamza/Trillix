using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Trillix.Application.Identity;
using Trillix.Domain.Common;
using Trillix.Domain.Identity;

namespace Trillix.Infrastructure.Persistence;

/// <summary>Creates the first SuperAdmin from configuration (user secrets) when no staff exists yet.</summary>
public static class SuperAdminSeeder
{
    /// <returns>True when staff exists afterwards; false when it was skipped for missing settings.</returns>
    public static async Task<bool> SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var staff = scope.ServiceProvider.GetRequiredService<IStaffRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordService>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();

        if (await staff.AnyAsync(CancellationToken.None)) return true;

        var email = config["SeedSuperAdmin:Email"];
        var password = config["SeedSuperAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || password.Length < 12)
        {
            logger.LogWarning("No staff exists and SeedSuperAdmin settings are missing or too weak (min 12 chars). Skipping seed.");
            return false;
        }

        staff.Add(new Staff
        {
            Role = StaffRole.SuperAdmin,
            TenantId = null,
            Email = email.Trim().ToLowerInvariant(),
            FullName = config["SeedSuperAdmin:FullName"] ?? "Super Admin",
            PasswordHash = hasher.Hash(password),
            CreatedBy = null   // created by the system
        });
        await unitOfWork.SaveChangesAsync();
        logger.LogInformation("Initial SuperAdmin {Email} created.", email);
        return true;
    }
}
