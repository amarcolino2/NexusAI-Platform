using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Conversation.Contracts.DTOs;

namespace NexusAI.Modules.Conversation.Contracts.Queries;

public sealed record GetConversationsQuery(string UserId) : IRequest<Result<IReadOnlyList<ConversationDto>>>;
public sealed record GetConversationByIdQuery(Guid Id) : IRequest<Result<ConversationDto>>;
