using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Trillix.Application.Catalog;
using Trillix.Application.Dashboard;
using Trillix.Application.Email;
using Trillix.Application.Identity;
using Trillix.Application.Ordering;
using Trillix.Application.Storefront;
using Trillix.Domain.Catalog;
using Trillix.Domain.Common;
using Trillix.Domain.Identity;
using Trillix.Domain.Tenancy;
using Trillix.Infrastructure.Email;
using Trillix.Infrastructure.Identity;
using Trillix.Infrastructure.Persistence;
using Trillix.Infrastructure.Persistence.Repositories;
using Trillix.Infrastructure.Storage;

namespace Trillix.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration, string imagesPath)
    {
        services.AddDbContext<AppDbContext>(opt =>
            opt.UseSqlServer(configuration.GetConnectionString("Default")));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IProductQueries, ProductQueries>();
        services.AddScoped<IStorefrontQueries, StorefrontQueries>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrderQueries, OrderQueries>();
        services.AddScoped<IDashboardQueries, DashboardQueries>();
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<ITenantRepository, TenantRepository>();

        services.AddSingleton<IImageStorage>(new LocalImageStorage(imagesPath));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddSingleton<IPasswordService, Argon2PasswordService>();
        services.AddSingleton<IJwtAccessTokenService, JwtAccessTokenService>();
        return services;
    }
}
