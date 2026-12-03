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

    public async Task<Message?> GetById(Guid id)
    {
        var message = await _repository.GetById(id);
        _logger.LogInformation("Get message {MessageId}: {Outcome}", id, message is null ? "not found" : "ok");
        return message;
    }

    public async Task<IReadOnlyList<Message>> List()
    {
        var messages = await _repository.GetAll();
        _logger.LogInformation("List messages: returned {Count}", messages.Count);
        return messages;
    }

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
            _logger.LogInformation("Post message rejected: {Detail}", ex.Message);
            return new PostMessageInvalid(ex.Message);
        }

        try
        {
            if (!await _channels.ExistsAsync(message.ChannelId, cancellationToken))
            {
                _logger.LogInformation("Post message rejected: unknown channel {ChannelId}", message.ChannelId);
                return new PostMessageUnknownChannel($"Channel {message.ChannelId} does not exist.");
            }
        }
        catch (ChannelServiceUnavailableException ex)
        {
            _logger.LogWarning(ex, "Post message failed: channel service unavailable for {ChannelId}", message.ChannelId);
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

        _logger.LogInformation(
            "Posted message {MessageId} to channel {ChannelId} by author {AuthorId}",
            message.Id,
            message.ChannelId,
            message.AuthorId);
        return new PostMessageSuccess(message);
    }
}

public abstract record PostMessageResult;
public sealed record PostMessageSuccess(Message Message) : PostMessageResult;
public sealed record PostMessageInvalid(string Detail) : PostMessageResult;
public sealed record PostMessageUnknownChannel(string Detail) : PostMessageResult;
public sealed record PostMessageChannelUnavailable(string Detail) : PostMessageResult;
public sealed record PostMessageBrokerUnavailable(string Detail) : PostMessageResult;
