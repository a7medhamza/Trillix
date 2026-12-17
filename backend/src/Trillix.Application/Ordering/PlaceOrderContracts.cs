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

    /// <summary>Takes the store's order lock until the transaction ends and returns its next order number.</summary>
    Task<int> LockNextNumberAsync(Guid tenantId, CancellationToken ct);

    /// <summary>The store's active products among these ids, tracked so their stock can be lowered.</summary>
    Task<List<Product>> GetActiveProductsAsync(Guid tenantId, IReadOnlyCollection<Guid> ids, CancellationToken ct);

    void Add(Order order);
}

public interface IOrderService
{
    Task<Result<PlacedOrder>> PlaceAsync(string storeSlug, PlaceOrderCommand command, CancellationToken ct);
}
