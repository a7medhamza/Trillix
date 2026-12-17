using Trillix.Domain.Catalog;
using Trillix.Application.Common;
using Trillix.Domain.Ordering;

namespace Trillix.Application.Ordering;

// UnitPrice is the price the shopper saw: if the store changed it since, the order is refused rather than charged differently.
public record PlaceOrderLine(Guid ProductId, int Quantity, decimal UnitPrice);

public record PlaceOrderCommand(
    string? CustomerName, string? CustomerEmail, string? CustomerPhone,
    string? ShippingAddress, string? Note, List<PlaceOrderLine>? Lines);

public record PlacedOrder(int Number, decimal Total);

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

    void Add(Order order);
}

public interface IOrderService
{
    Task<Result<PlacedOrder>> PlaceAsync(string storeSlug, PlaceOrderCommand command, CancellationToken ct);

    Task<List<OrderListItem>> ListAsync(Guid tenantId, CancellationToken ct);
    Task<OrderDetails?> GetAsync(Guid tenantId, Guid id, CancellationToken ct);

    /// <summary>Moves the order along its flow (see OrderStatusFlow). Cancelling puts the stock back.</summary>
    Task<Result> ChangeStatusAsync(Guid tenantId, Guid id, ChangeOrderStatusCommand command, Guid actorId, CancellationToken ct);
}
