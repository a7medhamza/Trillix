namespace Trillix.Domain.Ordering;

// Stored as text. Allowed moves: New → Confirmed → Shipped → Delivered; New, Confirmed or Shipped (a return) → Cancelled.
public enum OrderStatus
{
    New,
    Confirmed,
    Shipped,
    Delivered,
    Cancelled,
}

public static class OrderStatusFlow
{
    /// <summary>The statuses an order can move to from this one. Delivered and Cancelled are final.</summary>
    public static OrderStatus[] Next(this OrderStatus status) => status switch
    {
        OrderStatus.New => [OrderStatus.Confirmed, OrderStatus.Cancelled],
        OrderStatus.Confirmed => [OrderStatus.Shipped, OrderStatus.Cancelled],
        OrderStatus.Shipped => [OrderStatus.Delivered, OrderStatus.Cancelled],   // cancelling a shipped order = the customer sent it back
        _ => []
    };

    /// <summary>Customers can cancel by themselves until the order ships; after that it is a return, handled by the store.</summary>
    public static bool CustomerCanCancel(this OrderStatus status) => status is OrderStatus.New or OrderStatus.Confirmed;
}
