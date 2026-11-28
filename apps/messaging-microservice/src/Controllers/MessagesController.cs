using Bizcord.Messaging.Domain;
using MessageClient;
using Microsoft.AspNetCore.Mvc;
using Shared.Contracts.Events;

namespace Bizcord.Messaging.Controllers;

[ApiController]
[Route("api/messages")]
public class MessagesController : ControllerBase
{
    private readonly IMessageRepository _repository;
    private readonly IMessageClient _messageClient;
    private readonly IChannelDirectory _channels;
    private readonly ILogger<MessagesController> _logger;

    public MessagesController(IMessageRepository repository, IMessageClient messageClient, IChannelDirectory channels, ILogger<MessagesController> logger)
    {
        _logger = logger;
        _repository = repository;
        _messageClient = messageClient;
        _channels = channels;
    }

    [HttpPost]
    [ProducesResponseType<MessageDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> PostMessage(
        CreateMessageRequest request,
        CancellationToken cancellationToken,
        [FromHeader(Name = "X-UserId")] string? userId = null)
    {
        if (!TryResolveAuthorId(userId, request.AuthorId, out var authorId, out var authorError))
            return Fail(StatusCodes.Status400BadRequest, "Invalid message", authorError);

        Message message;
        try
        {
            message = Message.Create(request.ChannelId, authorId, request.Content);
        }
        catch (DomainException ex)
        {
            return Fail(StatusCodes.Status400BadRequest, "Invalid message", ex.Message);
        }

        try
        {
            if (!await _channels.ExistsAsync(message.ChannelId, cancellationToken))
                return Fail(StatusCodes.Status404NotFound, "Unknown channel", $"Channel {message.ChannelId} does not exist.");
        }
        catch (ChannelServiceUnavailableException ex)
        {
            return Fail(StatusCodes.Status503ServiceUnavailable, "Channel service unavailable", ex.Message);
        }

        await _repository.Save(message);

        try
        {
            await _messageClient.PublishAsync(new MessagePostedEvent
            {
                MessageId = message.Id,
                ChannelId = message.ChannelId,
                AuthorId = message.AuthorId,
                Content = message.Content,
                PostedAt = message.PostedAt
            }, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "Message {MessageId} was saved but MessagePostedEvent could not be published", message.Id);
            return Fail(StatusCodes.Status503ServiceUnavailable, "Message broker unavailable",
                $"Message {message.Id} was saved, but other services were not notified because the message broker could not be reached.");
        }

        return CreatedAtAction(nameof(GetMessage), new { id = message.Id }, MessageDto.From(message));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<MessageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMessage(Guid id)
    {
        var message = await _repository.GetById(id);
        return message is null ? NotFound() : Ok(MessageDto.From(message));
    }

    /// <summary>
    /// Prefer the gateway-forwarded X-UserId claim over a client-supplied author id.
    /// Direct calls without the header still use the body field (local/dev and tests).
    /// </summary>
    internal static bool TryResolveAuthorId(string? headerUserId, Guid? bodyAuthorId, out Guid authorId, out string error)
    {
        if (!string.IsNullOrWhiteSpace(headerUserId))
        {
            if (!Guid.TryParse(headerUserId, out authorId) || authorId == Guid.Empty)
            {
                error = "X-UserId must be a non-empty GUID (JWT sub claim).";
                return false;
            }

            error = string.Empty;
            return true;
        }

        if (bodyAuthorId is null || bodyAuthorId == Guid.Empty)
        {
            authorId = Guid.Empty;
            error = "An author id is required (body authorId, or X-UserId from the API gateway).";
            return false;
        }

        authorId = bodyAuthorId.Value;
        error = string.Empty;
        return true;
    }

    private ObjectResult Fail(int status, string title, string detail)
        => StatusCode(status, new ProblemDetails { Status = status, Title = title, Detail = detail });
}
