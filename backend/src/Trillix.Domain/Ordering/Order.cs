using Trillix.Domain.Common;

namespace Trillix.Domain.Ordering;

// A shopper's order in one store. Guest checkout: the customer is described here, not linked to an account.
// CreatedBy stays null (placed by a shopper); UpdatedBy is the staff member who last changed it.
public class Order : AuditableEntity
{
    public Guid TenantId { get; set; }
    public int Number { get; set; }                  // shown to the shopper ("order #1042"), unique within the store
    public OrderStatus Status { get; set; } = OrderStatus.New;

    public string CustomerName { get; set; } = "";
    public string CustomerEmail { get; set; } = "";
    public string? CustomerPhone { get; set; }
    public string ShippingAddress { get; set; } = "";
    public string? Note { get; set; }                // from the shopper, e.g. delivery instructions

    public decimal Total { get; set; }               // sum of the lines, fixed when the order is placed
    public byte[] RowVersion { get; set; } = [];     // two staff changing the status at once: the second gets a conflict

    public List<OrderLine> Lines { get; set; } = new();
}
