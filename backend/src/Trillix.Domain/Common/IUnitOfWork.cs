namespace Trillix.Domain.Common;

/// <summary>Commits every change tracked by the repositories in one transaction.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>Runs the work in one database transaction, committed when it returns and rolled back if it throws.</summary>
    Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct = default);
}
