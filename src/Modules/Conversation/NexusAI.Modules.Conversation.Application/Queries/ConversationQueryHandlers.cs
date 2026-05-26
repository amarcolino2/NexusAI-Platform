using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Conversation.Contracts.DTOs;
using NexusAI.Modules.Conversation.Contracts.Queries;
using NexusAI.Modules.Conversation.Domain.Repositories;

namespace NexusAI.Modules.Conversation.Application.Queries;

public sealed class GetConversationsQueryHandler
    : IRequestHandler<GetConversationsQuery, Result<IReadOnlyList<ConversationDto>>>
{
    private readonly IConversationRepository _repo;

    public GetConversationsQueryHandler(IConversationRepository repo) => _repo = repo;

    public async Task<Result<IReadOnlyList<ConversationDto>>> Handle(
        GetConversationsQuery request, CancellationToken cancellationToken)
    {
        var items = await _repo.GetByUserAsync(request.UserId, cancellationToken);
        var dtos = items.Select(c => new ConversationDto(
            c.Id, c.Title, c.KnowledgeBaseId, c.UserId,
            c.Messages.Count, c.CreatedAt, c.LastMessageAt)).ToList();
        return Result.Success<IReadOnlyList<ConversationDto>>(dtos);
    }
}

public sealed class GetConversationByIdQueryHandler
    : IRequestHandler<GetConversationByIdQuery, Result<ConversationDto>>
{
    private readonly IConversationRepository _repo;

    public GetConversationByIdQueryHandler(IConversationRepository repo) => _repo = repo;

    public async Task<Result<ConversationDto>> Handle(
        GetConversationByIdQuery request, CancellationToken cancellationToken)
    {
        var conv = await _repo.GetByIdAsync(request.Id, cancellationToken);
        if (conv is null)
            return Result.Failure<ConversationDto>(new Error("CONVERSATION_NOT_FOUND", "Conversation not found.", ErrorType.NotFound));

        return Result.Success(new ConversationDto(
            conv.Id, conv.Title, conv.KnowledgeBaseId, conv.UserId,
            conv.Messages.Count, conv.CreatedAt, conv.LastMessageAt));
    }
}
