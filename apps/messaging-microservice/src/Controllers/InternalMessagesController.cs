using Bizcord.Messaging.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bizcord.Messaging.Controllers;

/// <summary>
/// East/west surface for other Bizcord services. Requires a JWT with role <c>internal-service</c>.
/// User-facing reads stay on <see cref="MessagesController"/> (and the gateway scopes from week 43).
/// </summary>
[ApiController]
[Route("api/internal/messages")]
[Authorize(Roles = "internal-service")]
public class InternalMessagesController : ControllerBase
{
    private readonly IMessageRepository _repository;

    public InternalMessagesController(IMessageRepository repository) => _repository = repository;

    [HttpGet("{id:guid}")]
    [ProducesResponseType<MessageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMessage(Guid id)
    {
        var message = await _repository.GetById(id);
        return message is null ? NotFound() : Ok(MessageDto.From(message));
    }
}
