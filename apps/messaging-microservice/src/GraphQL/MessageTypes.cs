using Bizcord.Messaging.Domain;

namespace Bizcord.Messaging.GraphQL;

public record MessageGraphType(
    Guid MessageId,
    Guid ChannelId,
    Guid AuthorId,
    string Content,
    DateTime PostedAt)
{
    public static MessageGraphType From(Message message)
        => new(message.Id, message.ChannelId, message.AuthorId, message.Content, message.PostedAt);
}

public record PostMessageInput(Guid ChannelId, Guid? AuthorId, string? Content);
