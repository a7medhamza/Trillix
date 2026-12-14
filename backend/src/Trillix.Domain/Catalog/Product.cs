using Trillix.Domain.Common;

namespace Trillix.Domain.Catalog;

public class Product : AuditableEntity
{
    public Guid TenantId { get; set; }   // the store that sells it; SKU and slug are unique within it
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string? Description { get; set; }
    public string Sku { get; set; } = "";
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public bool IsActive { get; set; } = true;

    public byte[] RowVersion { get; set; } = [];   // optimistic concurrency
    public List<ProductImage> Images { get; set; } = new();
}
