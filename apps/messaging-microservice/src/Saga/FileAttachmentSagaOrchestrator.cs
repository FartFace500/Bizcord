using Bizcord.Messaging.Domain;
using MessageClient;
using Shared.Contracts.Sagas.FileAttachment;

namespace Bizcord.Messaging.Saga;

/// <summary>
/// Orchestrates the file-attachment saga: temp file → quota → message → channel activity,
/// with compensating commands when a later step fails.
/// </summary>
public class FileAttachmentSagaOrchestrator :
    IMessageHandler<InitiateFileAttachmentSaga>,
    IMessageHandler<TemporaryFileStored>,
    IMessageHandler<TemporaryFileStoreFailed>,
    IMessageHandler<QuotaReserved>,
    IMessageHandler<QuotaRejected>,
    IMessageHandler<AttachmentMessageCreated>,
    IMessageHandler<AttachmentMessageFailed>,
    IMessageHandler<ChannelActivityBumped>,
    IMessageHandler<ChannelActivityBumpFailed>
{
    private readonly IMessageClient _messages;
    private readonly IFileAttachmentSagaStateRepository _sagas;
    private readonly ILogger<FileAttachmentSagaOrchestrator> _logger;

    public FileAttachmentSagaOrchestrator(
        IMessageClient messages,
        IFileAttachmentSagaStateRepository sagas,
        ILogger<FileAttachmentSagaOrchestrator> logger)
    {
        _messages = messages;
        _sagas = sagas;
        _logger = logger;
    }

    public async Task Handle(InitiateFileAttachmentSaga message, CancellationToken cancellationToken)
    {
        var state = new FileAttachmentSagaState
        {
            SagaId = message.SagaId,
            ChannelId = message.ChannelId,
            AuthorId = message.AuthorId,
            Content = message.Content,
            FileName = message.FileName,
            FileSizeBytes = message.FileSizeBytes,
            SimulateFailureAt = message.SimulateFailureAt
        };
        await _sagas.Save(state);

        await _messages.PublishAsync(new StoreTemporaryFile
        {
            SagaId = message.SagaId,
            AuthorId = message.AuthorId,
            FileName = message.FileName,
            FileSizeBytes = message.FileSizeBytes,
            SimulateFailureAt = message.SimulateFailureAt
        }, cancellationToken);
    }

    public async Task Handle(TemporaryFileStored message, CancellationToken cancellationToken)
    {
        var state = await RequireState(message.SagaId);
        if (state is null || state.IsFailed || state.IsCompleted) return;

        state.FileStored = true;
        state.TempFileId = message.TempFileId;
        await _sagas.Save(state);

        await _messages.PublishAsync(new ReserveQuota
        {
            SagaId = state.SagaId,
            AuthorId = state.AuthorId,
            FileSizeBytes = state.FileSizeBytes,
            SimulateFailureAt = state.SimulateFailureAt
        }, cancellationToken);
    }

    public async Task Handle(TemporaryFileStoreFailed message, CancellationToken cancellationToken)
    {
        var state = await RequireState(message.SagaId);
        if (state is null || state.IsFailed || state.IsCompleted) return;

        state.IsFailed = true;
        state.FailureReason = message.Reason;
        state.CompletedAt = DateTime.UtcNow;
        await _sagas.Save(state);
        _logger.LogWarning("Saga {SagaId} failed at file store: {Reason}", state.SagaId, message.Reason);
    }

    public async Task Handle(QuotaReserved message, CancellationToken cancellationToken)
    {
        var state = await RequireState(message.SagaId);
        if (state is null || state.IsFailed || state.IsCompleted || state.TempFileId is null) return;

        state.QuotaReserved = true;
        await _sagas.Save(state);

        await _messages.PublishAsync(new CreateAttachmentMessage
        {
            SagaId = state.SagaId,
            ChannelId = state.ChannelId,
            AuthorId = state.AuthorId,
            Content = state.Content,
            TempFileId = state.TempFileId.Value,
            FileName = state.FileName,
            SimulateFailureAt = state.SimulateFailureAt
        }, cancellationToken);
    }

    public async Task Handle(QuotaRejected message, CancellationToken cancellationToken)
    {
        var state = await RequireState(message.SagaId);
        if (state is null || state.IsFailed || state.IsCompleted) return;

        state.IsFailed = true;
        state.FailureReason = message.Reason;
        state.CompletedAt = DateTime.UtcNow;
        await _sagas.Save(state);

        if (state.TempFileId is not null)
        {
            await _messages.PublishAsync(new DeleteTemporaryFile
            {
                SagaId = state.SagaId,
                TempFileId = state.TempFileId.Value
            }, cancellationToken);
        }

        _logger.LogWarning("Saga {SagaId} failed at quota; compensating file store", state.SagaId);
    }

    public async Task Handle(AttachmentMessageCreated message, CancellationToken cancellationToken)
    {
        var state = await RequireState(message.SagaId);
        if (state is null || state.IsFailed || state.IsCompleted) return;

        state.MessageCreated = true;
        state.MessageId = message.MessageId;
        await _sagas.Save(state);

        await _messages.PublishAsync(new BumpChannelActivity
        {
            SagaId = state.SagaId,
            ChannelId = state.ChannelId,
            MessageId = message.MessageId,
            SimulateFailureAt = state.SimulateFailureAt
        }, cancellationToken);
    }

    public async Task Handle(AttachmentMessageFailed message, CancellationToken cancellationToken)
    {
        var state = await RequireState(message.SagaId);
        if (state is null || state.IsFailed || state.IsCompleted) return;

        state.IsFailed = true;
        state.FailureReason = message.Reason;
        state.CompletedAt = DateTime.UtcNow;
        await _sagas.Save(state);

        await CompensateThroughQuotaAndFile(state, cancellationToken);
        _logger.LogWarning("Saga {SagaId} failed at message create; compensating earlier steps", state.SagaId);
    }

    public async Task Handle(ChannelActivityBumped message, CancellationToken cancellationToken)
    {
        var state = await RequireState(message.SagaId);
        if (state is null || state.IsFailed || state.IsCompleted) return;

        state.ChannelUpdated = true;
        state.IsCompleted = true;
        state.CompletedAt = DateTime.UtcNow;
        await _sagas.Save(state);
        _logger.LogInformation("Saga {SagaId} completed", state.SagaId);
    }

    public async Task Handle(ChannelActivityBumpFailed message, CancellationToken cancellationToken)
    {
        var state = await RequireState(message.SagaId);
        if (state is null || state.IsFailed || state.IsCompleted) return;

        state.IsFailed = true;
        state.FailureReason = message.Reason;
        state.CompletedAt = DateTime.UtcNow;
        await _sagas.Save(state);

        if (state.MessageId is not null)
        {
            await _messages.PublishAsync(new DeleteAttachmentMessage
            {
                SagaId = state.SagaId,
                MessageId = state.MessageId.Value
            }, cancellationToken);
            // Note: if a MessagePostedEvent had been published, it could not be unsent.
            // This lab keeps saga events separate, so compensation is delete-only.
        }

        await CompensateThroughQuotaAndFile(state, cancellationToken);
        _logger.LogWarning(
            "Saga {SagaId} failed at channel bump; message deleted if present. Consumers that already saw the message cannot be fully undone.",
            state.SagaId);
    }

    private async Task CompensateThroughQuotaAndFile(FileAttachmentSagaState state, CancellationToken cancellationToken)
    {
        if (state.QuotaReserved)
        {
            await _messages.PublishAsync(new ReleaseQuota
            {
                SagaId = state.SagaId,
                AuthorId = state.AuthorId,
                FileSizeBytes = state.FileSizeBytes
            }, cancellationToken);
        }

        if (state.TempFileId is not null)
        {
            await _messages.PublishAsync(new DeleteTemporaryFile
            {
                SagaId = state.SagaId,
                TempFileId = state.TempFileId.Value
            }, cancellationToken);
        }
    }

    private Task<FileAttachmentSagaState?> RequireState(Guid sagaId) => _sagas.GetById(sagaId);
}
