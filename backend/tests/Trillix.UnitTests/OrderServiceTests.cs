using System.Globalization;
using Microsoft.Extensions.Options;
using Trillix.Application.Common;
using Trillix.Application.Email;
using Trillix.Application.Ordering;
using Trillix.Domain.Catalog;
using Trillix.Domain.Ordering;
using Trillix.Domain.Tenancy;

namespace Trillix.UnitTests;

public class OrderServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly Tenant _shop = new() { Name = "Shop", Slug = "shop" };
    private readonly Guid _store;
    private readonly FakeEmails _emails = new();
    private readonly Guid _staff = Guid.NewGuid();
    private readonly FakeOrders _orders = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly Product _lamp;
    private readonly OrderService _service;

    public OrderServiceTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;   // prices in messages: 20.50, not 20,50
        _store = _shop.Id;
        _lamp = new Product { TenantId = _store, Name = "Lamp", Sku = "L-1", Price = 20.50m, StockQuantity = 5 };
        _orders.StoreId = _store;
        _orders.Products.Add(_lamp);
        _service = new OrderService(_orders, null!, new FakeTenants { Items = { _shop } }, _unitOfWork, _emails,   // the read side is not used here
            Options.Create(new EmailOptions { AdminUrl = "https://admin.test", StorefrontUrl = "https://shop.test" }));
    }

    private PlaceOrderLine Lamps(int quantity, decimal price = 20.50m) => new(_lamp.Id, quantity, price);

    private static PlaceOrderCommand Command(params PlaceOrderLine[] lines) =>
        new("Dana", "dana@example.test", null, "12 Main St", null, [.. lines]);

    private Task<Result<PlacedOrder>> Place(PlaceOrderCommand command) => _service.PlaceAsync("shop", command, Ct);

    [Fact]
    public async Task Placing_takes_stock_and_totals_the_lines()
    {
        var result = await Place(Command(Lamps(2)));

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal((1, 41.00m), (result.Value!.Number, result.Value.Total));
        Assert.Equal(3, _lamp.StockQuantity);
        Assert.Equal(41.00m, Assert.Single(_orders.Orders).Total);
    }

    [Fact]
    public async Task The_line_keeps_a_copy_of_the_product()
    {
        await Place(Command(Lamps(1)));
        (_lamp.Name, _lamp.Sku, _lamp.Price) = ("Renamed", "NEW", 99m);

        var line = Assert.Single(_orders.Orders.Single().Lines);
        Assert.Equal(("Lamp", "L-1", 20.50m), (line.ProductName, line.Sku, line.UnitPrice));
    }

    [Theory]
    [InlineData(5, 1, 19.0, "The price of “Lamp” is now 20.50.")]
    [InlineData(5, 6, 20.5, "Only 5 of “Lamp” left in stock.")]
    [InlineData(0, 1, 20.5, "“Lamp” is out of stock.")]
    public async Task A_changed_price_or_too_little_stock_is_refused(int stock, int quantity, double price, string message)
    {
        _lamp.StockQuantity = stock;

        var result = await Place(Command(Lamps(quantity, (decimal)price)));

        Assert.Equal((ResultStatus.Conflict, message), (result.Status, result.Error));
        Assert.Equal(stock, _lamp.StockQuantity);
        Assert.Empty(_orders.Orders);
        Assert.Empty(_emails.Sent);
        Assert.Equal(0, _unitOfWork.Saves);   // nothing is saved when an order is refused
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task An_inactive_or_deleted_product_is_refused(bool active, bool deleted)
    {
        (_lamp.IsActive, _lamp.IsDeleted) = (active, deleted);

        Assert.Equal(ResultStatus.Conflict, (await Place(Command(Lamps(1)))).Status);
        Assert.Equal(0, _unitOfWork.Saves);
    }

    [Fact]
    public async Task An_unknown_store_is_not_found()
    {
        _orders.StoreId = null;
        Assert.Equal(ResultStatus.NotFound, (await Place(Command(Lamps(1)))).Status);
    }

    [Theory]
    [InlineData("empty basket")]
    [InlineData("51 lines")]
    [InlineData("same product twice")]
    [InlineData("quantity 0")]
    [InlineData("quantity 1000")]
    [InlineData("blank name")]
    [InlineData("bad email")]
    [InlineData("blank address")]
    public async Task Bad_input_is_refused(string problem)
    {
        var good = Command(Lamps(1));
        var command = problem switch
        {
            "empty basket" => good with { Lines = [] },
            "51 lines" => good with { Lines = [.. Enumerable.Range(0, 51).Select(_ => new PlaceOrderLine(Guid.NewGuid(), 1, 1m))] },
            "same product twice" => good with { Lines = [Lamps(1), Lamps(1)] },
            "quantity 0" => good with { Lines = [Lamps(0)] },
            "quantity 1000" => good with { Lines = [Lamps(1000)] },
            "blank name" => good with { CustomerName = " " },
            "bad email" => good with { CustomerEmail = "not-an-email" },
            "blank address" => good with { ShippingAddress = "" },
            _ => throw new ArgumentOutOfRangeException(nameof(problem))
        };

        Assert.Equal(ResultStatus.Invalid, (await Place(command)).Status);
        Assert.Equal(5, _lamp.StockQuantity);
    }

    /// <summary>An order for 2 lamps, already taken from stock, in this status.</summary>
    private async Task<Order> PlacedOrder(OrderStatus status)
    {
        await Place(Command(Lamps(2)));
        var order = _orders.Orders.Single();
        order.Status = status;
        return order;
    }

    private Task<Result> Change(Order order, string? status) =>
        _service.ChangeStatusAsync(_store, order.Id, new ChangeOrderStatusCommand(status), _staff, Ct);

    [Theory]
    [InlineData(OrderStatus.New)]
    [InlineData(OrderStatus.Confirmed)]
    [InlineData(OrderStatus.Shipped)]
    public async Task Cancelling_puts_the_stock_back(OrderStatus from)
    {
        var order = await PlacedOrder(from);

        Assert.Equal(ResultStatus.Ok, (await Change(order, "Cancelled")).Status);
        Assert.Equal((OrderStatus.Cancelled, _staff), (order.Status, order.UpdatedBy));
        Assert.Equal(5, _lamp.StockQuantity);
    }

    [Fact]
    public async Task Cancelling_twice_puts_it_back_once()
    {
        var order = await PlacedOrder(OrderStatus.New);
        await Change(order, "Cancelled");

        Assert.Equal(ResultStatus.Ok, (await Change(order, "Cancelled")).Status);
        Assert.Equal(5, _lamp.StockQuantity);
    }

    [Fact]
    public async Task Cancelling_skips_a_deleted_product()
    {
        var chair = new Product { TenantId = _store, Name = "Chair", Sku = "C-1", Price = 10m, StockQuantity = 4 };
        _orders.Products.Add(chair);
        await Place(Command(Lamps(2), new PlaceOrderLine(chair.Id, 1, 10m)));
        chair.IsDeleted = true;

        Assert.Equal(ResultStatus.Ok, (await Change(_orders.Orders.Single(), "Cancelled")).Status);
        Assert.Equal((5, 3), (_lamp.StockQuantity, chair.StockQuantity));
    }

    [Fact]
    public async Task A_move_that_is_not_allowed_is_refused()
    {
        var order = await PlacedOrder(OrderStatus.New);

        Assert.Equal(ResultStatus.Conflict, (await Change(order, "Delivered")).Status);
        Assert.Equal(OrderStatus.New, order.Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1")]
    [InlineData("new")]
    [InlineData("New,Confirmed")]
    public async Task Only_exact_status_names_are_accepted(string? status)
    {
        var order = await PlacedOrder(OrderStatus.New);
        Assert.Equal(ResultStatus.Invalid, (await Change(order, status)).Status);
    }

    [Fact]
    public async Task An_order_of_another_store_is_not_found()
    {
        var order = await PlacedOrder(OrderStatus.New);

        var result = await _service.ChangeStatusAsync(Guid.NewGuid(), order.Id, new ChangeOrderStatusCommand("Cancelled"), _staff, Ct);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        Assert.Equal(OrderStatus.New, order.Status);
    }

    [Fact]
    public async Task Placing_emails_the_confirmation()
    {
        var placed = (await Place(Command(Lamps(2)))).Value!;

        Assert.True(placed.EmailSent);
        Assert.Equal("dana@example.test", Assert.Single(_emails.Sent).To);
        Assert.Equal(placed.TrackingToken, _emails.LastToken);
        Assert.Equal(SecretToken.Hash(placed.TrackingToken), _orders.Orders.Single().TrackingTokenHash);
    }

    [Fact]
    public async Task The_email_goes_out_after_the_order_is_committed()
    {
        // Inside the transaction, a slow mail server would hold the store lock and stop every other shopper.
        bool? duringTransaction = null;
        _emails.OnSend = () => duringTransaction ??= _unitOfWork.InTransaction;

        await Place(Command(Lamps(1)));

        Assert.False(duringTransaction);
        Assert.Equal(1, _unitOfWork.Saves);
    }

    [Fact]
    public async Task A_failed_email_keeps_the_order()
    {
        _emails.Fail = true;

        var result = await Place(Command(Lamps(2)));

        Assert.Equal((ResultStatus.Ok, false), (result.Status, result.Value!.EmailSent));
        Assert.Single(_orders.Orders);
        Assert.Equal(3, _lamp.StockQuantity);
    }

    private Task<Result> CustomerCancels(string? token = null) => _service.CancelByCustomerAsync("shop", token ?? _emails.LastToken, Ct);

    [Theory]
    [InlineData(OrderStatus.New)]
    [InlineData(OrderStatus.Confirmed)]
    public async Task The_customer_cancels_and_stock_goes_back(OrderStatus from)
    {
        var order = await PlacedOrder(from);
        order.UpdatedBy = _staff;   // staff worked on it before

        Assert.Equal(ResultStatus.Ok, (await CustomerCancels()).Status);
        Assert.Equal((OrderStatus.Cancelled, (Guid?)null), (order.Status, order.UpdatedBy));   // no staff member did this
        Assert.Equal(5, _lamp.StockQuantity);

        Assert.Equal(ResultStatus.Ok, (await CustomerCancels()).Status);   // a second click
        Assert.Equal(5, _lamp.StockQuantity);
    }

    [Theory]
    [InlineData(OrderStatus.Shipped, "This order has already shipped. Contact the store to return it.")]
    [InlineData(OrderStatus.Delivered, "This order has already been delivered. Contact the store to return it.")]
    public async Task The_customer_cannot_cancel_once_it_shipped(OrderStatus status, string message)
    {
        var order = await PlacedOrder(status);

        var result = await CustomerCancels();

        Assert.Equal((ResultStatus.Conflict, message), (result.Status, result.Error));
        Assert.Equal((status, 3), (order.Status, _lamp.StockQuantity));
    }

    private Task<Result> CustomerConfirms(string? token = null) => _service.ConfirmByCustomerAsync("shop", token ?? _emails.LastToken, Ct);

    [Fact]
    public async Task The_customer_confirms_a_new_order()
    {
        var order = await PlacedOrder(OrderStatus.New);

        Assert.Equal(ResultStatus.Ok, (await CustomerConfirms()).Status);
        Assert.Equal((OrderStatus.Confirmed, (Guid?)null), (order.Status, order.UpdatedBy));
        Assert.Equal(3, _lamp.StockQuantity);   // confirming moves no stock
    }

    [Fact]
    public async Task Confirming_again_keeps_the_staff_member_who_confirmed()
    {
        var order = await PlacedOrder(OrderStatus.Confirmed);
        order.UpdatedBy = _staff;

        Assert.Equal(ResultStatus.Ok, (await CustomerConfirms()).Status);
        Assert.Equal((OrderStatus.Confirmed, _staff), (order.Status, order.UpdatedBy));
    }

    [Theory]
    [InlineData(OrderStatus.Shipped)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task Only_a_new_order_can_be_confirmed(OrderStatus status)
    {
        var order = await PlacedOrder(status);

        Assert.Equal(ResultStatus.Conflict, (await CustomerConfirms()).Status);
        Assert.Equal(status, order.Status);
    }

    private Task<Result> CustomerMoves(string? address, string? token = null) =>
        _service.ChangeAddressByCustomerAsync("shop", token ?? _emails.LastToken, new ChangeAddressCommand(address), Ct);

    [Fact]
    public async Task The_customer_changes_the_address_of_a_new_order()
    {
        var order = await PlacedOrder(OrderStatus.New);

        Assert.Equal(ResultStatus.Ok, (await CustomerMoves("  5 Oak Ave ")).Status);
        Assert.Equal(("5 Oak Ave", OrderStatus.New), (order.ShippingAddress, order.Status));
        Assert.Equal(2, _unitOfWork.Saves);   // the order, then the address
    }

    [Theory]
    [InlineData(OrderStatus.Confirmed)]
    [InlineData(OrderStatus.Shipped)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public async Task The_address_is_fixed_once_the_order_is_no_longer_new(OrderStatus status)
    {
        var order = await PlacedOrder(status);

        Assert.Equal(ResultStatus.Conflict, (await CustomerMoves("5 Oak Ave")).Status);
        Assert.Equal("12 Main St", order.ShippingAddress);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("501")]
    public async Task A_missing_or_too_long_address_is_refused(string? address)
    {
        var order = await PlacedOrder(OrderStatus.New);

        Assert.Equal(ResultStatus.Invalid, (await CustomerMoves(address == "501" ? new string('a', 501) : address)).Status);
        Assert.Equal("12 Main St", order.ShippingAddress);
    }

    [Theory]
    [InlineData(OrderStatus.New, true)]
    [InlineData(OrderStatus.Shipped, false)]
    public async Task Tracking_shows_the_order(OrderStatus status, bool canCancel)
    {
        await PlacedOrder(status);

        var tracked = (await _service.TrackAsync("shop", _emails.LastToken, Ct)).Value!;

        Assert.Equal((1, status.ToString(), canCancel, 41.00m), (tracked.Number, tracked.Status, tracked.CanCancel, tracked.Total));
        Assert.Equal(new TrackedLine("Lamp", 20.50m, 2, 41.00m), Assert.Single(tracked.Lines));
    }

    [Fact]
    public async Task A_wrong_link_is_not_found()
    {
        await PlacedOrder(OrderStatus.New);
        Assert.Equal(ResultStatus.NotFound, (await _service.TrackAsync("shop", "wrong", Ct)).Status);
        var locks = _orders.Locks;
        Assert.Equal(ResultStatus.NotFound, (await CustomerCancels("wrong")).Status);
        Assert.Equal(ResultStatus.NotFound, (await CustomerConfirms("wrong")).Status);
        Assert.Equal(ResultStatus.NotFound, (await CustomerMoves("5 Oak Ave", "wrong")).Status);
        Assert.Equal(locks, _orders.Locks);   // made-up links must not hold up the store's checkout
    }
}
