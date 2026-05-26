namespace NexusAI.Modules.Embeddings.Application.Services;

/// <summary>
/// Extracts plain text from a document stream.
/// Each implementation handles a specific content type (PDF, plain text, DOCX, etc.).
/// </summary>
public interface ITextExtractor
{
    /// <summary>Returns true when this extractor can handle the given MIME content type.</summary>
    bool CanHandle(string contentType);

    /// <summary>Reads <paramref name="stream"/> and returns all extracted text content.</summary>
    Task<string> ExtractAsync(Stream stream, string contentType, CancellationToken cancellationToken = default);
}
