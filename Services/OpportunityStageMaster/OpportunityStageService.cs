using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using OpportunityStageEntity = UB.Web.Data.Entities.OpportunityStage;

namespace UB.Web.Services.OpportunityStageMaster;

public sealed class OpportunityStageService : IOpportunityStageService
{
    private const string PermissionRoute = "/master/opportunity-stage";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permissionService;
    private readonly AuthenticationStateProvider _authStateProvider;

    public OpportunityStageService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService permissionService,
        AuthenticationStateProvider authStateProvider)
    {
        _dbFactory = dbFactory;
        _permissionService = permissionService;
        _authStateProvider = authStateProvider;
    }

    public async Task<(IReadOnlyList<OpportunityStageEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลช่วงโอกาส");
        page = Math.Max(1, page); pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Set<OpportunityStageEntity>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0);
        if (!string.IsNullOrWhiteSpace(searchText)) { var keyword = searchText.Trim(); query = query.Where(x => (x.NameThai ?? string.Empty).Contains(keyword) || (x.NameEng ?? string.Empty).Contains(keyword)); }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.NameThai).ThenBy(x => x.OpportunityStageId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<OpportunityStageEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลช่วงโอกาส");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query = db.Set<OpportunityStageEntity>()
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0);

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.NameThai ?? string.Empty).Contains(keyword) ||
                (x.NameEng ?? string.Empty).Contains(keyword));
        }

        return await query
            .OrderBy(x => x.NameThai)
            .ToListAsync(cancellationToken);
    }

    public async Task<OpportunityStageEntity?> GetByIdAsync(
        long opportunityStageId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลช่วงโอกาส");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var item = await db.Set<OpportunityStageEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.OpportunityStageId == opportunityStageId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (item is null)
            return null;

        await LoadAuditNamesAsync(db, item, cancellationToken);
        return item;
    }

    public async Task<long> SaveAsync(
        OpportunityStageEntity item,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลช่วงโอกาส");

        if (item.OpportunityStageId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มข้อมูลช่วงโอกาส");

        if (item.OpportunityStageId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขข้อมูลช่วงโอกาส");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var nameThai = item.NameThai?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(nameThai))
            throw new InvalidOperationException("กรุณาระบุชื่อช่วงโอกาส");

        var percent = item.Percents ?? 0;
        if (percent < 0)
            throw new InvalidOperationException("เปอร์เซ็นต์ต้องมากกว่าหรือเท่ากับ 0");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            if (item.OpportunityStageId == 0)
            {
                var id = (await db.Set<OpportunityStageEntity>()
                    .MaxAsync(x => (long?)x.OpportunityStageId, cancellationToken) ?? 0) + 1;

                var entity = new OpportunityStageEntity
                {
                    OpportunityStageId = id,
                    NameThai = nameThai,
                    NameEng = item.NameEng?.Trim(),
                    Percents = percent,
                    Remark = item.Remark?.Trim(),
                    CreateBy = currentUserId,
                    CreateTime = DateTime.Now,
                    IsInActive = item.IsInActive ?? 0,
                    IsDelete = 0
                };

                db.Set<OpportunityStageEntity>().Add(entity);
                await db.SaveChangesAsync(cancellationToken);
                item.OpportunityStageId = id;
            }
            else
            {
                var entity = await db.Set<OpportunityStageEntity>()
                    .FirstOrDefaultAsync(
                        x => x.OpportunityStageId == item.OpportunityStageId &&
                             (x.IsDelete ?? 0) == 0,
                        cancellationToken);

                if (entity is null)
                    throw new InvalidOperationException("ไม่พบข้อมูลช่วงโอกาสที่ต้องการแก้ไข");

                entity.NameThai = nameThai;
                entity.NameEng = item.NameEng?.Trim();
                entity.Percents = percent;
                entity.Remark = item.Remark?.Trim();
                entity.IsInActive = item.IsInActive ?? 0;
                entity.ModifiedBy = currentUserId;
                entity.ModifiedTime = DateTime.Now;

                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return item.OpportunityStageId;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteAsync(
        long opportunityStageId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null || !permission.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบข้อมูลช่วงโอกาส");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await db.Set<OpportunityStageEntity>()
            .FirstOrDefaultAsync(
                x => x.OpportunityStageId == opportunityStageId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (entity is null)
            return;

        entity.IsDelete = 1;
        entity.ModifiedBy = currentUserId;
        entity.ModifiedTime = DateTime.Now;
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task LoadAuditNamesAsync(
        UBDbContext db,
        OpportunityStageEntity item,
        CancellationToken cancellationToken)
    {
        if (item.CreateBy.HasValue && item.CreateBy.Value > 0)
        {
            item.CreateByUserName = await db.AdminUsers
                .AsNoTracking()
                .Where(x => x.UserId == item.CreateBy.Value && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (item.ModifiedBy == item.CreateBy)
        {
            item.ModifiedByUserName = item.CreateByUserName;
            return;
        }

        if (item.ModifiedBy.HasValue && item.ModifiedBy.Value > 0)
        {
            item.ModifiedByUserName = await db.AdminUsers
                .AsNoTracking()
                .Where(x => x.UserId == item.ModifiedBy.Value && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);
        }
    }

    private async Task<long> GetCurrentUserIdAsync()
    {
        var state = await _authStateProvider.GetAuthenticationStateAsync();
        if (state.User.Identity?.IsAuthenticated != true)
            return 0;

        var value = state.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? state.User.FindFirst("UserId")?.Value;

        return long.TryParse(value, out var id) ? id : 0;
    }
}