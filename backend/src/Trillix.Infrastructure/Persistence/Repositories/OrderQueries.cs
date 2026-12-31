using Microsoft.EntityFrameworkCore;
using Trillix.Application.Ordering;
using Trillix.Domain.Ordering;

namespace Trillix.Infrastructure.Persistence.Repositories;

public class OrderQueries(AppDbContext db) : IOrderQueries
{
    public async Task<List<OrderListItem>> ListAsync(Guid tenantId, CancellationToken ct)
    {
        var rows = await db.Orders
            .AsNoTracking()
            .Where(o => o.TenantId == tenantId)
            .OrderByDescending(o => o.Number)
            .Select(o => new { o.Id, o.Number, o.Status, o.CustomerName, o.CustomerEmail, Items = o.Lines.Sum(l => l.Quantity), o.Total, o.CreatedAt })
            .ToListAsync(ct);
        // Status leaves as its name, mapped here rather than in SQL.
        return rows.Select(o => new OrderListItem(o.Id, o.Number, o.Status.ToString(), o.CustomerName, o.CustomerEmail, o.Items, o.Total, o.CreatedAt)).ToList();
    }

    public async Task<OrderDetails?> GetAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        var o = await db.Orders
            .AsNoTracking()
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == id && x.TenantId == tenantId, ct);
        if (o is null) return null;

        // Separate query, as for products: deleted staff still show by name.
        var changedBy = o.UpdatedBy is { } staffId
            ? await db.Staff.IgnoreQueryFilters().Where(s => s.Id == staffId).Select(s => s.FullName).FirstOrDefaultAsync(ct)
            : o.UpdatedAt is not null ? "the customer"   // staff always leave their id
            : null;

        return new OrderDetails(
            o.Id, o.Number, o.Status.ToString(), o.Status.Next().Select(s => s.ToString()).ToArray(),
            o.CustomerName, o.CustomerEmail, o.CustomerPhone, o.ShippingAddress, o.Note,
            o.Total, o.CreatedAt,
            o.Lines.OrderBy(l => l.ProductName)
                .Select(l => new OrderLineItem(l.ProductId, l.ProductName, l.Sku, l.UnitPrice, l.Quantity, l.LineTotal))
                .ToList(),
            o.UpdatedAt ?? o.CreatedAt,
            changedBy);
    }
}
