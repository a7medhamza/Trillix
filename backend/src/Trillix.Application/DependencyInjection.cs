using Microsoft.Extensions.DependencyInjection;
using Trillix.Application.Catalog;
using Trillix.Application.Identity;
using Trillix.Application.Ordering;
using Trillix.Application.Storefront;
using Trillix.Application.Tenancy;

namespace Trillix.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IAdminAuthService, AdminAuthService>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        services.AddScoped<ITenantService, TenantService>();
        services.AddScoped<IStaffService, StaffService>();
        services.AddScoped<IStorefrontService, StorefrontService>();
        services.AddScoped<IOrderService, OrderService>();
        return services;
    }
}
