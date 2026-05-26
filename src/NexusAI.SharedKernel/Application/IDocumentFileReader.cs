namespace NexusAI.SharedKernel.Application;

/// <summary>
/// Cross-module abstraction for reading stored document files.
/// Implemented by the KnowledgeBase module's storage infrastructure
/// and injected into any module that needs to read raw document bytes.
/// </summary>
public interface IDocumentFileReader
{
    /// <summary>Opens a read-only stream for the file at the given storage path.</summary>
    Task<Stream> OpenReadAsync(string storagePath, CancellationToken cancellationToken = default);
}
