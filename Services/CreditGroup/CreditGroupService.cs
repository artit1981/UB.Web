using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using CreditGroupEntity = UB.Web.Data.Entities.CreditGroup;

namespace UB.Web.Services.CreditGroup;

public sealed class CreditGroupService : ICreditGroupService
{
    private const string PermissionRoute = "/master/credit-group";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public CreditGroupService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    public async Task<(IReadOnlyList<CreditGroupEntity> Items, int TotalCount)> GetPageAsync(string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (await _permission.GetAsync(PermissionRoute) is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้ากลุ่มวงเงิน");
        page = Math.Max(1, page);
        pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Set<CreditGroupEntity>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0);
        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var k = searchText.Trim();
            query = query.Where(x => (x.CreditGroupCode ?? "").Contains(k) || (x.NameThai ?? "").Contains(k) || (x.NameEng ?? "").Contains(k));
        }
        var total = await query.CountAsync(cancellationToken);
        // legacy: ORDER BY CreditGroupCode, NameThai
        var items = await query.OrderBy(x => x.CreditGroupCode).ThenBy(x => x.NameThai)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<CreditGroupEntity?> GetByIdAsync(long creditGroupId, CancellationToken cancellationToken = default)
    {
        if (await _permission.GetAsync(PermissionRoute) is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้ากลุ่มวงเงิน");
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var e = await db.Set<CreditGroupEntity>().AsNoTracking()
            .FirstOrDefaultAsync(x => x.CreditGroupId == creditGroupId && (x.IsDelete ?? 0) == 0, cancellationToken);
        if (e is null) return null;
        if (e.CreateBy.GetValueOrDefault() > 0)
            e.CreateByUserName = await db.AdminUsers.AsNoTracking().Where(x => x.UserId == e.CreateBy).Select(x => x.UserName).FirstOrDefaultAsync(cancellationToken);
        e.ModifiedByUserName = e.ModifiedBy == e.CreateBy ? e.CreateByUserName
            : e.ModifiedBy.GetValueOrDefault() > 0 ? await db.AdminUsers.AsNoTracking().Where(x => x.UserId == e.ModifiedBy).Select(x => x.UserName).FirstOrDefaultAsync(cancellationToken) : null;
        return e;
    }

    public async Task<long> SaveAsync(CreditGroupEntity c, CancellationToken cancellationToken = default)
    {
        var p = await _permission.GetAsync(PermissionRoute)
            ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้ากลุ่มวงเงิน");
        if (c.CreditGroupId == 0 && !p.CanAdd) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มกลุ่มวงเงิน");
        if (c.CreditGroupId != 0 && !p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขกลุ่มวงเงิน");
        var uid = await CurrentUserIdAsync();
        if (uid <= 0) throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var code = c.CreditGroupCode?.Trim() ?? "";
        var name = c.NameThai?.Trim() ?? "";
        if (code == "") throw new InvalidOperationException("กรุณาระบุรหัสกลุ่มวงเงิน");
        if (name == "") throw new InvalidOperationException("กรุณาระบุชื่อกลุ่มวงเงิน");
        if (c.CreditAmount.GetValueOrDefault() < 0) throw new InvalidOperationException("วงเงินต้องมากกว่าหรือเท่ากับ 0");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tr = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (await db.Set<CreditGroupEntity>().AnyAsync(x => (x.IsDelete ?? 0) == 0 && x.CreditGroupId != c.CreditGroupId && x.CreditGroupCode == code, cancellationToken))
                throw new InvalidOperationException("รหัสกลุ่มวงเงินนี้มีอยู่แล้วในระบบ");

            var now = DateTime.Now;
            CreditGroupEntity entity;
            if (c.CreditGroupId == 0)
            {
                entity = new CreditGroupEntity
                {
                    CreditGroupId = (await db.Set<CreditGroupEntity>().MaxAsync(x => (long?)x.CreditGroupId, cancellationToken) ?? 0) + 1,
                    CreateBy = uid, CreateTime = now, IsDelete = 0
                };
                db.Set<CreditGroupEntity>().Add(entity);
            }
            else
            {
                entity = await db.Set<CreditGroupEntity>().FirstOrDefaultAsync(x => x.CreditGroupId == c.CreditGroupId && (x.IsDelete ?? 0) == 0, cancellationToken)
                    ?? throw new InvalidOperationException("ไม่พบข้อมูลกลุ่มวงเงินที่ต้องการแก้ไข");
                entity.ModifiedBy = uid; entity.ModifiedTime = now;
            }
            entity.CreditGroupCode = code;
            entity.NameThai = name;
            entity.NameEng = c.NameEng?.Trim();
            entity.Remark = c.Remark?.Trim();
            entity.CreditAmount = c.CreditAmount.GetValueOrDefault();
            entity.IsInActive = c.IsInActive ?? 0;

            await db.SaveChangesAsync(cancellationToken);
            await tr.CommitAsync(cancellationToken);
            c.CreditGroupId = entity.CreditGroupId;
            return entity.CreditGroupId;
        }
        catch { await tr.RollbackAsync(cancellationToken); throw; }
    }

    public async Task DeleteAsync(long creditGroupId, CancellationToken cancellationToken = default)
    {
        var p = await _permission.GetAsync(PermissionRoute);
        if (p is null || !p.CanDelete) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบกลุ่มวงเงิน");
        var uid = await CurrentUserIdAsync();
        if (uid <= 0) throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var e = await db.Set<CreditGroupEntity>().FirstOrDefaultAsync(x => x.CreditGroupId == creditGroupId && (x.IsDelete ?? 0) == 0, cancellationToken);
        if (e is null) return;
        e.IsDelete = 1; e.ModifiedBy = uid; e.ModifiedTime = DateTime.Now;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<long> CurrentUserIdAsync()
    {
        var s = await _auth.GetAuthenticationStateAsync();
        var v = s.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? s.User.FindFirst("UserId")?.Value;
        return long.TryParse(v, out var id) ? id : 0;
    }
}
