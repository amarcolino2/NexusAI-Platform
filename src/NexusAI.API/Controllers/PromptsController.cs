using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexusAI.Modules.PromptManagement.Contracts.Commands;
using NexusAI.Modules.PromptManagement.Contracts.DTOs;
using NexusAI.Modules.PromptManagement.Contracts.Queries;

namespace NexusAI.API.Controllers;

[ApiController]
[Route("api/v1/prompts")]
[Authorize]
public sealed class PromptsController : ControllerBase
{
    private readonly IMediator _mediator;

    public PromptsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PromptTemplateDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var workspaceId = User.FindFirst("workspace_id")?.Value!;
        var result = await _mediator.Send(new GetPromptTemplatesQuery(workspaceId), cancellationToken);
        return Ok(result.Value);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(PromptTemplateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetPromptTemplateByIdQuery(id), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : NotFound();
    }

    [HttpPost]
    [ProducesResponseType(typeof(PromptTemplateDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        [FromBody] CreatePromptTemplateCommand command,
        CancellationToken cancellationToken)
    {
        var workspaceId = User.FindFirst("workspace_id")?.Value!;
        var enriched = command with { WorkspaceId = workspaceId };
        var result = await _mediator.Send(enriched, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value)
            : UnprocessableEntity(new { result.Error.Code, result.Error.Description });
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(PromptTemplateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdatePromptTemplateCommand command,
        CancellationToken cancellationToken)
    {
        var enriched = command with { Id = id };
        var result = await _mediator.Send(enriched, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : NotFound();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new DeletePromptTemplateCommand(id), cancellationToken);
        return result.IsSuccess ? NoContent() : NotFound();
    }
}
