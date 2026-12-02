namespace Bizcord.Messaging.Domain;

public interface IFileAttachmentSagaStateRepository
{
    Task<FileAttachmentSagaState?> GetById(Guid sagaId);
    Task Save(FileAttachmentSagaState state);
}
