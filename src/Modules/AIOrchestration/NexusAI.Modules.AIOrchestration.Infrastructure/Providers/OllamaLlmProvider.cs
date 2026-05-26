using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using NexusAI.Modules.AIOrchestration.Application.Abstractions;

namespace NexusAI.Modules.AIOrchestration.Infrastructure.Providers;

/// <summary>
/// LLM provider backed by a local Ollama instance (/api/generate).
/// Supports both blocking completion and streaming token-by-token.
/// </summary>
internal sealed class OllamaLlmProvider : ILlmProvider
{
    private readonly HttpClient _http;
    private readonly string _defaultModel;

    public OllamaLlmProvider(HttpClient http, string defaultModel)
    {
        _http = http;
        _defaultModel = defaultModel;
    }

    public string ProviderName => "Ollama";

    public async Task<LlmResponse> CompleteAsync(
        LlmRequest request,
        CancellationToken cancellationToken = default)
    {
        var body = BuildRequestBody(request, stream: false);
        var httpResponse = await _http.PostAsJsonAsync(
            "/api/generate", body, cancellationToken);
        httpResponse.EnsureSuccessStatusCode();

        var result = await httpResponse.Content.ReadFromJsonAsync<OllamaGenerateResponse>(
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Null response from Ollama.");

        return new LlmResponse(
            result.Response,
            result.PromptEvalCount,
            result.EvalCount,
            ProviderName);
    }

    public async IAsyncEnumerable<string> StreamAsync(
        LlmRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var body = BuildRequestBody(request, stream: true);
        var content = new StringContent(
            JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/generate")
        {
            Content = content
        };

        using var response = await _http.SendAsync(
            httpRequest,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(line)) continue;

            OllamaStreamChunk? chunk;
            try
            {
                chunk = JsonSerializer.Deserialize<OllamaStreamChunk>(line);
            }
            catch (JsonException)
            {
                continue;
            }

            if (chunk is not null && !string.IsNullOrEmpty(chunk.Response))
                yield return chunk.Response;

            if (chunk?.Done == true) yield break;
        }
    }

    private object BuildRequestBody(LlmRequest request, bool stream) => new
    {
        model = _defaultModel,
        prompt = BuildPrompt(request),
        stream,
        options = new
        {
            temperature = request.Temperature,
            num_predict = request.MaxTokens
        }
    };

    private static string BuildPrompt(LlmRequest request)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
            sb.Append($"[System]: {request.SystemPrompt}\n\n");
        sb.Append($"[Human]: {request.UserMessage}\n\n");
        sb.Append("[Assistant]: ");
        return sb.ToString();
    }

    private sealed record OllamaGenerateResponse(
        string Response,
        bool Done,
        int PromptEvalCount,
        int EvalCount);

    private sealed record OllamaStreamChunk(string Response, bool Done);
}
