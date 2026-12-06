namespace Trillix.Application.Catalog;

public interface IImageStorage
{
    Task<string> SaveAsync(Stream content, string extension, CancellationToken ct);
    Task DeleteAsync(string fileName, CancellationToken ct);
}
