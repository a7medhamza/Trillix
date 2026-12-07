namespace Trillix.Application.Tenancy;

public sealed record TenantCommand(string? Name, string? Slug, bool IsActive);

public sealed record TenantItem(Guid Id, string Name, string Slug, bool IsActive, DateTime CreatedAt, DateTime? UpdatedAt);
