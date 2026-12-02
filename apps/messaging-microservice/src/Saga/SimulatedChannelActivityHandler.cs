using MessageClient;
using Shared.Contracts.Sagas.FileAttachment;

namespace Bizcord.Messaging.Saga;

public class SimulatedChannelActivityHandler :
    IMessageHandler<BumpChannelActivity>,
    IMessageHandler<RevertChannelActivity>
{
    private readonly IMessageClient _messages;
    private readonly ILogger<SimulatedChannelActivityHandler> _logger;

    public SimulatedChannelActivityHandler(IMessageClient messages, ILogger<SimulatedChannelActivityHandler> logger)
    {
        _messages = messages;
        _logger = logger;
    }

    public async Task Handle(BumpChannelActivity message, CancellationToken cancellationToken)
    {
        if (string.Equals(message.SimulateFailureAt, "channel", StringComparison.OrdinalIgnoreCase))
        {
            await _messages.PublishAsync(new ChannelActivityBumpFailed
            {
                SagaId = message.SagaId,
                Reason = "Simulated channel activity update failure."
            }, cancellationToken);
            return;
        }

        _logger.LogInformation("Simulated channel activity bump for {ChannelId} saga {SagaId}", message.ChannelId, message.SagaId);
        await _messages.PublishAsync(new ChannelActivityBumped { SagaId = message.SagaId }, cancellationToken);
    }

    public Task Handle(RevertChannelActivity message, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Simulated channel activity revert for {ChannelId} saga {SagaId}", message.ChannelId, message.SagaId);
        return Task.CompletedTask;
    }
}
