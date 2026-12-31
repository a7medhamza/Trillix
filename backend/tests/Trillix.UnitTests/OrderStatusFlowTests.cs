using Trillix.Domain.Ordering;
using static Trillix.Domain.Ordering.OrderStatus;

namespace Trillix.UnitTests;

public class OrderStatusFlowTests
{
    private static readonly HashSet<(OrderStatus, OrderStatus)> Allowed =
    [
        (New, Confirmed), (New, Cancelled), (Confirmed, Shipped), (Confirmed, Cancelled),
        (Shipped, Delivered), (Shipped, Cancelled),
    ];

    [Fact]
    public void Only_the_listed_moves_are_allowed()
    {
        foreach (var from in Enum.GetValues<OrderStatus>())
            foreach (var to in Enum.GetValues<OrderStatus>())
                Assert.True(Allowed.Contains((from, to)) == from.Next().Contains(to), $"{from} -> {to}");
    }

    [Fact]
    public void Customers_can_cancel_until_the_order_ships() =>
        Assert.Equal([OrderStatus.New, OrderStatus.Confirmed], Enum.GetValues<OrderStatus>().Where(s => s.CustomerCanCancel()));
}
