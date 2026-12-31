using System.Net.Mail;
using Microsoft.Extensions.Options;
using Trillix.Application.Common;
using Trillix.Application.Email;
using Trillix.Domain.Common;
using Trillix.Domain.Ordering;
using Trillix.Domain.Tenancy;

namespace Trillix.Application.Ordering;

/// <summary>Orders: guest checkout (paid on delivery), the customer following it, and the store staff working through them.</summary>
public class OrderService(
    IOrderRepository orders,
    IOrderQueries queries,
    ITenantRepository tenants,
    IUnitOfWork unitOfWork,
    IEmailSender emails,
    IOptions<EmailOptions> emailOptions) : IOrderService
{
    public const int MaxLines = 50;
    public const int MaxQuantity = 999;

    public Task<List<OrderListItem>> ListAsync(Guid tenantId, CancellationToken ct) => queries.ListAsync(tenantId, ct);

    public Task<OrderDetails?> GetAsync(Guid tenantId, Guid id, CancellationToken ct) => queries.GetAsync(tenantId, id, ct);

    public async Task<Result> ChangeStatusAsync(Guid tenantId, Guid id, ChangeOrderStatusCommand command, Guid actorId, CancellationToken ct)
    {
        // Exact names only: Enum.TryParse would also take "1" or "New,Confirmed".
        if (command.Status is null || !Enum.GetNames<OrderStatus>().Contains(command.Status))
            return Result.Invalid("Status must be one of: New, Confirmed, Shipped, Delivered, Cancelled.");
        var status = Enum.Parse<OrderStatus>(command.Status);

        // Under the store lock: putting stock back must not race a shopper buying the same product.
        return await unitOfWork.InTransactionAsync(async () =>
        {
            await orders.LockStoreAsync(tenantId, ct);
            var order = await orders.GetAsync(tenantId, id, ct);
            if (order is null) return Result.NotFound();
            if (order.Status == status) return Result.Ok();   // already there: a repeated click changes nothing
            if (!order.Status.Next().Contains(status))
                return Result.Conflict($"A {order.Status.ToString().ToLowerInvariant()} order can't be marked {status.ToString().ToLowerInvariant()}.");

            if (status == OrderStatus.Cancelled)
                await PutStockBackAsync(order, ct);

            order.Status = status;
            order.UpdatedBy = actorId;
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Ok();
        }, ct);
    }

    public async Task<Result<TrackedOrder>> TrackAsync(string storeSlug, string token, CancellationToken ct)
    {
        var storeId = await orders.GetActiveStoreIdAsync(storeSlug, ct);
        var order = storeId is { } id ? await orders.GetByTrackingHashAsync(id, SecretToken.Hash(token), ct) : null;
        if (order is null) return Result<TrackedOrder>.NotFound();

        return Result<TrackedOrder>.Ok(new TrackedOrder(
            order.Number, order.Status.ToString(), order.Status.CustomerCanCancel(), order.Total, order.CreatedAt,
            order.Lines.OrderBy(l => l.ProductName)
                .Select(l => new TrackedLine(l.ProductName, l.UnitPrice, l.Quantity, l.UnitPrice * l.Quantity))
                .ToList()));
    }

    public Task<Result> ConfirmByCustomerAsync(string storeSlug, string token, CancellationToken ct) =>
        ChangeByCustomerAsync(storeSlug, token, OrderStatus.Confirmed, order => Task.FromResult(
            order.Status == OrderStatus.New ? Result.Ok() : Result.Conflict("This order can no longer be confirmed.")), ct);

    public Task<Result> CancelByCustomerAsync(string storeSlug, string token, CancellationToken ct) =>
        ChangeByCustomerAsync(storeSlug, token, OrderStatus.Cancelled, async order =>
        {
            if (!order.Status.CustomerCanCancel())
                return Result.Conflict($"This order has already {(order.Status == OrderStatus.Delivered ? "been delivered" : "shipped")}. Contact the store to return it.");
            await PutStockBackAsync(order, ct);
            return Result.Ok();
        }, ct);

    public async Task<Result> ChangeAddressByCustomerAsync(string storeSlug, string token, ChangeAddressCommand command, CancellationToken ct)
    {
        if (AddressError(command.ShippingAddress) is { } error) return Result.Invalid(error);
        return await ChangeByCustomerAsync(storeSlug, token, null, order =>
        {
            if (order.Status != OrderStatus.New)
                return Task.FromResult(Result.Conflict("The address can only be changed while the order is new. Contact the store."));
            order.ShippingAddress = command.ShippingAddress!.Trim();
            return Task.FromResult(Result.Ok());
        }, ct);
    }

    /// <summary>Changes the order behind a tracking link, when change allows it, and moves it to moveTo unless that is null.</summary>
    private async Task<Result> ChangeByCustomerAsync(
        string storeSlug, string token, OrderStatus? moveTo, Func<Order, Task<Result>> change, CancellationToken ct)
    {
        if (await orders.GetActiveStoreIdAsync(storeSlug, ct) is not { } storeId) return Result.NotFound();
        var hash = SecretToken.Hash(token);
        // Anyone can call this: made-up links stop here, before the lock that checkout needs.
        if (!await orders.TrackingHashExistsAsync(storeId, hash, ct)) return Result.NotFound();

        // Under the store lock, like the staff's changes: the store may be moving the order at this moment.
        return await unitOfWork.InTransactionAsync(async () =>
        {
            await orders.LockStoreAsync(storeId, ct);
            var order = await orders.GetByTrackingHashAsync(storeId, hash, ct);
            if (order is null) return Result.NotFound();
            if (order.Status == moveTo) return Result.Ok();   // a repeated click changes nothing

            var allowed = await change(order);
            if (allowed.Status != ResultStatus.Ok) return allowed;

            order.Status = moveTo ?? order.Status;
            order.UpdatedBy = null;   // no staff member: how the admin tells that the customer did it
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Ok();
        }, ct);
    }

    /// <summary>Call it holding the store lock. Deleted products are left out: nothing is on sale to put the stock back into.</summary>
    private async Task PutStockBackAsync(Order order, CancellationToken ct)
    {
        var products = (await orders.GetProductsAsync(order.TenantId, order.Lines.Select(l => l.ProductId).ToList(), ct))
            .ToDictionary(p => p.Id);
        foreach (var line in order.Lines)
            if (products.TryGetValue(line.ProductId, out var product))
                product.StockQuantity += line.Quantity;
    }

    public async Task<Result<PlacedOrder>> PlaceAsync(string storeSlug, PlaceOrderCommand command, CancellationToken ct)
    {
        if (Validate(command) is { } error) return Result<PlacedOrder>.Invalid(error);

        var storeId = await orders.GetActiveStoreIdAsync(storeSlug, ct);
        if (storeId is null || await tenants.GetAsync(storeId.Value, ct) is not { } store) return Result<PlacedOrder>.NotFound();

        var token = SecretToken.Create();
        // One order at a time per store, from the number to the stock: no shared numbers, no overselling.
        var saved = await unitOfWork.InTransactionAsync(async () =>
        {
            await orders.LockStoreAsync(storeId.Value, ct);
            var number = await orders.NextNumberAsync(storeId.Value, ct);
            var lines = command.Lines!;
            var products = (await orders.GetProductsAsync(storeId.Value, lines.Select(l => l.ProductId).ToList(), ct))
                .Where(p => p.IsActive)
                .ToDictionary(p => p.Id);

            var order = new Order
            {
                TenantId = storeId.Value,
                Number = number,
                CustomerName = command.CustomerName!.Trim(),
                CustomerEmail = command.CustomerEmail!.Trim(),
                CustomerPhone = Clean(command.CustomerPhone),
                ShippingAddress = command.ShippingAddress!.Trim(),
                Note = Clean(command.Note),
                TrackingTokenHash = SecretToken.Hash(token)
            };

            foreach (var line in lines)
            {
                if (!products.TryGetValue(line.ProductId, out var product))
                    return Result<Order>.Conflict("A product in your basket is no longer sold. Remove it and try again.");
                if (product.Price != line.UnitPrice)
                    return Result<Order>.Conflict($"The price of “{product.Name}” is now {product.Price:0.00}.");
                if (product.StockQuantity < line.Quantity)
                    return Result<Order>.Conflict(product.StockQuantity == 0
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
            return Result<Order>.Ok(order);
        }, ct);
        if (saved.Value is not { } placed) return Result<PlacedOrder>.Fail(saved);

        // After the commit and outside the store lock: a slow mail server must not hold up other shoppers.
        var sent = await emails.SendAsync(EmailTemplates.OrderConfirmation(emailOptions.Value, store, placed, token));
        return Result<PlacedOrder>.Ok(new PlacedOrder(placed.Number, placed.Total, token, sent));
    }

    private static string? Validate(PlaceOrderCommand c)
    {
        if (string.IsNullOrWhiteSpace(c.CustomerName)) return "Your name is required.";
        if (c.CustomerName.Trim().Length > 200) return "Your name must be at most 200 characters.";
        if (string.IsNullOrWhiteSpace(c.CustomerEmail) || c.CustomerEmail.Trim().Length > 256
            || !MailAddress.TryCreate(c.CustomerEmail.Trim(), out var mail) || mail.Address != c.CustomerEmail.Trim())
            return "A valid email is required.";
        if (c.CustomerPhone?.Trim().Length > 30) return "The phone number must be at most 30 characters.";
        if (AddressError(c.ShippingAddress) is { } addressError) return addressError;
        if (c.Note?.Trim().Length > 1000) return "The note must be at most 1000 characters.";
        if (c.Lines is not { Count: > 0 }) return "Your basket is empty.";
        if (c.Lines.Count > MaxLines) return $"An order can have at most {MaxLines} products.";
        if (c.Lines.Select(l => l.ProductId).Distinct().Count() != c.Lines.Count) return "Each product can appear only once.";
        if (c.Lines.Any(l => l.Quantity is < 1 or > MaxQuantity)) return $"Quantities must be between 1 and {MaxQuantity}.";
        return null;
    }

    private static string? AddressError(string? address) =>
        string.IsNullOrWhiteSpace(address) ? "The delivery address is required."
        : address.Trim().Length > 500 ? "The delivery address must be at most 500 characters."
        : null;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
