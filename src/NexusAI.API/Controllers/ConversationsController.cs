using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexusAI.Modules.Conversation.Contracts.Commands;
using NexusAI.Modules.Conversation.Contracts.DTOs;
using NexusAI.Modules.Conversation.Contracts.Queries;

namespace NexusAI.API.Controllers;

[ApiController]
[Route("api/v1/conversations")]
[Authorize]
public sealed class ConversationsController : ControllerBase
{
    private readonly IMediator _mediator;

    public ConversationsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ConversationDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value!;
        var result = await _mediator.Send(new GetConversationsQuery(userId), cancellationToken);
        return Ok(result.Value);
    }

    [HttpPost]
    [ProducesResponseType(typeof(ConversationDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromBody] CreateConversationCommand command,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value!;
        var enriched = command with { UserId = userId };
        var result = await _mediator.Send(enriched, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value)
            : UnprocessableEntity(new { result.Error.Code, result.Error.Description });
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ConversationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetConversationByIdQuery(id), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : NotFound();
    }

    /// <summary>Send a message — streams SSE tokens via NexusStream service or returns a complete response.</summary>
    [HttpPost("{id:guid}/messages")]
    [ProducesResponseType(typeof(MessageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SendMessage(
        Guid id,
        [FromBody] SendMessageCommand command,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value!;
        var enriched = command with { ConversationId = id, UserId = userId };
        var result = await _mediator.Send(enriched, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : UnprocessableEntity(new { result.Error.Code, result.Error.Description });
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new DeleteConversationCommand(id), cancellationToken);
        return result.IsSuccess ? NoContent() : NotFound();
    }
}
