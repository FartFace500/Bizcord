namespace Shared.Contracts.Sagas.FileAttachment;

// --- Start ---

public class InitiateFileAttachmentSaga
{
    public Guid SagaId { get; set; } = Guid.NewGuid();
    public Guid ChannelId { get; set; }
    public Guid AuthorId { get; set; }
    public required string Content { get; set; }
    public required string FileName { get; set; }
    public long FileSizeBytes { get; set; }
    /// <summary>Lab hook: <c>file</c>, <c>quota</c>, <c>message</c>, or <c>channel</c>.</summary>
    public string? SimulateFailureAt { get; set; }
}

// --- Commands (orchestrator → simulated services) ---

public class StoreTemporaryFile
{
    public Guid SagaId { get; set; }
    public Guid AuthorId { get; set; }
    public required string FileName { get; set; }
    public long FileSizeBytes { get; set; }
    public string? SimulateFailureAt { get; set; }
}

public class DeleteTemporaryFile
{
    public Guid SagaId { get; set; }
    public Guid TempFileId { get; set; }
}

public class ReserveQuota
{
    public Guid SagaId { get; set; }
    public Guid AuthorId { get; set; }
    public long FileSizeBytes { get; set; }
    public string? SimulateFailureAt { get; set; }
}

public class ReleaseQuota
{
    public Guid SagaId { get; set; }
    public Guid AuthorId { get; set; }
    public long FileSizeBytes { get; set; }
}

public class CreateAttachmentMessage
{
    public Guid SagaId { get; set; }
    public Guid ChannelId { get; set; }
    public Guid AuthorId { get; set; }
    public required string Content { get; set; }
    public Guid TempFileId { get; set; }
    public required string FileName { get; set; }
    public string? SimulateFailureAt { get; set; }
}

public class DeleteAttachmentMessage
{
    public Guid SagaId { get; set; }
    public Guid MessageId { get; set; }
}

public class BumpChannelActivity
{
    public Guid SagaId { get; set; }
    public Guid ChannelId { get; set; }
    public Guid MessageId { get; set; }
    public string? SimulateFailureAt { get; set; }
}

public class RevertChannelActivity
{
    public Guid SagaId { get; set; }
    public Guid ChannelId { get; set; }
    public Guid MessageId { get; set; }
}

// --- Events (simulated services → orchestrator) ---

public class TemporaryFileStored
{
    public Guid SagaId { get; set; }
    public Guid TempFileId { get; set; }
}

public class TemporaryFileStoreFailed
{
    public Guid SagaId { get; set; }
    public required string Reason { get; set; }
}

public class QuotaReserved
{
    public Guid SagaId { get; set; }
}

public class QuotaRejected
{
    public Guid SagaId { get; set; }
    public required string Reason { get; set; }
}

public class AttachmentMessageCreated
{
    public Guid SagaId { get; set; }
    public Guid MessageId { get; set; }
}

public class AttachmentMessageFailed
{
    public Guid SagaId { get; set; }
    public required string Reason { get; set; }
}

public class ChannelActivityBumped
{
    public Guid SagaId { get; set; }
}

public class ChannelActivityBumpFailed
{
    public Guid SagaId { get; set; }
    public required string Reason { get; set; }
}
