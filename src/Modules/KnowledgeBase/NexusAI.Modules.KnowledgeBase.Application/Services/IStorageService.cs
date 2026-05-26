namespace NexusAI.Modules.KnowledgeBase.Application.Services;

public interface IStorageService
{
    Task<string> SaveAsync(
        string fileName,
        string contentType,
        Stream content,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default);

    Task<Stream> ReadAsync(string storagePath, CancellationToken cancellationToken = default);
}
