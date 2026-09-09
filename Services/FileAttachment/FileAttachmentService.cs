using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using FileAttachmentEntity = UB.Web.Data.Entities.FileAttachment;

namespace UB.Web.Services.FileAttachment;

public sealed class FileAttachmentService : IFileAttachmentService
{
    private const long MaxFileSize = 25 * 1024 * 1024;

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public FileAttachmentService(
        IDbContextFactory<UBDbContext> dbFactory,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<IReadOnlyList<FileAttachmentEntity>> GetByReferenceAsync(
        string refTable,
        long refId,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        var files = await db.FileAttachments
            .AsNoTracking()
            .Where(x => x.RefTable == refTable && x.RefId == refId)
            .OrderBy(x => x.FileId)
            .ToListAsync(cancellationToken);

        // SQL Server 2012 compatible:
        // Avoid collection.Contains() because EF Core 9 can translate it
        // to OPENJSON(), which SQL Server 2012 does not support.
        foreach (var file in files)
        {
            if (!file.CreateBy.HasValue || file.CreateBy.Value <= 0)
                continue;

            var user = await db.AdminUsers
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.UserId == file.CreateBy.Value,
                    cancellationToken);

            file.CreateByUserName = user?.UserName;
        }

        return files;
    }

    public async Task<long> SaveAsync(
        string refTable,
        long refId,
        IBrowserFile file,
        CancellationToken cancellationToken = default)
    {
        if (refId <= 0)
            throw new InvalidOperationException(
                "กรุณาบันทึกข้อมูลหลักก่อนเพิ่มไฟล์แนบ");

        if (string.IsNullOrWhiteSpace(refTable))
            throw new ArgumentException(
                "RefTable is required.", nameof(refTable));

        if (file.Size <= 0)
            throw new InvalidOperationException("ไม่สามารถอ่านไฟล์ที่เลือกได้");

        if (file.Size > MaxFileSize)
            throw new InvalidOperationException(
                "ไฟล์มีขนาดเกิน 25 MB");

        var extension = Path.GetExtension(file.Name);
        var fileType = extension.TrimStart('.').ToLowerInvariant();
        var fileName = Path.GetFileNameWithoutExtension(file.Name);

        if (string.IsNullOrWhiteSpace(fileName))
            fileName = "file";

        if (fileName.Length > 100)
            fileName = fileName[..100];

        if (fileType.Length > 50)
            fileType = fileType[..50];

        await using var stream = file.OpenReadStream(
            MaxFileSize,
            cancellationToken);

        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, cancellationToken);
        var data = memory.ToArray();

        var userId = await GetCurrentUserIdAsync();

        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        var duplicate = await db.FileAttachments
            .AsNoTracking()
            .AnyAsync(
                x => x.RefTable == refTable &&
                     x.RefId == refId &&
                     x.FileName == fileName &&
                     x.FileType == fileType,
                cancellationToken);

        if (duplicate)
            throw new InvalidOperationException("ชื่อไฟล์ซ้ำ");

        var fileId =
            (await db.FileAttachments
                .MaxAsync(x => (long?)x.FileId, cancellationToken) ?? 0) + 1;

        var entity = new FileAttachmentEntity
        {
            FileId = fileId,
            RefId = refId,
            RefTable = refTable.Trim(),
            FileName = fileName,
            FileType = fileType,
            FileSize = Math.Round(data.Length / 1024m, 2),
            FilePath = string.Empty,
            FileData = data,
            CreateBy = userId,
            CreateTime = DateTime.Now
        };

        db.FileAttachments.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        return fileId;
    }

    public async Task DeleteAsync(
        long fileId,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await db.FileAttachments
            .FirstOrDefaultAsync(
                x => x.FileId == fileId,
                cancellationToken);

        if (entity is null)
            return;

        db.FileAttachments.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<FileAttachmentEntity?> GetFileAsync(
        long fileId,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.FileAttachments
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.FileId == fileId,
                cancellationToken);
    }

    private async Task<long?> GetCurrentUserIdAsync()
    {
        var state =
            await _authenticationStateProvider
                .GetAuthenticationStateAsync();

        var user = state.User;

        if (user.Identity?.IsAuthenticated != true)
            return null;

        var value =
            user.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? user.FindFirst("UserId")?.Value;

        return long.TryParse(value, out var userId)
            ? userId
            : null;
    }
}