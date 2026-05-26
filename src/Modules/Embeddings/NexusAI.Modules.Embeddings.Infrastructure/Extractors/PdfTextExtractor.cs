using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using NexusAI.Modules.Embeddings.Application.Services;

namespace NexusAI.Modules.Embeddings.Infrastructure.Extractors;

/// <summary>
/// Extracts text from PDF documents using PdfPig (pure .NET, no native dependencies).
/// Preserves reading order: words are joined within a page, pages separated by double newlines.
/// </summary>
public sealed class PdfTextExtractor : ITextExtractor
{
    public bool CanHandle(string contentType)
        => contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase);

    public Task<string> ExtractAsync(Stream stream, string contentType, CancellationToken cancellationToken = default)
    {
        // PdfPig works synchronously; wrap with Task.Run to avoid blocking an async context
        return Task.Run(() => ExtractText(stream), cancellationToken);
    }

    private static string ExtractText(Stream stream)
    {
        // PdfDocument.Open requires a seekable stream or byte array
        byte[] bytes;
        if (stream is MemoryStream ms)
        {
            bytes = ms.ToArray();
        }
        else
        {
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            bytes = buffer.ToArray();
        }

        using var document = PdfDocument.Open(bytes);
        var pageTexts = new List<string>(document.NumberOfPages);

        foreach (Page page in document.GetPages())
        {
            // GetWords() respects natural reading order when available
            var pageText = string.Join(" ", page.GetWords().Select(w => w.Text));
            if (!string.IsNullOrWhiteSpace(pageText))
                pageTexts.Add(pageText);
        }

        return string.Join("\n\n", pageTexts);
    }
}
