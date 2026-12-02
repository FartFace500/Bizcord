namespace Bizcord.Messaging.Domain;

public class FileAttachmentSagaState
{
    public Guid SagaId { get; set; }
    public Guid ChannelId { get; set; }
    public Guid AuthorId { get; set; }
    public required string Content { get; set; }
    public required string FileName { get; set; }
    public long FileSizeBytes { get; set; }
    public string? SimulateFailureAt { get; set; }

    public Guid? TempFileId { get; set; }
    public Guid? MessageId { get; set; }

    public bool FileStored { get; set; }
    public bool QuotaReserved { get; set; }
    public bool MessageCreated { get; set; }
    public bool ChannelUpdated { get; set; }

    public bool IsCompleted { get; set; }
    public bool IsFailed { get; set; }
    public string? FailureReason { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
}
