using System.Security.Claims;
using System.Data;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using ProvinceEntity = UB.Web.Data.Entities.Province;

namespace UB.Web.Services.ProvinceMaster;

public sealed class ProvinceService : IProvinceService
{
    private const string Route = "/master/province";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public ProvinceService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth)
    {
        _dbFactory = dbFactory;
        _permission = permission;
        _auth = auth;
    }

    public async Task<(IReadOnlyList<ProvinceEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var menu = await _permission.GetAsync(Route);
        if (menu is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลจังหวัด");
        page = Math.Max(1, page); pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Provinces.AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0);
        if (!string.IsNullOrWhiteSpace(searchText)) { var keyword = searchText.Trim(); query = query.Where(x => (x.ProvinceCode ?? string.Empty).Contains(keyword) || (x.ProvinceName ?? string.Empty).Contains(keyword) || (x.ProvinceNameEng ?? string.Empty).Contains(keyword)); }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.ProvinceName).ThenBy(x => x.ProvinceId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<ProvinceEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var menu = await _permission.GetAsync(Route);
        if (menu is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลจังหวัด");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query = db.Provinces
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0);

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.ProvinceCode ?? "").Contains(keyword) ||
                (x.ProvinceName ?? "").Contains(keyword) ||
                (x.ProvinceNameEng ?? "").Contains(keyword));
        }

        return await query
            .OrderBy(x => x.ProvinceName)
            .ToListAsync(cancellationToken);
    }

    public async Task<ProvinceEntity?> GetByIdAsync(
        int provinceId,
        CancellationToken cancellationToken = default)
    {
        var menu = await _permission.GetAsync(Route);
        if (menu is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลจังหวัด");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var province = await db.Provinces
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.ProvinceId == provinceId && (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (province is null)
            return null;

        await LoadAuditNamesAsync(db, province, cancellationToken);
        return province;
    }

    public async Task<int> SaveAsync(
        ProvinceEntity province,
        CancellationToken cancellationToken = default)
    {
        var menu = await _permission.GetAsync(Route);
        if (menu is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลจังหวัด");

        if (!province.ProvinceId.HasValue || province.ProvinceId.Value == 0)
        {
            if (!menu.CanAdd)
                throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มจังหวัด");
        }
        else if (!menu.CanEdit)
        {
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขจังหวัด");
        }

        var userId = await GetCurrentUserIdAsync();
        if (userId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        province.ProvinceName = province.ProvinceName?.Trim();
        province.ProvinceNameEng = province.ProvinceNameEng?.Trim();
        province.Remark = province.Remark?.Trim();

        if (string.IsNullOrWhiteSpace(province.ProvinceName))
            throw new InvalidOperationException("กรุณาระบุจังหวัด");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var provinceId = province.ProvinceId ?? 0;

            var duplicate = await db.Provinces
                .AsNoTracking()
                .AnyAsync(
                    x => (x.IsDelete ?? 0) == 0 &&
                         x.ProvinceName == province.ProvinceName &&
                         x.ProvinceId != provinceId,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("ข้อมูลจังหวัดซ้ำ");

            var now = DateTime.Now;
            var isInactive = province.IsInActive ?? 0;

            if (provinceId == 0)
            {
                provinceId =
                    (await db.Provinces
                        .MaxAsync(x => (int?)x.ProvinceId, cancellationToken) ?? 0) + 1;

                province.ProvinceId = provinceId;
                province.ProvinceCode = provinceId.ToString();
                province.GeoId = 0;
                province.IsInActive = isInactive;
                province.IsDelete = 0;
                province.CreateBy = userId;
                province.CreateTime = now;

                await db.Database.ExecuteSqlInterpolatedAsync($@"
INSERT INTO Province
    (ProvinceID, GeoID, ProvinceCode, ProvinceName, ProvinceNameEng, Remark,
     CreateBy, CreateTime, IsInActive, IsDelete)
VALUES
    ({provinceId}, {province.GeoId ?? 0}, {province.ProvinceCode},
     {province.ProvinceName}, {province.ProvinceNameEng}, {province.Remark},
     {userId}, {now}, {isInactive}, {0})",
                    cancellationToken);
            }
            else
            {
                var existing = await db.Provinces
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        x => x.ProvinceId == provinceId && (x.IsDelete ?? 0) == 0,
                        cancellationToken)
                    ?? throw new InvalidOperationException("ไม่พบข้อมูลจังหวัดที่ต้องการแก้ไข");

                province.ProvinceCode = existing.ProvinceCode;
                province.GeoId = existing.GeoId ?? 0;
                province.CreateBy = existing.CreateBy;
                province.CreateTime = existing.CreateTime;
                province.ModifiedBy = userId;
                province.ModifiedTime = now;
                province.IsInActive = isInactive;
                province.IsDelete = existing.IsDelete ?? 0;

                await db.Database.ExecuteSqlInterpolatedAsync($@"
UPDATE Province SET
    GeoID = {province.GeoId ?? 0},
    ProvinceCode = {province.ProvinceCode},
    ProvinceName = {province.ProvinceName},
    ProvinceNameEng = {province.ProvinceNameEng},
    Remark = {province.Remark},
    ModifiedBy = {userId},
    ModifiedTime = {now},
    IsInActive = {isInactive}
WHERE ProvinceID = {provinceId}",
                    cancellationToken);
            }

            await tx.CommitAsync(cancellationToken);
            return provinceId;
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteAsync(
        int provinceId,
        CancellationToken cancellationToken = default)
    {
        var menu = await _permission.GetAsync(Route);
        if (menu is null || !menu.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบจังหวัด");

        var userId = await GetCurrentUserIdAsync();
        if (userId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var exists = await db.Provinces
            .AsNoTracking()
            .AnyAsync(
                x => x.ProvinceId == provinceId && (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (!exists)
            throw new InvalidOperationException("ไม่พบข้อมูลจังหวัดที่ต้องการลบ");

        var now = DateTime.Now;

        await db.Database.ExecuteSqlInterpolatedAsync($@"
UPDATE Province SET
    IsDelete = {1},
    ModifiedBy = {userId},
    ModifiedTime = {now}
WHERE ProvinceID = {provinceId}", cancellationToken);
    }

    private static async Task LoadAuditNamesAsync(
        UBDbContext db,
        ProvinceEntity province,
        CancellationToken cancellationToken)
    {
        if (province.CreateBy.HasValue)
        {
            province.CreateByUserName = await db.AdminUsers
                .AsNoTracking()
                .Where(x => x.UserId == province.CreateBy.Value)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (province.ModifiedBy.HasValue)
        {
            province.ModifiedByUserName =
                province.ModifiedBy.Value == province.CreateBy.GetValueOrDefault()
                    ? province.CreateByUserName
                    : await db.AdminUsers
                        .AsNoTracking()
                        .Where(x => x.UserId == province.ModifiedBy.Value)
                        .Select(x => x.UserName)
                        .FirstOrDefaultAsync(cancellationToken);
        }
    }

    private async Task<long> GetCurrentUserIdAsync()
    {
        var state = await _auth.GetAuthenticationStateAsync();
        var principal = state.User;

        if (principal.Identity?.IsAuthenticated != true)
            return 0;

        return long.TryParse(
            principal.FindFirst("UserId")?.Value
            ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value,
            out var userId)
            ? userId
            : 0;
    }
}
