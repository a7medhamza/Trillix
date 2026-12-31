namespace Trillix.Application.Ordering;

// What store staff see of their orders. Status is the enum's name: New, Confirmed, Shipped, Delivered, Cancelled.
public sealed record OrderListItem(
    Guid Id, int Number, string Status, string CustomerName, string CustomerEmail, int Items, decimal Total, DateTime CreatedAt);

public sealed record OrderLineItem(Guid ProductId, string ProductName, string Sku, decimal UnitPrice, int Quantity, decimal LineTotal);

/// <param name="NextStatuses">Where the order can move from here; empty once delivered or cancelled.</param>
/// <param name="LastChangedBy">Staff member who last changed the order, or "the customer" who did it from their tracking link; null while nobody has.</param>
public sealed record OrderDetails(
    Guid Id, int Number, string Status, string[] NextStatuses,
    string CustomerName, string CustomerEmail, string? CustomerPhone, string ShippingAddress, string? Note,
    decimal Total, DateTime CreatedAt, List<OrderLineItem> Lines, DateTime LastChangedAt, string? LastChangedBy);

public sealed record ChangeOrderStatusCommand(string? Status);

/// <summary>Read-side port for the admin: projections straight from storage.</summary>
public interface IOrderQueries
{
    // shortcut: returns every order of the store, like the products list; add paging once stores reach thousands of orders.
    Task<List<OrderListItem>> ListAsync(Guid tenantId, CancellationToken ct);
    Task<OrderDetails?> GetAsync(Guid tenantId, Guid id, CancellationToken ct);
}
