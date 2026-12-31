using Trillix.Domain.Common;

namespace Trillix.Domain.Tenancy;

/// <summary>A merchant business: owns its staff, storefront, warehouse and dashboard.</summary>
public class Tenant : AuditableEntity
{
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";   // storefront subdomain, unique across the platform
    public bool IsActive { get; set; } = true;
    public string? Logo { get; set; }   // file name in the photo storage; null: the apps show the first letter of the name
}
