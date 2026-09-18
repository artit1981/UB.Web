using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Common;
using UB.Web.Services.Common;
using BankEntity = UB.Web.Data.Entities.Bank;

namespace UB.Web.Services.Bank;

public sealed class BankService : IBankService
{
    private const string PermissionRoute = "/master/bank";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public BankService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService menuPermissionService, AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<(IReadOnlyList<BankEntity> Items, int TotalCount)> GetPageAsync(string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();
        page = Math.Max(1, page);
        pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Banks.AsNoTracking().Where(x => x.IsDelete == 0);
        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x => (x.BankCode ?? string.Empty).Contains(keyword) || (x.NameThai ?? string.Empty).Contains(keyword) || (x.NameEng ?? string.Empty).Contains(keyword));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.BankCode).ThenBy(x => x.NameThai).ThenBy(x => x.BankId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        foreach (var item in items) await LoadAuditNamesAsync(db, item, cancellationToken);
        return (items, total);
    }

    public async Task<BankEntity?> GetByIdAsync(long bankId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var item = await db.Banks.AsNoTracking().FirstOrDefaultAsync(x => x.BankId == bankId && x.IsDelete == 0, cancellationToken);
        if (item is null) return null;
        await LoadAuditNamesAsync(db, item, cancellationToken);
        return item;
    }

    public async Task<long> SaveAsync(BankEntity bank, CancellationToken cancellationToken = default)
    {
        var permission = await GetPermissionAsync();
        if (bank.BankId == 0 && !permission.CanAdd) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มธนาคาร");
        if (bank.BankId != 0 && !permission.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขธนาคาร");
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0) throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");
        var code = bank.BankCode?.Trim() ?? string.Empty;
        var nameThai = bank.NameThai?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(code)) throw new InvalidOperationException("กรุณาระบุรหัสธนาคาร");
        if (string.IsNullOrWhiteSpace(nameThai)) throw new InvalidOperationException("กรุณาระบุชื่อธนาคาร");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var duplicate = await db.Banks.AsNoTracking().AnyAsync(x => x.IsDelete == 0 && x.BankId != bank.BankId && x.BankCode == code, cancellationToken);
            if (duplicate) throw new InvalidOperationException("รหัสธนาคารนี้มีอยู่แล้วในระบบ");
            bank.BankCode = code; bank.NameThai = nameThai; bank.NameEng = bank.NameEng?.Trim(); bank.Remark = bank.Remark?.Trim();
            var now = DateTime.Now;
            if (bank.BankId == 0)
            {
                var id = (await db.Banks.MaxAsync(x => (long?)x.BankId, cancellationToken) ?? 0) + 1;
                var entity = new BankEntity { BankId = id, BankCode = bank.BankCode, NameThai = bank.NameThai, NameEng = bank.NameEng, Remark = bank.Remark, IsInActive = bank.IsInActive, IsDelete = 0, CreateBy = currentUserId, CreateTime = now };
                db.Banks.Add(entity); await db.SaveChangesAsync(cancellationToken); bank.BankId = id;
            }
            else
            {
                var entity = await db.Banks.FirstOrDefaultAsync(x => x.BankId == bank.BankId && x.IsDelete == 0, cancellationToken);
                if (entity is null) throw new InvalidOperationException("ไม่พบข้อมูลธนาคารที่ต้องการแก้ไข");
                entity.BankCode = bank.BankCode; entity.NameThai = bank.NameThai; entity.NameEng = bank.NameEng; entity.Remark = bank.Remark; entity.IsInActive = bank.IsInActive; entity.ModifiedBy = currentUserId; entity.ModifiedTime = now;
                await db.SaveChangesAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken); return bank.BankId;
        }
        catch { await transaction.RollbackAsync(cancellationToken); throw; }
    }

    public async Task DeleteAsync(long bankId, CancellationToken cancellationToken = default)
    {
        var permission = await GetPermissionAsync();
        if (!permission.CanDelete) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบธนาคาร");
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0) throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.Banks.FirstOrDefaultAsync(x => x.BankId == bankId && x.IsDelete == 0, cancellationToken);
        if (entity is null) return;
        var inUse = await db.Database.SqlQueryRaw<int>(
                "SELECT TOP 1 1 AS [Value] FROM BankAccount WHERE IsDelete = 0 AND BankID = {0}",
                bankId)
            .AnyAsync(cancellationToken);
        if (inUse) throw new InvalidOperationException("ไม่สามารถลบธนาคารได้ เนื่องจากมีการใช้งานในข้อมูลบัญชีธนาคาร");
        entity.IsDelete = 1; entity.ModifiedBy = currentUserId; entity.ModifiedTime = DateTime.Now;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<MenuItemModel> GetPermissionAsync()
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลธนาคาร");
        return permission;
    }
    private async Task EnsurePermissionAsync() => _ = await GetPermissionAsync();
    private async Task LoadAuditNamesAsync(UBDbContext db, BankEntity item, CancellationToken cancellationToken)
    {
        if (item.CreateBy.HasValue && item.CreateBy.Value > 0) item.CreateByUserName = await db.AdminUsers.AsNoTracking().Where(x => x.UserId == item.CreateBy.Value && (x.IsDelete ?? 0) == 0).Select(x => x.UserName).FirstOrDefaultAsync(cancellationToken);
        if (item.ModifiedBy.HasValue && item.ModifiedBy.Value > 0) item.ModifiedByUserName = await db.AdminUsers.AsNoTracking().Where(x => x.UserId == item.ModifiedBy.Value && (x.IsDelete ?? 0) == 0).Select(x => x.UserName).FirstOrDefaultAsync(cancellationToken);
        if (item.ModifiedBy == item.CreateBy) item.ModifiedByUserName = item.CreateByUserName;
    }
    private async Task<long> GetCurrentUserIdAsync()
    {
        var state = await _authenticationStateProvider.GetAuthenticationStateAsync();
        if (state.User.Identity?.IsAuthenticated != true) return 0;
        var value = state.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? state.User.FindFirst("UserId")?.Value;
        return long.TryParse(value, out var userId) ? userId : 0;
    }
}
