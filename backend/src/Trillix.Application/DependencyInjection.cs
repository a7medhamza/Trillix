using Microsoft.Extensions.DependencyInjection;
using Trillix.Application.Catalog;
using Trillix.Application.Identity;

namespace Trillix.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IAdminAuthService, AdminAuthService>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        return services;
    }
}
