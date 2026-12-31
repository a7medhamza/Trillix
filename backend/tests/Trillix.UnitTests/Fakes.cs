using Trillix.Application.Catalog;
using Trillix.Application.Email;
using Trillix.Application.Identity;
using Trillix.Application.Ordering;
using Trillix.Domain.Catalog;
using Trillix.Domain.Common;
using Trillix.Domain.Identity;
using Trillix.Domain.Ordering;
using Trillix.Domain.Tenancy;

namespace Trillix.UnitTests;

// In-memory stand-ins for the database, files and hashing. They follow the rules written on each interface
// (deleted rows hidden, one tenant at a time); locks do nothing here, the integration tests cover them.

public sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Saves { get; private set; }
    public Exception? FailWith { get; set; }

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        if (FailWith is not null) throw FailWith;
        Saves++;
        return Task.FromResult(1);
    }

    public bool InTransaction { get; private set; }

    public async Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct = default)
    {
        InTransaction = true;
        try { return await work(); }
        finally { InTransaction = false; }
    }
}

public sealed class FakeEmails : IEmailSender
{
    public List<EmailMessage> Sent { get; } = [];
    public bool Fail { get; set; }
    public Action? OnSend { get; set; }

    public Task<bool> SendAsync(EmailMessage message)
    {
        OnSend?.Invoke();
        if (!Fail) Sent.Add(message);
        return Task.FromResult(!Fail);
    }

    /// <summary>The secret at the end of the link in the last email.</summary>
    public string LastToken => System.Text.RegularExpressions.Regex.Match(Sent[^1].Text, @"https?://\S+/([\w-]+)").Groups[1].Value;
}

public sealed class FakeOrders : IOrderRepository
{
    public Guid? StoreId { get; set; }
    public List<Product> Products { get; } = [];
    public List<Order> Orders { get; } = [];

    public Task<Guid?> GetActiveStoreIdAsync(string storeSlug, CancellationToken ct) => Task.FromResult(StoreId);
    public int Locks { get; private set; }
    public Task LockStoreAsync(Guid tenantId, CancellationToken ct)
    {
        Locks++;
        return Task.CompletedTask;
    }
    public Task<int> NextNumberAsync(Guid tenantId, CancellationToken ct) =>
        Task.FromResult(Orders.Where(o => o.TenantId == tenantId).Select(o => o.Number).DefaultIfEmpty().Max() + 1);
    public Task<List<Product>> GetProductsAsync(Guid tenantId, IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        Task.FromResult(Products.Where(p => p.TenantId == tenantId && !p.IsDeleted && ids.Contains(p.Id)).ToList());
    public Task<bool> TrackingHashExistsAsync(Guid tenantId, string hash, CancellationToken ct) =>
        Task.FromResult(Orders.Any(o => o.TrackingTokenHash == hash && o.TenantId == tenantId && !o.IsDeleted));
    public Task<Order?> GetByTrackingHashAsync(Guid tenantId, string hash, CancellationToken ct) =>
        Task.FromResult(Orders.FirstOrDefault(o => o.TrackingTokenHash == hash && o.TenantId == tenantId && !o.IsDeleted));
    public Task<Order?> GetAsync(Guid tenantId, Guid id, CancellationToken ct) =>
        Task.FromResult(Orders.FirstOrDefault(o => o.Id == id && o.TenantId == tenantId && !o.IsDeleted));
    public void Add(Order order) => Orders.Add(order);
}

public sealed class FakeProducts : IProductRepository
{
    public List<Product> Items { get; } = [];

    public Task<Product?> GetAsync(Guid tenantId, Guid id, CancellationToken ct) =>
        Task.FromResult(Items.FirstOrDefault(p => p.Id == id && p.TenantId == tenantId && !p.IsDeleted));
    public Task<Product?> GetWithImagesAsync(Guid tenantId, Guid id, CancellationToken ct) => GetAsync(tenantId, id, ct);
    public Task<bool> SkuExistsAsync(Guid tenantId, string sku, Guid? excludeId, CancellationToken ct) =>
        Task.FromResult(Items.Any(p => p.TenantId == tenantId && p.Sku == sku && p.Id != excludeId));
    public Task<bool> SlugExistsAsync(Guid tenantId, string slug, Guid? excludeId, CancellationToken ct) =>
        Task.FromResult(Items.Any(p => p.TenantId == tenantId && p.Slug == slug && p.Id != excludeId));
    public void Add(Product product) => Items.Add(product);
    public void Remove(Product product) => product.IsDeleted = true;
    public void AddImage(ProductImage image) => Items.Single(p => p.Id == image.ProductId).Images.Add(image);   // EF links them the same way
    public void RemoveImage(ProductImage image) => image.IsDeleted = true;
    public Task LockAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
}

public sealed class FakeStaff : IStaffRepository
{
    public List<Staff> Items { get; } = [];

