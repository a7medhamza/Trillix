using System.ComponentModel.DataAnnotations;
using Trillix.Application.Identity;

namespace Trillix.Api.Endpoints;

public static class AdminAuthEndpoints
{
    public const string LoginPolicy = "login";

    public static void MapAdminAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/admin/auth");

        // Limited per address: stops password guessing, and each try costs a slow Argon2 hash.
        auth.MapPost("/login", async (LoginRequest body, IAdminAuthService authService, CancellationToken ct) =>
            await authService.LoginAsync(body.Email, body.Password, body.TenantSlug, ct) is { } tokens
                ? Results.Ok(tokens)
                : Results.Unauthorized())
            .RequireRateLimiting(LoginPolicy);

        // Invited staff choose their password with the token from their email. Limited like a login, for the same hash.
        auth.MapPost("/activate", async (ActivateRequest body, IStaffService staff, CancellationToken ct) =>
            (await staff.ActivateAsync(body.Token, body.Password, ct)).ToNoContent())
            .RequireRateLimiting(LoginPolicy);

        auth.MapPost("/refresh", async (RefreshRequest body, IAdminAuthService authService, CancellationToken ct) =>
            await authService.RefreshAsync(body.RefreshToken, ct) is { } tokens
                ? Results.Ok(tokens)
                : Results.Unauthorized());

        auth.MapPost("/logout", async (RefreshRequest body, IAdminAuthService authService, CancellationToken ct) =>
        {
            await authService.LogoutAsync(body.RefreshToken, ct);
            return Results.NoContent();
        });
    }
}

// Public and top-level: the .NET 10 validation generator skips internal and nested types.
/// <param name="TenantSlug">Set on a tenant's own login page; empty on the platform console.</param>
public sealed record LoginRequest([StringLength(256)] string? Email, [StringLength(256)] string? Password, [StringLength(63)] string? TenantSlug = null);
public sealed record ActivateRequest([StringLength(100)] string? Token, [StringLength(256)] string? Password);
public sealed record RefreshRequest([StringLength(256)] string? RefreshToken);
