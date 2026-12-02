using Bizcord.Messaging.Domain;
using MessageClient;
using Shared.Contracts.Sagas.FileAttachment;

namespace Bizcord.Messaging.Saga;

/// <summary>Real Messaging step inside the saga: persist an attachment message (saga events only, not MessagePostedEvent).</summary>
public class SimulatedMessagingStepHandler :
    IMessageHandler<CreateAttachmentMessage>,
    IMessageHandler<DeleteAttachmentMessage>
{
    private readonly IMessageRepository _repository;
    private readonly IMessageClient _messages;
    private readonly ILogger<SimulatedMessagingStepHandler> _logger;

    public SimulatedMessagingStepHandler(
        IMessageRepository repository,
        IMessageClient messages,
        ILogger<SimulatedMessagingStepHandler> logger)
    {
        _repository = repository;
        _messages = messages;
        _logger = logger;
    }

    public async Task Handle(CreateAttachmentMessage message, CancellationToken cancellationToken)
    {
        if (string.Equals(message.SimulateFailureAt, "message", StringComparison.OrdinalIgnoreCase))
        {
            await _messages.PublishAsync(new AttachmentMessageFailed
            {
                SagaId = message.SagaId,
                Reason = "Simulated message persist failure."
            }, cancellationToken);
            return;
        }

        try
        {
            var body = $"{message.Content}\n[attachment:{message.FileName}:{message.TempFileId}]";
            var saved = Message.Create(message.ChannelId, message.AuthorId, body);
            await _repository.Save(saved);

            await _messages.PublishAsync(new AttachmentMessageCreated
            {
                SagaId = message.SagaId,
                MessageId = saved.Id
            }, cancellationToken);
        }
        catch (DomainException ex)
        {
            await _messages.PublishAsync(new AttachmentMessageFailed
            {
                SagaId = message.SagaId,
                Reason = ex.Message
            }, cancellationToken);
        }
    }

    public async Task Handle(DeleteAttachmentMessage message, CancellationToken cancellationToken)
    {
        var deleted = await _repository.Delete(message.MessageId);
        _logger.LogInformation(
            "Compensating delete of message {MessageId} for saga {SagaId}: {Deleted}",
            message.MessageId, message.SagaId, deleted);
    }
}
