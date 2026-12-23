using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using AdminUserEntity = UB.Web.Data.Entities.AdminUser;
using EmployeeEntity = UB.Web.Data.Entities.Employee;
using NoteEntity = UB.Web.Data.Entities.Note;
using UB.Web.Models.AdminUser;
using UB.Web.Services.Authentication;
using UB.Web.Services.Common;

namespace UB.Web.Services.AdminUser;

public sealed class AdminUserService : IAdminUserService
{
    private const string PermissionRoute = "/admin/user";
    private const string TableName = "Admin_User";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;
    private readonly LegacyPasswordService _legacyPasswordService;

    public AdminUserService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService menuPermissionService, AuthenticationStateProvider authenticationStateProvider, LegacyPasswordService legacyPasswordService)
    { _dbFactory = dbFactory; _menuPermissionService = menuPermissionService; _authenticationStateProvider = authenticationStateProvider; _legacyPasswordService = legacyPasswordService; }

    public async Task<(IReadOnlyList<AdminUserListItem> Items, int TotalCount)> GetPageAsync(string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(); page = Math.Max(1, page); pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = from user in db.AdminUsers.AsNoTracking()
                    join employee in db.Employees.AsNoTracking() on user.EmpId equals (long?)employee.EmpId into employees
                    from employee in employees.DefaultIfEmpty()
                    where (user.IsDelete ?? 0) == 0
                    select new AdminUserListItem
                    {
                        UserId = user.UserId, UserName = user.UserName, EmpId = user.EmpId,
                        EmployeeName = employee == null ? null : ((employee.Title ?? "") + (employee.Firstname ?? "") + " " + (employee.LastName ?? "")).Trim(),
                        PrivilegeId = user.PrivilegeId, Remark = user.Remark, IsInActive = user.IsInActive ?? 0,
                        CreateBy = user.CreateBy, CreateTime = user.CreateTime, ModifiedBy = user.ModifiedBy, ModifiedTime = user.ModifiedTime
                    };
        if (!string.IsNullOrWhiteSpace(searchText)) { var keyword = searchText.Trim(); query = query.Where(x => (x.UserName ?? "").Contains(keyword) || (x.Remark ?? "").Contains(keyword) || (x.EmployeeName ?? "").Contains(keyword)); }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.UserName).ThenBy(x => x.Remark).ThenBy(x => x.UserId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<AdminUserEntity?> GetByIdAsync(long userId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(); await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var user = await db.AdminUsers.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId && (x.IsDelete ?? 0) == 0, cancellationToken);
        if (user is null) return null;
        if (user.CreateBy is > 0)
            user.CreateByUserName = await db.AdminUsers.AsNoTracking().Where(x => x.UserId == user.CreateBy.Value && (x.IsDelete ?? 0) == 0).Select(x => x.UserName).FirstOrDefaultAsync(cancellationToken);
        if (user.ModifiedBy is > 0)
            user.ModifiedByUserName = await db.AdminUsers.AsNoTracking().Where(x => x.UserId == user.ModifiedBy.Value && (x.IsDelete ?? 0) == 0).Select(x => x.UserName).FirstOrDefaultAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(user.Password)) { try { user.Password = _legacyPasswordService.Decrypt(user.Password); } catch { user.Password = string.Empty; } }
        return user;
    }

    public async Task<IReadOnlyList<EmployeeEntity>> GetEmployeeOptionsAsync(CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(); await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Employees.AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && (x.IsInActive ?? 0) == 0).OrderBy(x => x.EmpCode).ThenBy(x => x.Firstname).ThenBy(x => x.LastName).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<(long Id, string Code, string? Remark)>> GetPrivilegeOptionsAsync(CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(); await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Privileges.AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && (x.IsInActive ?? 0) == 0).GroupBy(x => x.PrivilegeId).Select(g => new { Id = g.Key, Code = g.Max(x => x.PrivilegeCode) ?? "", Remark = g.Max(x => x.Remark) }).OrderBy(x => x.Code).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        return rows.Select(x => (x.Id, x.Code, x.Remark)).ToList();
    }

    public async Task<long> SaveAsync(AdminUserEntity user, string password, IReadOnlyList<NoteEntity> notes, CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าผู้ใช้งานระบบ");
        if (user.UserId == 0 && !permission.CanAdd) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มผู้ใช้งานระบบ");
        if (user.UserId != 0 && !permission.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขผู้ใช้งานระบบ");
        var currentUserId = await GetCurrentUserIdAsync(); if (currentUserId <= 0) throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");
        var userName = user.UserName?.Trim() ?? ""; password = password.Trim();
        if (string.IsNullOrWhiteSpace(userName)) throw new InvalidOperationException("กรุณาระบุชื่อเข้าระบบ");
        if (string.IsNullOrWhiteSpace(password)) throw new InvalidOperationException("กรุณาระบุรหัสผ่าน");
        if (user.EmpId is null or <= 0) throw new InvalidOperationException("กรุณาระบุพนักงาน");
        if (user.PrivilegeId is null or <= 0) throw new InvalidOperationException("กรุณาระบุกลุ่มสิทธิการใช้งาน");
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken); await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var scopedTenant = db.TenantId; db.TenantId = 0;   // login names are unique across ALL members (login looks them up globally)
            var nameTaken = await db.AdminUsers.AsNoTracking().AnyAsync(x => (x.IsDelete ?? 0) == 0 && x.UserName == userName && x.UserId != user.UserId, cancellationToken);
            db.TenantId = scopedTenant;
            if (nameTaken) throw new InvalidOperationException("ชื่อเข้าระบบนี้มีอยู่แล้วในระบบ");
            if (!await db.Employees.AsNoTracking().AnyAsync(x => x.EmpId == user.EmpId && (x.IsDelete ?? 0) == 0 && (x.IsInActive ?? 0) == 0, cancellationToken)) throw new InvalidOperationException("ไม่พบพนักงานที่เลือกหรือพนักงานถูกระงับการใช้งาน");
            if (!await db.Privileges.AsNoTracking().AnyAsync(x => x.PrivilegeId == user.PrivilegeId && (x.IsDelete ?? 0) == 0 && (x.IsInActive ?? 0) == 0, cancellationToken)) throw new InvalidOperationException("ไม่พบกลุ่มสิทธิที่เลือกหรือกลุ่มสิทธิถูกระงับการใช้งาน");
            var now = DateTime.Now; var id = user.UserId;
            if (id == 0)
            {
                id = (await db.AdminUsers.MaxAsync(x => (long?)x.UserId, cancellationToken) ?? 0) + 1;
                db.AdminUsers.Add(new AdminUserEntity { UserId = id, UserName = userName, Password = _legacyPasswordService.Encrypt(password), EmpId = user.EmpId, PrivilegeId = user.PrivilegeId, Remark = user.Remark?.Trim(), CreateBy = currentUserId, CreateTime = now, IsInActive = user.IsInActive ?? 0, IsDelete = 0 });
            }
            else
            {
                var entity = await db.AdminUsers.FirstOrDefaultAsync(x => x.UserId == id && (x.IsDelete ?? 0) == 0, cancellationToken) ?? throw new InvalidOperationException("ไม่พบข้อมูลผู้ใช้งานที่ต้องการแก้ไข");
                entity.UserName = userName; entity.Password = _legacyPasswordService.Encrypt(password); entity.EmpId = user.EmpId; entity.PrivilegeId = user.PrivilegeId; entity.Remark = user.Remark?.Trim(); entity.ModifiedBy = currentUserId; entity.ModifiedTime = now; entity.IsInActive = user.IsInActive ?? 0;
            }
            await SaveNotesAsync(db, id, notes, currentUserId, now, cancellationToken); await db.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken); return id;
        }
        catch { await transaction.RollbackAsync(cancellationToken); throw; }
    }

    public async Task DeleteAsync(long userId, CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าผู้ใช้งานระบบ");
        if (!permission.CanDelete) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบผู้ใช้งานระบบ");
        var currentUserId = await GetCurrentUserIdAsync(); if (currentUserId <= 0) throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken); await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try { var entity = await db.AdminUsers.FirstOrDefaultAsync(x => x.UserId == userId && (x.IsDelete ?? 0) == 0, cancellationToken); if (entity is null) return; entity.IsDelete = 1; entity.ModifiedBy = currentUserId; entity.ModifiedTime = DateTime.Now; await db.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken); }
        catch { await transaction.RollbackAsync(cancellationToken); throw; }
    }

    private static async Task SaveNotesAsync(UBDbContext db, long userId, IReadOnlyList<NoteEntity> notes, long currentUserId, DateTime now, CancellationToken cancellationToken)
    {
        var existing = await db.Notes.Where(x => x.RefTable == TableName && x.RefId == userId).ToListAsync(cancellationToken);
        var incomingIds = notes.Where(x => x.NoteId > 0).Select(x => x.NoteId).ToHashSet(); foreach (var row in existing.Where(x => !incomingIds.Contains(x.NoteId))) db.Notes.Remove(row);
        var seq = 1;
        foreach (var note in notes)
        {
            var description = note.Description?.Trim(); if (string.IsNullOrWhiteSpace(description)) continue;
            if (note.NoteId > 0) { var entity = existing.FirstOrDefault(x => x.NoteId == note.NoteId); if (entity is null) continue; entity.Description = description; entity.Seq = seq++; entity.CreateBy = currentUserId; entity.CreateTime = now; }
            else { var noteId = (await db.Notes.MaxAsync(x => (long?)x.NoteId, cancellationToken) ?? 0) + 1; db.Notes.Add(new NoteEntity { NoteId = noteId, RefId = userId, RefTable = TableName, Description = description, CreateBy = currentUserId, CreateTime = now, Seq = seq++ }); }
        }
    }

    private async Task EnsurePermissionAsync() { if (await _menuPermissionService.GetAsync(PermissionRoute) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าผู้ใช้งานระบบ"); }
    private async Task<long> GetCurrentUserIdAsync() { var state = await _authenticationStateProvider.GetAuthenticationStateAsync(); var principal = state.User; if (principal.Identity?.IsAuthenticated != true) return 0; var value = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.FindFirst("UserId")?.Value; return long.TryParse(value, out var id) ? id : 0; }
}
