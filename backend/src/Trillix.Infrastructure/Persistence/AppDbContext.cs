using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trillix.Domain.Catalog;
using Trillix.Domain.Common;
using Trillix.Domain.Identity;
using Trillix.Domain.Tenancy;

namespace Trillix.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Tenant>(e =>
        {
            e.Property(t => t.Name).HasMaxLength(200).IsRequired();
            e.Property(t => t.Slug).HasMaxLength(63).IsRequired();   // max length of a DNS label
            e.HasIndex(t => t.Slug).IsUnique();
            AuditedByStaff(e);
        });

        b.Entity<Staff>(e =>
        {
            e.Property(s => s.Email).HasMaxLength(256).IsRequired();
            e.Property(s => s.FullName).HasMaxLength(200).IsRequired();
            e.Property(s => s.PasswordHash).HasMaxLength(255).IsRequired();
            e.Property(s => s.Role).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(s => s.Email).IsUnique();   // global: dashboard login finds the tenant from the email
            e.HasOne<Tenant>().WithMany()
                .HasForeignKey(s => s.TenantId)
                .OnDelete(DeleteBehavior.NoAction);
            e.ToTable(t => t.HasCheckConstraint("CK_Staff_Role_TenantId",
                "([Role] = 'SuperAdmin' AND [TenantId] IS NULL) OR ([Role] <> 'SuperAdmin' AND [TenantId] IS NOT NULL)"));
            AuditedByStaff(e);
        });

        b.Entity<RefreshToken>(e =>
        {
            e.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();
            e.HasIndex(t => t.TokenHash);
            e.HasOne(t => t.Staff).WithMany()
                .HasForeignKey(t => t.StaffId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Tenant>().WithMany()
                .HasForeignKey(t => t.TenantId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<Product>(e =>
        {
            e.Property(p => p.Name).HasMaxLength(200).IsRequired();
            e.Property(p => p.Slug).HasMaxLength(200).IsRequired();
            e.Property(p => p.Sku).HasMaxLength(50).IsRequired();
            e.Property(p => p.Price).HasPrecision(18, 2);
            e.Property(p => p.RowVersion).IsRowVersion();
            e.HasIndex(p => new { p.TenantId, p.Sku }).IsUnique();
            e.HasIndex(p => new { p.TenantId, p.Slug }).IsUnique();
            e.HasOne<Tenant>().WithMany().HasForeignKey(p => p.TenantId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<ProductImage>(e =>
        {
            e.Property(i => i.FileName).HasMaxLength(100).IsRequired();
            e.Property(i => i.OriginalFileName).HasMaxLength(260).IsRequired();
            e.Property(i => i.ContentType).HasMaxLength(50).IsRequired();
            e.HasOne(i => i.Product).WithMany(p => p.Images)
             .HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        // Soft delete: every query on a BaseEntity skips IsDeleted rows. Use IgnoreQueryFilters() to see them.
        foreach (var type in b.Model.GetEntityTypes().Where(t => typeof(BaseEntity).IsAssignableFrom(t.ClrType)))
        {
            var entity = Expression.Parameter(type.ClrType, "e");
            type.SetQueryFilter(Expression.Lambda(
                Expression.Not(Expression.Property(entity, nameof(BaseEntity.IsDeleted))), entity));
        }
    }

    // CreatedBy/UpdatedBy reference Staff. NO ACTION: SQL Server rejects multiple cascade paths,
    // and staff are soft-deleted anyway.
    private static void AuditedByStaff<T>(EntityTypeBuilder<T> e) where T : AuditableEntity
    {
        e.HasOne<Staff>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.NoAction);
        e.HasOne<Staff>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.NoAction);
    }

    // Every SaveChanges/SaveChangesAsync overload ends in one of these two.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplySoftDeleteAndAudit();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        ApplySoftDeleteAndAudit();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    private void ApplySoftDeleteAndAudit()
    {
        // Remove() never deletes a row: it becomes an update that sets IsDeleted.
        foreach (var entry in ChangeTracker.Entries<BaseEntity>().Where(e => e.State == EntityState.Deleted).ToList())
        {
            entry.State = EntityState.Modified;
            entry.Entity.IsDeleted = true;
        }

        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
            if (entry.State == EntityState.Modified)
                entry.Entity.UpdatedAt = DateTime.UtcNow;
            else if (entry.State == EntityState.Added)
                entry.Entity.CreatedAt = DateTime.UtcNow;
    }
}
