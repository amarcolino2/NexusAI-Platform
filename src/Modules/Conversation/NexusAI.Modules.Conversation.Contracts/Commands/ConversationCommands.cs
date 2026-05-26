using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Conversation.Contracts.DTOs;

namespace NexusAI.Modules.Conversation.Contracts.Commands;

public sealed record CreateConversationCommand(
    string Title,
    Guid KnowledgeBaseId,
    string UserId = "") : IRequest<Result<ConversationDto>>;

public sealed record SendMessageCommand(
    string Content,
    Guid ConversationId = default,
    string UserId = "") : IRequest<Result<MessageDto>>;

public sealed record DeleteConversationCommand(
    Guid Id) : IRequest<Result>;
