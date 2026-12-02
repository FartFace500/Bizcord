using Bizcord.Messaging.Domain;

namespace Bizcord.Messaging.Controllers;

/// <param name="AuthorId">
/// Optional when the API gateway forwards <c>X-UserId</c> from the JWT <c>sub</c> claim.
/// Required for direct calls that bypass the gateway.
/// </param>
public record CreateMessageRequest(Guid ChannelId, Guid? AuthorId, string? Content);

public record MessageDto(Guid MessageId, Guid ChannelId, Guid AuthorId, string Content, DateTime PostedAt)
{
    public static MessageDto From(Message message)
        => new(message.Id, message.ChannelId, message.AuthorId, message.Content, message.PostedAt);
}

/// <param name="SimulateFailureAt">Lab only: <c>file</c>, <c>quota</c>, <c>message</c>, or <c>channel</c>.</param>
public record CreateFileAttachmentMessageRequest(
    Guid ChannelId,
    Guid? AuthorId,
    string? Content,
    string? FileName,
    long FileSizeBytes,
    string? SimulateFailureAt = null);

public record FileAttachmentSagaAcceptedDto(Guid SagaId);

public record FileAttachmentSagaStatusDto(
    Guid SagaId,
    bool FileStored,
    bool QuotaReserved,
    bool MessageCreated,
    bool ChannelUpdated,
    bool IsCompleted,
    bool IsFailed,
    string? FailureReason,
    Guid? MessageId,
    Guid? TempFileId,
    DateTime StartedAt,
    DateTime? CompletedAt)
{
    public static FileAttachmentSagaStatusDto From(FileAttachmentSagaState state) => new(
        state.SagaId,
        state.FileStored,
        state.QuotaReserved,
        state.MessageCreated,
        state.ChannelUpdated,
        state.IsCompleted,
        state.IsFailed,
        state.FailureReason,
        state.MessageId,
        state.TempFileId,
        state.StartedAt,
        state.CompletedAt);
}
