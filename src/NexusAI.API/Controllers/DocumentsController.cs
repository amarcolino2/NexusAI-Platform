using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexusAI.Modules.KnowledgeBase.Contracts.Commands;
using NexusAI.Modules.KnowledgeBase.Contracts.DTOs;
using NexusAI.Modules.KnowledgeBase.Contracts.Queries;

namespace NexusAI.API.Controllers;

[ApiController]
[Route("api/v1/knowledge-bases/{knowledgeBaseId:guid}/documents")]
[Authorize]
public sealed class DocumentsController : ControllerBase
{
    private readonly IMediator _mediator;

    public DocumentsController(IMediator mediator) => _mediator = mediator;

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DocumentDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(Guid knowledgeBaseId, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetDocumentsQuery(knowledgeBaseId), cancellationToken);
        return Ok(result.Value);
    }

    [HttpPost]
    [ProducesResponseType(typeof(DocumentDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Upload(
        Guid knowledgeBaseId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        var command = new UploadDocumentCommand(
            KnowledgeBaseId: knowledgeBaseId,
            FileName: file.FileName,
            ContentType: file.ContentType,
            Content: stream);

        var result = await _mediator.Send(command, cancellationToken);
        return result.IsSuccess
            ? AcceptedAtAction(nameof(GetById), new { knowledgeBaseId, id = result.Value!.Id }, result.Value)
            : UnprocessableEntity(new { result.Error.Code, result.Error.Description });
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(DocumentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid knowledgeBaseId, Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetDocumentByIdQuery(id), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : NotFound();
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid knowledgeBaseId, Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new DeleteDocumentCommand(id), cancellationToken);
        return result.IsSuccess ? NoContent() : NotFound();
    }
}
