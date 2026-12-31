using System.Text.RegularExpressions;
using Trillix.Application.Catalog;
using Trillix.Application.Common;
using Trillix.Domain.Common;
using Trillix.Domain.Tenancy;

namespace Trillix.Application.Tenancy;

public partial class TenantService(ITenantRepository tenants, IImageStorage storage, IUnitOfWork unitOfWork) : ITenantService
{
    public const int MaxLogoMegabytes = 1;   // every page of the shop loads it

    // A DNS label: 1-63 chars, lowercase letters, digits and inner hyphens.
    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$")]
    private static partial Regex SlugPattern();

    // The admin app serves a tenant at /{slug}, so a slug may not take a path the app or the API already uses.
    private static readonly HashSet<string> ReservedSlugs = ["login", "tenants", "api", "media", "admin", "platform"];

    public async Task<List<TenantItem>> ListAsync(CancellationToken ct) =>
        (await tenants.ListAsync(ct)).Select(ToItem).ToList();

    public async Task<TenantItem?> GetAsync(Guid id, CancellationToken ct) =>
        await tenants.GetAsync(id, ct) is { } t ? ToItem(t) : null;

    public async Task<Result<TenantItem>> CreateAsync(TenantCommand command, Guid actorId, CancellationToken ct)
    {
        if (Validate(command, out var name, out var slug) is { } error)
            return Result<TenantItem>.Invalid(error);
        if (await tenants.SlugExistsAsync(slug, null, ct))
            return Result<TenantItem>.Conflict("Slug already exists.");

        var tenant = new Tenant { Name = name, Slug = slug, IsActive = command.IsActive, CreatedBy = actorId };
        tenants.Add(tenant);
        await unitOfWork.SaveChangesAsync(ct);
        return Result<TenantItem>.Ok(ToItem(tenant));
    }

    public async Task<Result> UpdateAsync(Guid id, TenantCommand command, Guid actorId, CancellationToken ct)
    {
        if (Validate(command, out var name, out var slug) is { } error)
            return Result.Invalid(error);

        var tenant = await tenants.GetAsync(id, ct);
        if (tenant is null) return Result.NotFound();
        if (await tenants.SlugExistsAsync(slug, id, ct))
            return Result.Conflict("Slug already exists.");

        tenant.Name = name;
        tenant.Slug = slug;
        tenant.IsActive = command.IsActive;
        tenant.UpdatedBy = actorId;
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> SetLogoAsync(Guid id, ImageUpload image, Guid actorId, CancellationToken ct)
    {
        if (await ImageRules.ErrorAsync(image, MaxLogoMegabytes, ct) is { } error) return Result.Invalid(error);
        if (await tenants.GetAsync(id, ct) is not { } tenant) return Result.NotFound();

        var fileName = await storage.SaveAsync(image.Content, ImageRules.Extension(image), ct);
        try
        {
            await ChangeLogoAsync(tenant, fileName, actorId, ct);
        }
        catch
        {
            await storage.DeleteAsync(fileName, CancellationToken.None);
            throw;
        }
        return Result.Ok();
    }

    public async Task<Result> RemoveLogoAsync(Guid id, Guid actorId, CancellationToken ct)
    {
        if (await tenants.GetAsync(id, ct) is not { } tenant) return Result.NotFound();
        await ChangeLogoAsync(tenant, null, actorId, ct);
        return Result.Ok();
    }

    /// <summary>The old file goes only once the change is saved.</summary>
    private async Task ChangeLogoAsync(Tenant tenant, string? fileName, Guid actorId, CancellationToken ct)
    {
        var old = tenant.Logo;
        tenant.Logo = fileName;
        tenant.UpdatedBy = actorId;
        await unitOfWork.SaveChangesAsync(ct);
        if (old is not null) await storage.DeleteAsync(old, CancellationToken.None);
    }

    public async Task<Result> DeleteAsync(Guid id, Guid actorId, CancellationToken ct)
    {
        var tenant = await tenants.GetAsync(id, ct);
        if (tenant is null) return Result.NotFound();

        tenant.IsActive = false;
        tenant.UpdatedBy = actorId;
        tenants.Remove(tenant);   // soft delete: the tenant's data and audit trail stay
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Ok();
    }

    private static string? Validate(TenantCommand command, out string name, out string slug)
    {
        name = command.Name?.Trim() ?? "";
        slug = command.Slug?.Trim().ToLowerInvariant() ?? "";
        if (name.Length is 0 or > 200) return "Name is required (max 200 characters).";
        if (!SlugPattern().IsMatch(slug))
            return "Slug must be 1-63 lowercase letters, digits or hyphens, and cannot start or end with a hyphen.";
        if (ReservedSlugs.Contains(slug)) return $"The slug \"{slug}\" is reserved.";
        return null;
    }

    private static TenantItem ToItem(Tenant t) => new(t.Id, t.Name, t.Slug, t.IsActive, t.Logo, t.CreatedAt, t.UpdatedAt);
}
