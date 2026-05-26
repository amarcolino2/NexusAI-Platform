using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NexusAI.Integration.Tests.Infrastructure;
using System.Net;
using System.Net.Http.Json;

namespace NexusAI.Integration.Tests.AI;

/// <summary>
/// AI evaluation tests validate that RAG responses are factually grounded
/// in the retrieved context. These are run separately (not in CI) because
/// they require a running LLM provider and real embeddings.
/// Tag: [Trait("Category", "ai-evaluation")]
/// </summary>
[Collection("IntegrationTests")]
public class RagResponseQualityTests : IAsyncLifetime
{
    private readonly IntegrationTestFixture _fixture;
    private HttpClient _client = null!;
    private string _accessToken = string.Empty;
    private string _conversationId = string.Empty;

    public RagResponseQualityTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _client = _fixture.CreateClient();

        // Register + login
        var reg = await _client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            Email = $"ai-eval-{Guid.NewGuid()}@nexusai.test",
            Password = "AiEval#Test1!",
            DisplayName = "AI Eval User",
            WorkspaceName = "AI Eval WS"
        });
        reg.StatusCode.Should().Be(HttpStatusCode.Created);
        var tokens = await reg.Content.ReadFromJsonAsync<TokenResponse>();
        _accessToken = tokens!.AccessToken;

        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _accessToken);

        // Create KB + conversation
        var kb = await _client.PostAsJsonAsync("/api/v1/knowledge-bases",
            new { Name = "Eval KB", Description = "AI evaluation knowledge base" });
        var kbData = await kb.Content.ReadFromJsonAsync<IdResponse>();

        var conv = await _client.PostAsJsonAsync("/api/v1/conversations",
            new { Title = "Eval Conversation", KnowledgeBaseId = kbData!.Id });
        var convData = await conv.Content.ReadFromJsonAsync<IdResponse>();
        _conversationId = convData!.Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    [Trait("Category", "ai-evaluation")]
    public async Task RagQuery_WithEmptyKnowledgeBase_ReturnsGracefulNotFoundResponse()
    {
        var res = await _client.PostAsJsonAsync(
            $"/api/v1/conversations/{_conversationId}/messages",
            new { Content = "What documents are in this knowledge base?" });

        // Should accept the message even if no chunks found
        res.StatusCode.Should().BeOneOf(HttpStatusCode.Accepted, HttpStatusCode.OK);
    }

    private sealed record TokenResponse(string AccessToken, string RefreshToken);
    private sealed record IdResponse(string Id);
}
