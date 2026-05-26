namespace NexusAI.Modules.Embeddings.Application.Services;

public interface ITextChunker
{
    IReadOnlyList<string> Chunk(string text, int chunkSize, int overlap);
}
