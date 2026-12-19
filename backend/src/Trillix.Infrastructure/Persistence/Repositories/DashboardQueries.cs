using Microsoft.EntityFrameworkCore;
using Trillix.Application.Dashboard;
using Trillix.Application.Ordering;
using Trillix.Domain.Ordering;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class DashboardQueries(AppDbContext db) : IDashboardQueries
{
    public async Task<DashboardSummary> GetAsync(Guid tenantId, DateTime now, CancellationToken ct)
    {
        // shortcut: days are UTC days, so a store far from UTC sees late-evening sales on the next day; pass the store's time zone once stores have one.
        var today = DateOnly.FromDateTime(now);
        var first = today.AddDays(1 - DashboardSummary.Days);
        var since = first.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var orders = db.Orders.AsNoTracking().Where(o => o.TenantId == tenantId);

        var days = await orders
            .Where(o => o.CreatedAt >= since && o.Status != OrderStatus.Cancelled)
            .GroupBy(o => o.CreatedAt.Date)
            .Select(g => new { Date = g.Key, Orders = g.Count(), Revenue = g.Sum(o => o.Total) })
            .ToListAsync(ct);
        var byDay = days.ToDictionary(d => DateOnly.FromDateTime(d.Date));
        var sales = Enumerable.Range(0, DashboardSummary.Days)
            .Select(i => first.AddDays(i))
            .Select(d => byDay.TryGetValue(d, out var s) ? new DaySales(d, s.Orders, s.Revenue) : new DaySales(d, 0, 0))
            .ToList();

        var counts = await orders
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Count, ct);

        var recent = (await orders
            .OrderByDescending(o => o.Number)
            .Take(5)
            .Select(o => new { o.Id, o.Number, o.Status, o.CustomerName, o.CustomerEmail, Items = o.Lines.Sum(l => l.Quantity), o.Total, o.CreatedAt })
            .ToListAsync(ct))
            .Select(o => new OrderListItem(o.Id, o.Number, o.Status.ToString(), o.CustomerName, o.CustomerEmail, o.Items, o.Total, o.CreatedAt))
            .ToList();

        // Only products on sale count as out of stock or running low: inactive ones aren't sold anyway.
        var products = db.Products.AsNoTracking().Where(p => p.TenantId == tenantId);
        var productCount = await products.CountAsync(ct);
        var onSale = products.Where(p => p.IsActive);
        var outOfStock = await onSale.CountAsync(p => p.StockQuantity == 0, ct);
        var low = onSale.Where(p => p.StockQuantity > 0 && p.StockQuantity <= DashboardSummary.LowStockAt);
        var lowStock = await low.CountAsync(ct);
        var runningLow = await onSale
            .Where(p => p.StockQuantity <= DashboardSummary.LowStockAt)
            .OrderBy(p => p.StockQuantity).ThenBy(p => p.Name)
            .Take(5)
            .Select(p => new StockAlert(p.Id, p.Name, p.Sku, p.StockQuantity))
            .ToListAsync(ct);

        var staff = await db.Staff.AsNoTracking()
            .Where(s => s.TenantId == tenantId)
            .GroupBy(s => s.IsActive)
            .Select(g => new { Active = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Active, g => g.Count, ct);

        var orderCount = sales.Sum(d => d.Orders);
        var revenue = sales.Sum(d => d.Revenue);
        return new DashboardSummary(
            revenue, orderCount, orderCount == 0 ? 0 : Math.Round(revenue / orderCount, 2),
            counts.GetValueOrDefault(OrderStatus.New), counts.GetValueOrDefault(OrderStatus.Confirmed),
            productCount, outOfStock, lowStock,
            staff.GetValueOrDefault(true), staff.GetValueOrDefault(false),
            sales, recent, runningLow);
    }
}
