using FluentAssertions;
using MediatR;
using NexusAI.Modules.AIOrchestration.Application.Commands;
using NexusAI.Modules.AIOrchestration.Application.Services;
using NexusAI.Modules.AIOrchestration.Contracts.Commands;
using NexusAI.SharedKernel.Application;
using NSubstitute;

namespace NexusAI.Modules.AIOrchestration.Application.Tests;

public class RagQueryCommandHandlerTests
{
    private readonly ILlmProvider _llmProvider = Substitute.For<ILlmProvider>();
    private readonly ISemanticCacheService _cache = Substitute.For<ISemanticCacheService>();
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    [Fact]
    public async Task Handle_CacheHit_ReturnsCachedResponseWithoutCallingLlm()
    {
        // Arrange
        var cachedAnswer = "NexusAI is an AI platform.";

        _cache
            .GetAsync(Arg.Any<string>(), Arg.Any<float[]>(), Arg.Any<CancellationToken>())
            .Returns(cachedAnswer);

        var command = new RagQueryCommand(
            Query: "What is NexusAI?",
            KnowledgeBaseId: Guid.NewGuid());

        // Act
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Answer.Should().Be(cachedAnswer);
        result.Value.FromCache.Should().BeTrue();
        await _llmProvider.DidNotReceive()
            .CompleteAsync(Arg.Any<LlmRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CacheMiss_CallsLlmAndCachesResult()
    {
        // Arrange
        var llmAnswer = "RAG stands for Retrieval-Augmented Generation.";

        _cache
            .GetAsync(Arg.Any<string>(), Arg.Any<float[]>(), Arg.Any<CancellationToken>())
            .Returns((string?)null);

        _llmProvider
            .CompleteAsync(Arg.Any<LlmRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LlmResponse(llmAnswer, PromptTokens: 10, CompletionTokens: 50, Provider: "test"));

        var command = new RagQueryCommand(
            Query: "Explain RAG pipelines",
            KnowledgeBaseId: Guid.NewGuid());

        // Act
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Answer.Should().Be(llmAnswer);
        result.Value.FromCache.Should().BeFalse();
        await _cache.Received(1).SetAsync(
            Arg.Any<string>(),
            Arg.Any<float[]>(),
            llmAnswer,
            Arg.Any<CancellationToken>());
    }

    private RagQueryCommandHandler CreateHandler() =>
        new(_llmProvider, _cache, _mediator);
}

