using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexusAI.Modules.KnowledgeBase.Contracts.Commands;
using NexusAI.Modules.KnowledgeBase.Contracts.DTOs;
using NexusAI.Modules.KnowledgeBase.Contracts.Queries;

namespace NexusAI.API.Controllers;

[ApiController]
[Route("api/v1/knowledge-bases")]
[Authorize]
public sealed class KnowledgeBasesController : ControllerBase
{
    private readonly IMediator _mediator;

    public KnowledgeBasesController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<KnowledgeBaseDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var workspaceId = User.FindFirst("workspace_id")?.Value!;
        var result = await _mediator.Send(new GetKnowledgeBasesQuery(workspaceId), cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(KnowledgeBaseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetKnowledgeBaseByIdQuery(id), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : NotFound();
    }

    [HttpPost]
    [ProducesResponseType(typeof(KnowledgeBaseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        [FromBody] CreateKnowledgeBaseCommand command,
        CancellationToken cancellationToken)
    {
        var workspaceId = User.FindFirst("workspace_id")?.Value!;
        var enriched = command with { WorkspaceId = workspaceId };
        var result = await _mediator.Send(enriched, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value)
            : UnprocessableEntity(new { result.Error.Code, result.Error.Description });
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new DeleteKnowledgeBaseCommand(id), cancellationToken);
        return result.IsSuccess ? NoContent() : NotFound();
    }
}
