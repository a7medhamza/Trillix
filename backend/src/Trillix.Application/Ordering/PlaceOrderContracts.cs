using Trillix.Domain.Catalog;
using Trillix.Application.Common;
using Trillix.Domain.Ordering;

namespace Trillix.Application.Ordering;

// UnitPrice is the price the shopper saw: if the store changed it since, the order is refused rather than charged differently.
public record PlaceOrderLine(Guid ProductId, int Quantity, decimal UnitPrice);

public record PlaceOrderCommand(
    string? CustomerName, string? CustomerEmail, string? CustomerPhone,
    string? ShippingAddress, string? Note, List<PlaceOrderLine>? Lines);

/// <param name="TrackingToken">The secret in the customer's link; given out here and in the email, stored only as a hash.</param>
/// <param name="EmailSent">False when the confirmation email failed: the order is placed all the same.</param>
public record PlacedOrder(int Number, decimal Total, string TrackingToken, bool EmailSent);

public sealed record ChangeAddressCommand(string? ShippingAddress);

/// <summary>What a tracking link shows. No name, address or phone number: links get forwarded.</summary>
public sealed record TrackedOrder(int Number, string Status, bool CanCancel, decimal Total, DateTime CreatedAt, List<TrackedLine> Lines);

public sealed record TrackedLine(string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);

public interface IOrderRepository
{
    Task<Guid?> GetActiveStoreIdAsync(string storeSlug, CancellationToken ct);

    /// <summary>
    /// Takes the store's order lock until the transaction ends: whatever moves its stock through orders
    /// (placing, cancelling) runs one at a time per store.
    /// </summary>
    Task LockStoreAsync(Guid tenantId, CancellationToken ct);

    /// <summary>The store's next order number. Call it holding the store lock.</summary>
    Task<int> NextNumberAsync(Guid tenantId, CancellationToken ct);

    /// <summary>The store's products among these ids (deleted ones left out), tracked so their stock can change.</summary>
    Task<List<Product>> GetProductsAsync(Guid tenantId, IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>One order of the store with its lines, tracked.</summary>
    Task<Order?> GetAsync(Guid tenantId, Guid id, CancellationToken ct);

    /// <summary>Reads nothing into memory, so it is safe before taking the store lock.</summary>
    Task<bool> TrackingHashExistsAsync(Guid tenantId, string hash, CancellationToken ct);

    /// <summary>The order this tracking link opens, with its lines, tracked.</summary>
    Task<Order?> GetByTrackingHashAsync(Guid tenantId, string hash, CancellationToken ct);

    void Add(Order order);
}

public interface IOrderService
{
    Task<Result<PlacedOrder>> PlaceAsync(string storeSlug, PlaceOrderCommand command, CancellationToken ct);

    /// <summary>The order behind a customer's tracking link.</summary>
    Task<Result<TrackedOrder>> TrackAsync(string storeSlug, string token, CancellationToken ct);

    /// <summary>The customer confirms a new order from their tracking link, as staff can.</summary>
    Task<Result> ConfirmByCustomerAsync(string storeSlug, string token, CancellationToken ct);

    /// <summary>The customer corrects the delivery address from their tracking link, while the order is new.</summary>
    Task<Result> ChangeAddressByCustomerAsync(string storeSlug, string token, ChangeAddressCommand command, CancellationToken ct);

    /// <summary>The customer cancels from their tracking link, until the order ships. Puts the stock back.</summary>
    Task<Result> CancelByCustomerAsync(string storeSlug, string token, CancellationToken ct);

    Task<List<OrderListItem>> ListAsync(Guid tenantId, CancellationToken ct);
    Task<OrderDetails?> GetAsync(Guid tenantId, Guid id, CancellationToken ct);

    /// <summary>Moves the order along its flow (see OrderStatusFlow). Cancelling puts the stock back.</summary>
    Task<Result> ChangeStatusAsync(Guid tenantId, Guid id, ChangeOrderStatusCommand command, Guid actorId, CancellationToken ct);
}
