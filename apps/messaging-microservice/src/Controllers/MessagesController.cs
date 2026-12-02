using Bizcord.Messaging.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Bizcord.Messaging.Controllers;

[ApiController]
[Route("api/messages")]
public class MessagesController : ControllerBase
{
    private readonly MessageService _messages;

    public MessagesController(MessageService messages) => _messages = messages;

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

        var result = await _messages.PostAsync(request.ChannelId, authorId, request.Content, cancellationToken);
        return result switch
        {
            PostMessageSuccess success => CreatedAtAction(nameof(GetMessage), new { id = success.Message.Id }, MessageDto.From(success.Message)),
            PostMessageInvalid invalid => Fail(StatusCodes.Status400BadRequest, "Invalid message", invalid.Detail),
            PostMessageUnknownChannel unknown => Fail(StatusCodes.Status404NotFound, "Unknown channel", unknown.Detail),
            PostMessageChannelUnavailable down => Fail(StatusCodes.Status503ServiceUnavailable, "Channel service unavailable", down.Detail),
            PostMessageBrokerUnavailable broker => Fail(StatusCodes.Status503ServiceUnavailable, "Message broker unavailable", broker.Detail),
            _ => Fail(StatusCodes.Status500InternalServerError, "Unexpected result", "Unhandled post result.")
        };
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<MessageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMessage(Guid id)
    {
        var message = await _messages.GetById(id);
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
