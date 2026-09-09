using NoteEntity = UB.Web.Data.Entities.Note;

namespace UB.Web.Services.Note;

public interface INoteService
{
    Task<IReadOnlyList<NoteEntity>> GetByReferenceAsync(
        string refTable,
        long refId,
        CancellationToken cancellationToken = default);

    Task SaveAsync(
        string refTable,
        long refId,
        IReadOnlyList<NoteEntity> notes,
        CancellationToken cancellationToken = default);
}
