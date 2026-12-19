using Trillix.Application.Ordering;

namespace Trillix.Application.Dashboard;

/// <summary>A store's figures for its dashboard. Sales leave cancelled orders out.</summary>
/// <param name="Sales">The last <see cref="DashboardSummary.Days"/> days, oldest first, one entry per UTC day, zeros included.</param>
public sealed record DashboardSummary(
    decimal Revenue, int Orders, decimal AverageOrder,
    int NewOrders, int ToShip,
    int Products, int OutOfStock, int LowStock,
    int ActiveStaff, int InactiveStaff,
    List<DaySales> Sales, List<OrderListItem> RecentOrders, List<StockAlert> RunningLow)
{
    public const int Days = 30;
    public const int LowStockAt = 5;   // on sale with this many or fewer left
}

public sealed record DaySales(DateOnly Date, int Orders, decimal Revenue);

public sealed record StockAlert(Guid Id, string Name, string Sku, int StockQuantity);

/// <summary>Read-side port: aggregates straight from storage.</summary>
public interface IDashboardQueries
{
    Task<DashboardSummary> GetAsync(Guid tenantId, DateTime now, CancellationToken ct);
}
