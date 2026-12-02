using Bizcord.Messaging.Domain;

namespace Bizcord.Messaging.GraphQL;

public class MessageMutations
{
    public async Task<MessageGraphType> PostMessage(
        PostMessageInput input,
        [Service] MessageService messages,
        CancellationToken cancellationToken)
    {
        if (input.AuthorId is null || input.AuthorId == Guid.Empty)
            throw new GraphQLException("authorId is required for GraphQL posts (use a GUID).");

        var result = await messages.PostAsync(input.ChannelId, input.AuthorId.Value, input.Content, cancellationToken);
        return result switch
        {
            PostMessageSuccess success => MessageGraphType.From(success.Message),
            PostMessageInvalid invalid => throw new GraphQLException(invalid.Detail),
            PostMessageUnknownChannel unknown => throw new GraphQLException(unknown.Detail),
            PostMessageChannelUnavailable down => throw new GraphQLException(down.Detail),
            PostMessageBrokerUnavailable broker => throw new GraphQLException(broker.Detail),
            _ => throw new GraphQLException("Unhandled post result.")
        };
    }
}
