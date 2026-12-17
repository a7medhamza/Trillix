namespace Trillix.Domain.Ordering;

// One product in an order, with a copy of what it was when sold: later price changes, renames or deletions of the
// product never change a past order. ProductId stays only as a link (best sellers, putting stock back on cancel).
// Lines are never edited or deleted on their own, so this is not a BaseEntity.
public class OrderLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public string Sku { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; private set; }   // computed by SQL Server: UnitPrice × Quantity
}
