using Microsoft.Extensions.Configuration;
using NexusAI.Modules.KnowledgeBase.Application.Services;
using NexusAI.SharedKernel.Application;

namespace NexusAI.Modules.KnowledgeBase.Infrastructure.Services;

/// <summary>
/// Stores uploaded documents on the local filesystem.
/// Also implements <see cref="IDocumentFileReader"/> for cross-module file access.
/// </summary>
public sealed class LocalStorageService : IStorageService, IDocumentFileReader
{
    private readonly string _basePath;

    public LocalStorageService(IConfiguration configuration)
    {
        _basePath = configuration["Storage:LocalPath"] ?? "./uploads";
        Directory.CreateDirectory(_basePath);
    }

    public async Task<string> SaveAsync(
        string fileName,
        string contentType,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        var safeName = Path.GetFileName(fileName);
        var unique = $"{Guid.NewGuid()}_{safeName}";
        var fullPath = Path.Combine(_basePath, unique);

        await using var file = File.Create(fullPath);
        await content.CopyToAsync(file, cancellationToken);

        return unique;
    }

    public Task DeleteAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        var fullPath = Path.Combine(_basePath, storagePath);
        if (File.Exists(fullPath)) File.Delete(fullPath);
        return Task.CompletedTask;
    }

    public Task<Stream> ReadAsync(string storagePath, CancellationToken cancellationToken = default)
        => OpenReadAsync(storagePath, cancellationToken);

    public Task<Stream> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default)
    {
        var fullPath = Path.Combine(_basePath, storagePath);
        Stream stream = File.OpenRead(fullPath);
        return Task.FromResult(stream);
    }
}
