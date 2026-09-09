using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using NoteEntity = UB.Web.Data.Entities.Note;

namespace UB.Web.Services.Note;

public sealed class NoteService : INoteService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public NoteService(
        IDbContextFactory<UBDbContext> dbFactory,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<IReadOnlyList<NoteEntity>> GetByReferenceAsync(
        string refTable,
        long refId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await (
            from note in db.Notes.AsNoTracking()
            join user in db.AdminUsers.AsNoTracking()
                on note.CreateBy equals (long?)user.UserId into users
            from user in users.DefaultIfEmpty()
            where note.RefTable == refTable && note.RefId == refId
            orderby note.Seq, note.NoteId
            select new NoteEntity
            {
                NoteId = note.NoteId,
                RefId = note.RefId,
                RefTable = note.RefTable,
                Description = note.Description,
                CreateBy = note.CreateBy,
                CreateTime = note.CreateTime,
                Seq = note.Seq,
                CreateByName = user != null ? user.UserName : null
            })
            .ToListAsync(cancellationToken);
    }

    public async Task SaveAsync(
        string refTable,
        long refId,
        IReadOnlyList<NoteEntity> notes,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refTable))
            throw new ArgumentException("กรุณาระบุ RefTable", nameof(refTable));

        if (refId <= 0)
            throw new ArgumentException("RefID ไม่ถูกต้อง", nameof(refId));

        var currentUserId = await GetCurrentUserIdAsync();
        var now = DateTime.Now;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var existing = await db.Notes
                .Where(x => x.RefTable == refTable && x.RefId == refId)
                .ToListAsync(cancellationToken);

            var incomingIds = notes
                .Where(x => x.NoteId > 0)
                .Select(x => x.NoteId)
                .ToHashSet();

            // Same behavior as ucNote/NoteDAO: rows marked for deletion are removed.
            foreach (var row in existing.Where(x => !incomingIds.Contains(x.NoteId)))
                db.Notes.Remove(row);

            var seq = 1;

            foreach (var note in notes)
            {
                var description = note.Description?.Trim();
                if (string.IsNullOrWhiteSpace(description))
                    continue;

                if (note.NoteId > 0)
                {
                    var entity = existing.FirstOrDefault(x => x.NoteId == note.NoteId);
                    if (entity is null)
                        continue;

                    entity.Description = description;
                    entity.Seq = seq++;
                    entity.CreateBy = currentUserId;
                    entity.CreateTime = now;
                }
                else
                {
                    var noteId =
                        (await db.Notes.MaxAsync(
                            x => (long?)x.NoteId,
                            cancellationToken) ?? 0) + 1;

                    db.Notes.Add(new NoteEntity
                    {
                        NoteId = noteId,
                        RefId = refId,
                        RefTable = refTable.Trim(),
                        Description = description,
                        CreateBy = currentUserId,
                        CreateTime = now,
                        Seq = seq++
                    });
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<long?> GetCurrentUserIdAsync()
    {
        var state = await _authenticationStateProvider.GetAuthenticationStateAsync();
        var user = state.User;

        if (user.Identity?.IsAuthenticated != true)
            return null;

        var value = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? user.FindFirst("UserId")?.Value;

        return long.TryParse(value, out var userId) ? userId : null;
    }
}