    public Task<Staff?> GetAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Items.FirstOrDefault(s => s.Id == id && !s.IsDeleted));
    public Task<Staff?> GetByEmailAsync(string email, CancellationToken ct) =>
        Task.FromResult(Items.FirstOrDefault(s => s.Email == email && !s.IsDeleted));
    public Task<Staff?> GetByActivationHashAsync(string tokenHash, CancellationToken ct) =>
        Task.FromResult(Items.FirstOrDefault(s => s.ActivationTokenHash == tokenHash && !s.IsDeleted));
    public Task<bool> AnyAsync(CancellationToken ct) => Task.FromResult(Items.Any(s => !s.IsDeleted));
    public Task<List<Staff>> ListByTenantAsync(Guid tenantId, CancellationToken ct) =>
        Task.FromResult(Items.Where(s => s.TenantId == tenantId && !s.IsDeleted).OrderBy(s => s.FullName).ToList());
    public Task<bool> EmailExistsAsync(string email, Guid? excludeId, CancellationToken ct) =>
        Task.FromResult(Items.Any(s => s.Email == email && s.Id != excludeId));
    public void Add(Staff staff) => Items.Add(staff);
    public void Remove(Staff staff) => staff.IsDeleted = true;
}

public sealed class FakeTenants : ITenantRepository
{
    public List<Tenant> Items { get; } = [];

    public Task<List<Tenant>> ListAsync(CancellationToken ct) =>
        Task.FromResult(Items.Where(t => !t.IsDeleted).OrderBy(t => t.Name).ToList());
    public Task<Tenant?> GetAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Items.FirstOrDefault(t => t.Id == id && !t.IsDeleted));
    public Task<Tenant?> GetBySlugAsync(string slug, CancellationToken ct) =>
        Task.FromResult(Items.FirstOrDefault(t => t.Slug == slug && !t.IsDeleted));
    public Task<bool> SlugExistsAsync(string slug, Guid? excludeId, CancellationToken ct) =>
        Task.FromResult(Items.Any(t => t.Slug == slug && t.Id != excludeId));
    public void Add(Tenant tenant) => Items.Add(tenant);
    public void Remove(Tenant tenant) => tenant.IsDeleted = true;
}

public sealed class FakeRefreshTokens(FakeStaff staff) : IRefreshTokenRepository
{
    public List<RefreshToken> Items { get; } = [];

    public Task<RefreshToken?> GetUnrevokedByHashAsync(string tokenHash, CancellationToken ct)
    {
        var row = Items.FirstOrDefault(t => t.TokenHash == tokenHash && t.RevokedAt is null);
        if (row is not null) row.Staff = staff.Items.Single(s => s.Id == row.StaffId);
        return Task.FromResult(row);
    }

    public void Add(RefreshToken token) => Items.Add(token);
}

public sealed class FakePasswords : IPasswordService
{
    public string Hash(string password) => "hash:" + password;
    public bool Verify(string password, string storedHash) => storedHash == Hash(password);
}

public sealed class FakeAccessTokens : IJwtAccessTokenService
{
    public (string Token, int ExpiresInSeconds) CreateAccessToken(Staff staff, Tenant? tenant) =>
        ($"access:{staff.Id}:{tenant?.Id}", 900);
}

public sealed class FakeImageStorage : IImageStorage
{
    public List<string> Files { get; } = [];

    public Task<string> SaveAsync(Stream content, string extension, CancellationToken ct)
    {
        var name = Guid.NewGuid().ToString("N") + extension;
        Files.Add(name);
        return Task.FromResult(name);
    }

    public Task DeleteAsync(string fileName, CancellationToken ct)
    {
        Files.Remove(fileName);
        return Task.CompletedTask;
    }
}
