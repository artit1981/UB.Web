using Microsoft.AspNetCore.Components.Forms;
using FileAttachmentEntity = UB.Web.Data.Entities.FileAttachment;

namespace UB.Web.Services.FileAttachment;

public interface IFileAttachmentService
{
    Task<IReadOnlyList<FileAttachmentEntity>> GetByReferenceAsync(
        string refTable,
        long refId,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        string refTable,
        long refId,
        IBrowserFile file,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long fileId,
        CancellationToken cancellationToken = default);

    Task<FileAttachmentEntity?> GetFileAsync(
        long fileId,
        CancellationToken cancellationToken = default);
}