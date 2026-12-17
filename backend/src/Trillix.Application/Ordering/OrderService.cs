using System.Net.Mail;
using Trillix.Application.Common;
using Trillix.Domain.Common;
using Trillix.Domain.Ordering;

namespace Trillix.Application.Ordering;

/// <summary>Guest checkout: turns a shopper's basket into an order, paid on delivery.</summary>
public class OrderService(IOrderRepository orders, IUnitOfWork unitOfWork) : IOrderService
{
    public const int MaxLines = 50;
    public const int MaxQuantity = 999;

    public async Task<Result<PlacedOrder>> PlaceAsync(string storeSlug, PlaceOrderCommand command, CancellationToken ct)
    {
        if (Validate(command) is { } error) return Result<PlacedOrder>.Invalid(error);

        var storeId = await orders.GetActiveStoreIdAsync(storeSlug, ct);
        if (storeId is null) return Result<PlacedOrder>.NotFound();

        // One order at a time per store, from the number to the stock: no shared numbers, no overselling.
        return await unitOfWork.InTransactionAsync(async () =>
        {
            var number = await orders.LockNextNumberAsync(storeId.Value, ct);
            var lines = command.Lines!;
            var products = (await orders.GetActiveProductsAsync(storeId.Value, lines.Select(l => l.ProductId).ToList(), ct))
                .ToDictionary(p => p.Id);

            var order = new Order
            {
                TenantId = storeId.Value,
                Number = number,
                CustomerName = command.CustomerName!.Trim(),
                CustomerEmail = command.CustomerEmail!.Trim(),
                CustomerPhone = Clean(command.CustomerPhone),
                ShippingAddress = command.ShippingAddress!.Trim(),
                Note = Clean(command.Note)
            };

            foreach (var line in lines)
            {
                if (!products.TryGetValue(line.ProductId, out var product))
                    return Result<PlacedOrder>.Conflict("A product in your basket is no longer sold. Remove it and try again.");
                if (product.Price != line.UnitPrice)
                    return Result<PlacedOrder>.Conflict($"The price of “{product.Name}” is now {product.Price:0.00}.");
                if (product.StockQuantity < line.Quantity)
                    return Result<PlacedOrder>.Conflict(product.StockQuantity == 0
                        ? $"“{product.Name}” is out of stock."
                        : $"Only {product.StockQuantity} of “{product.Name}” left in stock.");

                product.StockQuantity -= line.Quantity;
                order.Lines.Add(new OrderLine
                {
                    OrderId = order.Id,
                    ProductId = product.Id,
                    ProductName = product.Name,
                    Sku = product.Sku,
                    UnitPrice = product.Price,
                    Quantity = line.Quantity
                });
            }

            order.Total = order.Lines.Sum(l => l.UnitPrice * l.Quantity);
            orders.Add(order);
            await unitOfWork.SaveChangesAsync(ct);
            return Result<PlacedOrder>.Ok(new PlacedOrder(order.Number, order.Total));
        }, ct);
    }

    private static string? Validate(PlaceOrderCommand c)
    {
        if (string.IsNullOrWhiteSpace(c.CustomerName)) return "Your name is required.";
        if (c.CustomerName.Trim().Length > 200) return "Your name must be at most 200 characters.";
        if (string.IsNullOrWhiteSpace(c.CustomerEmail) || c.CustomerEmail.Trim().Length > 256
            || !MailAddress.TryCreate(c.CustomerEmail.Trim(), out var mail) || mail.Address != c.CustomerEmail.Trim())
            return "A valid email is required.";
        if (c.CustomerPhone?.Trim().Length > 30) return "The phone number must be at most 30 characters.";
        if (string.IsNullOrWhiteSpace(c.ShippingAddress)) return "The delivery address is required.";
        if (c.ShippingAddress.Trim().Length > 500) return "The delivery address must be at most 500 characters.";
        if (c.Note?.Trim().Length > 1000) return "The note must be at most 1000 characters.";
        if (c.Lines is not { Count: > 0 }) return "Your basket is empty.";
        if (c.Lines.Count > MaxLines) return $"An order can have at most {MaxLines} products.";
        if (c.Lines.Select(l => l.ProductId).Distinct().Count() != c.Lines.Count) return "Each product can appear only once.";
        if (c.Lines.Any(l => l.Quantity is < 1 or > MaxQuantity)) return $"Quantities must be between 1 and {MaxQuantity}.";
        return null;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
