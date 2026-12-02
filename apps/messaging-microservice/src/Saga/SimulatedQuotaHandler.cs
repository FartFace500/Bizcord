using MessageClient;
using Shared.Contracts.Sagas.FileAttachment;

namespace Bizcord.Messaging.Saga;

public class SimulatedQuotaHandler :
    IMessageHandler<ReserveQuota>,
    IMessageHandler<ReleaseQuota>
{
    private readonly IMessageClient _messages;
    private readonly ILogger<SimulatedQuotaHandler> _logger;

    public SimulatedQuotaHandler(IMessageClient messages, ILogger<SimulatedQuotaHandler> logger)
    {
        _messages = messages;
        _logger = logger;
    }

    public async Task Handle(ReserveQuota message, CancellationToken cancellationToken)
    {
        if (string.Equals(message.SimulateFailureAt, "quota", StringComparison.OrdinalIgnoreCase)
            || message.FileSizeBytes > 5_000_000)
        {
            await _messages.PublishAsync(new QuotaRejected
            {
                SagaId = message.SagaId,
                Reason = "Storage quota exceeded (simulated)."
            }, cancellationToken);
            return;
        }

        _logger.LogInformation("Simulated quota reserve {Bytes} for saga {SagaId}", message.FileSizeBytes, message.SagaId);
        await _messages.PublishAsync(new QuotaReserved { SagaId = message.SagaId }, cancellationToken);
    }

    public Task Handle(ReleaseQuota message, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Simulated quota release {Bytes} for saga {SagaId}", message.FileSizeBytes, message.SagaId);
        return Task.CompletedTask;
    }
}
