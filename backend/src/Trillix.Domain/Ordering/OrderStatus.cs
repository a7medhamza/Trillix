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
