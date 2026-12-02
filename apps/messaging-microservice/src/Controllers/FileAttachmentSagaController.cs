using Bizcord.Messaging.Domain;
using MessageClient;
using Microsoft.AspNetCore.Mvc;
using Shared.Contracts.Sagas.FileAttachment;

namespace Bizcord.Messaging.Controllers;

[ApiController]
[Route("api/messages")]
public class FileAttachmentSagaController : ControllerBase
{
    private readonly IMessageClient _messageClient;
    private readonly IFileAttachmentSagaStateRepository _sagas;

    public FileAttachmentSagaController(IMessageClient messageClient, IFileAttachmentSagaStateRepository sagas)
    {
        _messageClient = messageClient;
        _sagas = sagas;
    }

    /// <summary>
    /// Starts the file-attachment saga (temp file → quota → message → channel activity).
    /// Returns 202 with the saga id; poll <see cref="GetSaga"/> for the outcome.
    /// </summary>
    [HttpPost("with-attachment")]
    [ProducesResponseType<FileAttachmentSagaAcceptedDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> StartWithAttachment(
        CreateFileAttachmentMessageRequest request,
        CancellationToken cancellationToken,
        [FromHeader(Name = "X-UserId")] string? userId = null)
    {
        if (!MessagesController.TryResolveAuthorId(userId, request.AuthorId, out var authorId, out var authorError))
            return BadRequest(new ProblemDetails { Status = 400, Title = "Invalid request", Detail = authorError });

        if (request.ChannelId == Guid.Empty)
            return BadRequest(new ProblemDetails { Status = 400, Title = "Invalid request", Detail = "channelId is required." });
        if (string.IsNullOrWhiteSpace(request.Content))
            return BadRequest(new ProblemDetails { Status = 400, Title = "Invalid request", Detail = "content is required." });
        if (string.IsNullOrWhiteSpace(request.FileName))
            return BadRequest(new ProblemDetails { Status = 400, Title = "Invalid request", Detail = "fileName is required." });
        if (request.FileSizeBytes <= 0)
            return BadRequest(new ProblemDetails { Status = 400, Title = "Invalid request", Detail = "fileSizeBytes must be positive." });

        var sagaId = Guid.NewGuid();
        await _messageClient.PublishAsync(new InitiateFileAttachmentSaga
        {
            SagaId = sagaId,
            ChannelId = request.ChannelId,
            AuthorId = authorId,
            Content = request.Content!,
            FileName = request.FileName!,
            FileSizeBytes = request.FileSizeBytes,
            SimulateFailureAt = request.SimulateFailureAt
        }, cancellationToken);

        var dto = new FileAttachmentSagaAcceptedDto(sagaId);
        return AcceptedAtAction(nameof(GetSaga), new { sagaId }, dto);
    }

    [HttpGet("~/api/sagas/file-attachment/{sagaId:guid}")]
    [ProducesResponseType<FileAttachmentSagaStatusDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSaga(Guid sagaId)
    {
        var state = await _sagas.GetById(sagaId);
        return state is null ? NotFound() : Ok(FileAttachmentSagaStatusDto.From(state));
    }
}
