using Bizcord.Messaging.Domain;

namespace Bizcord.Messaging.GraphQL;

public class MessageQueries
{
    public async Task<MessageGraphType?> GetMessage(Guid id, [Service] MessageService messages)
    {
        var message = await messages.GetById(id);
        return message is null ? null : MessageGraphType.From(message);
    }

    /// <summary>Demo-only: returns every in-memory message (lost on restart).</summary>
    public async Task<IEnumerable<MessageGraphType>> GetMessages([Service] MessageService messages)
    {
        var all = await messages.List();
        return all.Select(MessageGraphType.From);
    }
}
