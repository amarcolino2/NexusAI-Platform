using NexusAI.Modules.Embeddings.Application.Services;

namespace NexusAI.Modules.Embeddings.Infrastructure.Extractors;

/// <summary>
/// Extracts text from plain-text documents (text/plain, text/markdown, text/csv, text/html, etc.).
/// </summary>
public sealed class PlainTextExtractor : ITextExtractor
{
    public bool CanHandle(string contentType)
        => contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
           || contentType.Equals("application/json", StringComparison.OrdinalIgnoreCase)
           || contentType.Equals("application/xml", StringComparison.OrdinalIgnoreCase);

    public async Task<string> ExtractAsync(Stream stream, string contentType, CancellationToken cancellationToken = default)
    {
        using var reader = new StreamReader(stream, leaveOpen: false);
        return await reader.ReadToEndAsync(cancellationToken);
    }
}
