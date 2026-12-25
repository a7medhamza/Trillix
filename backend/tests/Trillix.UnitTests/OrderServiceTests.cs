using System.Globalization;
using Trillix.Application.Common;
using Trillix.Application.Ordering;
using Trillix.Domain.Catalog;
using Trillix.Domain.Ordering;

namespace Trillix.UnitTests;

public class OrderServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly Guid _store = Guid.NewGuid();
    private readonly Guid _staff = Guid.NewGuid();
    private readonly FakeOrders _orders = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly Product _lamp;
    private readonly OrderService _service;

    public OrderServiceTests()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;   // prices in messages: 20.50, not 20,50
        _lamp = new Product { TenantId = _store, Name = "Lamp", Sku = "L-1", Price = 20.50m, StockQuantity = 5 };
        _orders.StoreId = _store;
        _orders.Products.Add(_lamp);
        _service = new OrderService(_orders, null!, _unitOfWork);   // the read side is not used here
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
        Assert.Equal(new PlacedOrder(1, 41.00m), result.Value);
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
}
