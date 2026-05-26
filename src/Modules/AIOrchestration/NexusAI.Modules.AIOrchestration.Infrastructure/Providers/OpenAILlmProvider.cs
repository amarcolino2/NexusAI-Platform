using Microsoft.Extensions.Configuration;
using NexusAI.Modules.AIOrchestration.Application.Services;
using OpenAI.Chat;

namespace NexusAI.Modules.AIOrchestration.Infrastructure.Providers;

public sealed class OpenAILlmProvider : ILlmProvider
{
    private readonly ChatClient _client;
    private readonly string _model;

    public string ProviderName => "OpenAI";

    public OpenAILlmProvider(IConfiguration configuration)
    {
        var apiKey = configuration["OpenAI:ApiKey"]
            ?? throw new InvalidOperationException("OpenAI API key not configured.");
        _model = configuration["OpenAI:DefaultModel"] ?? "gpt-4o-mini";
        _client = new ChatClient(_model, apiKey);
    }

    public async Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default)
    {
        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(request.SystemPrompt),
            new UserChatMessage(request.UserMessage)
        };

        var options = new ChatCompletionOptions
        {
            MaxOutputTokenCount = request.MaxTokens,
            Temperature = request.Temperature
        };

        var response = await _client.CompleteChatAsync(messages, options, cancellationToken);
        var completion = response.Value;

        return new LlmResponse(
            Content: completion.Content[0].Text,
            PromptTokens: completion.Usage.InputTokenCount,
            CompletionTokens: completion.Usage.OutputTokenCount,
            Provider: ProviderName);
    }

    public async IAsyncEnumerable<string> StreamAsync(
        LlmRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var messages = new List<ChatMessage>
        {
            new SystemChatMessage(request.SystemPrompt),
            new UserChatMessage(request.UserMessage)
        };

        var options = new ChatCompletionOptions { Temperature = request.Temperature };

        await foreach (var update in _client.CompleteChatStreamingAsync(messages, options, cancellationToken))
        {
            foreach (var part in update.ContentUpdate)
                if (!string.IsNullOrEmpty(part.Text))
                    yield return part.Text;
        }
    }
}
