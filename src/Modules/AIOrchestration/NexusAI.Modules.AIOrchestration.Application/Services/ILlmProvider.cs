namespace NexusAI.Modules.AIOrchestration.Application.Services;

public sealed record LlmRequest(
    string SystemPrompt,
    string UserMessage,
    int MaxTokens = 1024,
    float Temperature = 0.7f);

public sealed record LlmResponse(
    string Content,
    int PromptTokens,
    int CompletionTokens,
    string Provider);

public interface ILlmProvider
{
    string ProviderName { get; }
    Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default);
    IAsyncEnumerable<string> StreamAsync(LlmRequest request, CancellationToken cancellationToken = default);
}
