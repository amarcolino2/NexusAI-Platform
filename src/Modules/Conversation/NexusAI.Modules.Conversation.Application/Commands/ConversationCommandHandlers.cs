using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Conversation.Contracts.Commands;
using NexusAI.Modules.Conversation.Contracts.DTOs;
using NexusAI.Modules.Conversation.Domain.Aggregates;
using NexusAI.Modules.Conversation.Domain.Repositories;
using NexusAI.Modules.AIOrchestration.Contracts.Commands;
using NexusAI.Modules.AIOrchestration.Contracts.DTOs;

namespace NexusAI.Modules.Conversation.Application.Commands;

public sealed class CreateConversationCommandHandler
    : IRequestHandler<CreateConversationCommand, Result<ConversationDto>>
{
    private readonly IConversationRepository _repo;

    public CreateConversationCommandHandler(IConversationRepository repo) => _repo = repo;

    public async Task<Result<ConversationDto>> Handle(
        CreateConversationCommand request, CancellationToken cancellationToken)
    {
        var conv = Conversation.Create(request.Title, request.KnowledgeBaseId, request.UserId);
        await _repo.AddAsync(conv, cancellationToken);

        return Result.Success(new ConversationDto(
            conv.Id, conv.Title, conv.KnowledgeBaseId,
            conv.UserId, 0, conv.CreatedAt, null));
    }
}

public sealed class SendMessageCommandHandler
    : IRequestHandler<SendMessageCommand, Result<MessageDto>>
{
    private const int MaxHistoryTurns = 10;

    private readonly IConversationRepository _repo;
    private readonly IMediator _mediator;
    private readonly IConfiguration _config;
    private readonly ILogger<SendMessageCommandHandler> _logger;

    public SendMessageCommandHandler(
        IConversationRepository repo,
        IMediator mediator,
        IConfiguration config,
        ILogger<SendMessageCommandHandler> logger)
    {
        _repo = repo;
        _mediator = mediator;
        _config = config;
        _logger = logger;
    }

    public async Task<Result<MessageDto>> Handle(
        SendMessageCommand request, CancellationToken cancellationToken)
    {
        var conv = await _repo.GetByIdAsync(request.ConversationId, cancellationToken);
        if (conv is null)
            return Result.Failure<MessageDto>(new Error("CONVERSATION_NOT_FOUND", "Conversation not found.", ErrorType.NotFound));

        conv.AddMessage(request.Content, MessageRole.User);

        // Build recent conversation history (last N turns, excluding the message just added)
        var recentMessages = conv.Messages
            .SkipLast(1)
            .TakeLast(MaxHistoryTurns * 2)
            .Select(m => new ConversationTurnDto(m.Role.ToString().ToLower(), m.Content))
            .ToList();

        var ragResult = await _mediator.Send(new RagQueryCommand(
            Query: request.Content,
            KnowledgeBaseId: conv.KnowledgeBaseId,
            ConversationId: conv.Id.ToString(),
            History: recentMessages), cancellationToken);

        if (!ragResult.IsSuccess)
            return Result.Failure<MessageDto>(ragResult.Error!);

        var rag = ragResult.Value!;
        var assistantMsg = conv.AddMessage(
            rag.Answer, MessageRole.Assistant,
            rag.PromptTokens, rag.CompletionTokens);

        await _repo.UpdateAsync(conv, cancellationToken);

        // Optionally submit a streaming job to NexusStream for SSE delivery
        await TrySubmitStreamingJobAsync(conv.Id, assistantMsg.Id, rag.Answer, cancellationToken);

        return Result.Success(new MessageDto(
            assistantMsg.Id, conv.Id, "assistant",
            assistantMsg.Content, assistantMsg.PromptTokens,
            assistantMsg.CompletionTokens, assistantMsg.CreatedAt));
    }

    private async Task TrySubmitStreamingJobAsync(
        Guid conversationId, Guid messageId, string answer, CancellationToken ct)
    {
        var streamUrl = _config["NexusStream:BaseUrl"];
        if (string.IsNullOrWhiteSpace(streamUrl)) return;

        try
        {
            using var http = new System.Net.Http.HttpClient();
            var payload = System.Text.Json.JsonSerializer.Serialize(new
            {
                type = "rag_stream",
                payload = new
                {
                    conversationId = conversationId.ToString(),
                    messageId = messageId.ToString(),
                    answer
                }
            });
            using var content = new System.Net.Http.StringContent(
                payload, System.Text.Encoding.UTF8, "application/json");
            await http.PostAsync($"{streamUrl.TrimEnd('/')}/jobs/", content, ct);
        }
        catch (Exception ex)
        {
            // Streaming is best-effort; do not fail the command if NexusStream is unavailable
            _logger.LogWarning(ex, "Failed to submit streaming job to NexusStream for conversation {ConversationId}.", conversationId);
        }
    }
}
