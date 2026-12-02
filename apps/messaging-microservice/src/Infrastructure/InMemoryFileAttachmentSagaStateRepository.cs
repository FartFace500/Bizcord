using System.Collections.Concurrent;
using Bizcord.Messaging.Domain;

namespace Bizcord.Messaging.Infrastructure;

public class InMemoryFileAttachmentSagaStateRepository : IFileAttachmentSagaStateRepository
{
    private readonly ConcurrentDictionary<Guid, FileAttachmentSagaState> _states = new();

    public Task<FileAttachmentSagaState?> GetById(Guid sagaId)
        => Task.FromResult(_states.TryGetValue(sagaId, out var state) ? Clone(state) : null);

    public Task Save(FileAttachmentSagaState state)
    {
        _states[state.SagaId] = Clone(state);
        return Task.CompletedTask;
    }

    private static FileAttachmentSagaState Clone(FileAttachmentSagaState state) => new()
    {
        SagaId = state.SagaId,
        ChannelId = state.ChannelId,
        AuthorId = state.AuthorId,
        Content = state.Content,
        FileName = state.FileName,
        FileSizeBytes = state.FileSizeBytes,
        SimulateFailureAt = state.SimulateFailureAt,
        TempFileId = state.TempFileId,
        MessageId = state.MessageId,
        FileStored = state.FileStored,
        QuotaReserved = state.QuotaReserved,
        MessageCreated = state.MessageCreated,
        ChannelUpdated = state.ChannelUpdated,
        IsCompleted = state.IsCompleted,
        IsFailed = state.IsFailed,
        FailureReason = state.FailureReason,
        StartedAt = state.StartedAt,
        CompletedAt = state.CompletedAt
    };
}
