using MessageClient;
using Shared.Contracts.Events;

namespace Bizcord.Messaging.Domain;

/// <summary>Application service shared by REST and GraphQL presentation layers.</summary>
public class MessageService
{
    private readonly IMessageRepository _repository;
    private readonly IMessageClient _messageClient;
    private readonly IChannelDirectory _channels;
    private readonly ILogger<MessageService> _logger;

    public MessageService(
        IMessageRepository repository,
        IMessageClient messageClient,
        IChannelDirectory channels,
        ILogger<MessageService> logger)
    {
        _repository = repository;
        _messageClient = messageClient;
        _channels = channels;
        _logger = logger;
    }

    public Task<Message?> GetById(Guid id) => _repository.GetById(id);

    public Task<IReadOnlyList<Message>> List() => _repository.GetAll();

    public async Task<PostMessageResult> PostAsync(
        Guid channelId,
        Guid authorId,
        string? content,
        CancellationToken cancellationToken)
    {
        Message message;
        try
        {
            message = Message.Create(channelId, authorId, content);
        }
        catch (DomainException ex)
        {
            return new PostMessageInvalid(ex.Message);
        }

        try
        {
            if (!await _channels.ExistsAsync(message.ChannelId, cancellationToken))
                return new PostMessageUnknownChannel($"Channel {message.ChannelId} does not exist.");
        }
        catch (ChannelServiceUnavailableException ex)
        {
            return new PostMessageChannelUnavailable(ex.Message);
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
            return new PostMessageBrokerUnavailable(
                $"Message {message.Id} was saved, but other services were not notified because the message broker could not be reached.");
        }

        return new PostMessageSuccess(message);
    }
}

public abstract record PostMessageResult;
public sealed record PostMessageSuccess(Message Message) : PostMessageResult;
public sealed record PostMessageInvalid(string Detail) : PostMessageResult;
public sealed record PostMessageUnknownChannel(string Detail) : PostMessageResult;
public sealed record PostMessageChannelUnavailable(string Detail) : PostMessageResult;
public sealed record PostMessageBrokerUnavailable(string Detail) : PostMessageResult;
