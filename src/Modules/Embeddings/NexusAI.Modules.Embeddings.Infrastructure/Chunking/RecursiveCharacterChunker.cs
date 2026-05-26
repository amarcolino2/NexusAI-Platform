using NexusAI.Modules.Embeddings.Application.Services;

namespace NexusAI.Modules.Embeddings.Infrastructure.Chunking;

public sealed class RecursiveCharacterChunker : ITextChunker
{
    private static readonly char[] _separators = { '\n', '.', '!', '?', ';', ',', ' ' };

    public IReadOnlyList<string> Chunk(string text, int chunkSize, int overlap)
    {
        if (string.IsNullOrWhiteSpace(text)) return Array.Empty<string>();

        var chunks = new List<string>();
        var start = 0;

        while (start < text.Length)
        {
            var end = Math.Min(start + chunkSize, text.Length);

            if (end < text.Length)
            {
                // Try to break at a natural boundary
                var searchFrom = Math.Max(start, end - 50);
                var breakPoint = -1;
                foreach (var sep in _separators)
                {
                    var idx = text.LastIndexOf(sep, end - 1, end - searchFrom);
                    if (idx > breakPoint) breakPoint = idx;
                }
                if (breakPoint > start) end = breakPoint + 1;
            }

            var chunk = text[start..end].Trim();
            if (!string.IsNullOrWhiteSpace(chunk))
                chunks.Add(chunk);

            start = end - overlap;
            if (start >= end) start = end; // safety
        }

        return chunks;
    }
}
