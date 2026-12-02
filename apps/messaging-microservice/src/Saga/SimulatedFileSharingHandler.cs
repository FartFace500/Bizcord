using MessageClient;
using Shared.Contracts.Sagas.FileAttachment;

namespace Bizcord.Messaging.Saga;

public class SimulatedFileSharingHandler :
    IMessageHandler<StoreTemporaryFile>,
    IMessageHandler<DeleteTemporaryFile>
{
    private readonly IMessageClient _messages;
    private readonly ILogger<SimulatedFileSharingHandler> _logger;

    public SimulatedFileSharingHandler(IMessageClient messages, ILogger<SimulatedFileSharingHandler> logger)
    {
        _messages = messages;
        _logger = logger;
    }

    public async Task Handle(StoreTemporaryFile message, CancellationToken cancellationToken)
    {
        if (string.Equals(message.SimulateFailureAt, "file", StringComparison.OrdinalIgnoreCase))
        {
            await _messages.PublishAsync(new TemporaryFileStoreFailed
            {
                SagaId = message.SagaId,
                Reason = "Simulated file store failure."
            }, cancellationToken);
            return;
        }

        var tempFileId = Guid.NewGuid();
        _logger.LogInformation("Simulated file store {TempFileId} for saga {SagaId}", tempFileId, message.SagaId);
        await _messages.PublishAsync(new TemporaryFileStored
        {
            SagaId = message.SagaId,
            TempFileId = tempFileId
        }, cancellationToken);
    }

    public Task Handle(DeleteTemporaryFile message, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Simulated delete of temp file {TempFileId} for saga {SagaId}", message.TempFileId, message.SagaId);
        return Task.CompletedTask;
    }
}
