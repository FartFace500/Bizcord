using Bizcord.Messaging.Domain;

namespace Bizcord.Messaging.Controllers;

/// <param name="AuthorId">
/// Optional when the API gateway forwards <c>X-UserId</c> from the JWT <c>sub</c> claim.
/// Required for direct calls that bypass the gateway.
/// </param>
public record CreateMessageRequest(Guid ChannelId, Guid? AuthorId, string? Content);

public record MessageDto(Guid MessageId, Guid ChannelId, Guid AuthorId, string Content, DateTime PostedAt)
{
    public static MessageDto From(Message message)
        => new(message.Id, message.ChannelId, message.AuthorId, message.Content, message.PostedAt);
}
