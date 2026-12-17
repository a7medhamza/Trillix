namespace Trillix.Domain.Ordering;

// Stored as text. Allowed moves: New → Confirmed → Shipped → Delivered; New or Confirmed → Cancelled.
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
        OrderStatus.Shipped => [OrderStatus.Delivered],
        _ => []
    };
}
