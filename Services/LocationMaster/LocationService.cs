using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using LocationEntity = UB.Web.Data.Entities.Location;
using LocationDetailEntity = UB.Web.Data.Entities.LocationDetail;

namespace UB.Web.Services.LocationMaster;

public sealed class LocationService : ILocationService
{
    private const string PermissionRoute = "/master/location";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permissionService;
    private readonly AuthenticationStateProvider _authStateProvider;

    public LocationService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService permissionService,
        AuthenticationStateProvider authStateProvider)
    {
        _dbFactory = dbFactory;
        _permissionService = permissionService;
        _authStateProvider = authStateProvider;
    }

    public async Task<(IReadOnlyList<LocationEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลคลังสินค้า");
        page = Math.Max(1, page); pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Set<LocationEntity>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0);
        if (!string.IsNullOrWhiteSpace(searchText)) { var keyword = searchText.Trim(); query = query.Where(x => (x.IdCode ?? string.Empty).Contains(keyword) || (x.NameThai ?? string.Empty).Contains(keyword) || (x.NameEng ?? string.Empty).Contains(keyword)); }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.IdCode).ThenBy(x => x.NameThai).ThenBy(x => x.LocationId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<LocationEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลคลังสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query = db.Set<LocationEntity>()
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0);

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.IdCode ?? string.Empty).Contains(keyword) ||
                (x.NameThai ?? string.Empty).Contains(keyword) ||
                (x.NameEng ?? string.Empty).Contains(keyword));
        }

        return await query
            .OrderBy(x => x.IdCode)
            .ThenBy(x => x.NameThai)
            .ToListAsync(cancellationToken);
    }

    public async Task<LocationEntity?> GetByIdAsync(
        long locationId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลคลังสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var item = await db.Set<LocationEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.LocationId == locationId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (item is null)
            return null;

        if (item.AddressId.HasValue && item.AddressId.Value > 0)
        {
            item.Address = await db.Addresses
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.AddressId == item.AddressId.Value &&
                         (x.IsDelete ?? 0) == 0,
                    cancellationToken) ?? new();
        }

        item.Details = await db.Set<LocationDetailEntity>()
            .AsNoTracking()
            .Where(x => x.RefId == locationId)
            .OrderBy(x => x.IdCode)
            .ThenBy(x => x.NameThai)
            .ToListAsync(cancellationToken);

        await LoadAuditNamesAsync(db, item, cancellationToken);
        return item;
    }

    public async Task<long> SaveAsync(
        LocationEntity item,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลคลังสินค้า");

        if (item.LocationId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มข้อมูลคลังสินค้า");

        if (item.LocationId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขข้อมูลคลังสินค้า");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        item.IdCode = item.IdCode?.Trim() ?? string.Empty;
        item.NameThai = item.NameThai?.Trim() ?? string.Empty;
        item.NameEng = item.NameEng?.Trim();
        item.Remark = item.Remark?.Trim();
        item.PrivilegeBy = item.PrivilegeBy?.Trim();

        if (string.IsNullOrWhiteSpace(item.IdCode))
            throw new InvalidOperationException("กรุณาระบุรหัสคลัง");

        if (string.IsNullOrWhiteSpace(item.NameThai))
            throw new InvalidOperationException("กรุณาระบุชื่อคลัง");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var duplicate = await db.Set<LocationEntity>()
                .AsNoTracking()
                .AnyAsync(
                    x => (x.IsDelete ?? 0) == 0 &&
                         x.IdCode == item.IdCode &&
                         x.LocationId != item.LocationId,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("รหัสคลังซ้ำ");

            var address = item.Address ?? new();
            if (address.AddressId == 0)
            {
                address.AddressId =
                    (await db.Addresses.MaxAsync(x => (long?)x.AddressId, cancellationToken) ?? 0) + 1;
                address.IsDelete = 0;
                db.Addresses.Add(address);
            }
            else
            {
                var existingAddress = await db.Addresses
                    .FirstOrDefaultAsync(x => x.AddressId == address.AddressId, cancellationToken);

                if (existingAddress is null)
                {
                    address.IsDelete = 0;
                    db.Addresses.Add(address);
                }
                else
                {
                    CopyAddress(address, existingAddress);
                }
            }

            if (item.LocationId == 0)
            {
                item.LocationId =
                    (await db.Set<LocationEntity>().MaxAsync(x => (long?)x.LocationId, cancellationToken) ?? 0) + 1;

                item.AddressId = address.AddressId;
                item.CreateBy = currentUserId;
                item.CreateTime = DateTime.Now;
                item.IsDelete = 0;

                db.Set<LocationEntity>().Add(item);
            }
            else
            {
                var existing = await db.Set<LocationEntity>()
                    .FirstOrDefaultAsync(
                        x => x.LocationId == item.LocationId &&
                             (x.IsDelete ?? 0) == 0,
                        cancellationToken);

                if (existing is null)
                    throw new InvalidOperationException("ไม่พบข้อมูลคลังที่ต้องการแก้ไข");

                existing.IdCode = item.IdCode;
                existing.NameThai = item.NameThai;
                existing.NameEng = item.NameEng;
                existing.Remark = item.Remark;
                existing.EmpId = item.EmpId;
                existing.PrivilegeBy = item.PrivilegeBy;
                existing.EmpGroupId = item.EmpGroupId;
                existing.AddressId = address.AddressId;
                existing.IsInActive = item.IsInActive ?? 0;
                existing.ModifiedBy = currentUserId;
                existing.ModifiedTime = DateTime.Now;
            }

            // keep the ids of existing positions (stock, product locations and the running format point at them):
            // update rows that still exist, add new ones, remove only the ones taken off the list
            var oldDetails = await db.Set<LocationDetailEntity>()
                .Where(x => x.RefId == item.LocationId)
                .ToListAsync(cancellationToken);
            var kept = item.Details.Where(x => !string.IsNullOrWhiteSpace(x.IdCode) || !string.IsNullOrWhiteSpace(x.NameThai)).ToList();

            foreach (var old in oldDetails.Where(o => !kept.Any(k => k.LocationDetailId == o.LocationDetailId)))
                db.Set<LocationDetailEntity>().Remove(old);

            var nextId = (await db.Set<LocationDetailEntity>().MaxAsync(x => (long?)x.LocationDetailId, cancellationToken) ?? 0) + 1;
            foreach (var detail in kept)
            {
                var row = detail.LocationDetailId > 0 ? oldDetails.FirstOrDefault(o => o.LocationDetailId == detail.LocationDetailId) : null;
                if (row is null)
                {
                    db.Set<LocationDetailEntity>().Add(new LocationDetailEntity
                    {
                        LocationDetailId = nextId++, RefId = item.LocationId,
                        IdCode = detail.IdCode?.Trim(), NameThai = detail.NameThai?.Trim(), Remark = detail.Remark?.Trim()
                    });
                }
                else
                {
                    row.IdCode = detail.IdCode?.Trim(); row.NameThai = detail.NameThai?.Trim(); row.Remark = detail.Remark?.Trim();
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return item.LocationId;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteAsync(
        long locationId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null || !permission.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบข้อมูลคลังสินค้า");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var item = await db.Set<LocationEntity>()
            .FirstOrDefaultAsync(
                x => x.LocationId == locationId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (item is null)
            return;

        item.IsDelete = 1;
        item.ModifiedBy = currentUserId;
        item.ModifiedTime = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken);
    }

    private static void CopyAddress(
        UB.Web.Data.Entities.Address source,
        UB.Web.Data.Entities.Address target)
    {
        target.AddressName = source.AddressName;
        target.AddressNo = source.AddressNo;
        target.GroupNo = source.GroupNo;
        target.Building = source.Building;
        target.Lane = source.Lane;
        target.Street = source.Street;
        target.District = source.District;
        target.Amphur = source.Amphur;
        target.Province = source.Province;
        target.PostalCode = source.PostalCode;
        target.Country = source.Country;
        target.ContactName = source.ContactName;
        target.MobilePhone = source.MobilePhone;
        target.Phone1 = source.Phone1;
        target.Phone2 = source.Phone2;
        target.Phone3 = source.Phone3;
        target.Fax = source.Fax;
        target.Email1 = source.Email1;
        target.Email2 = source.Email2;
        target.Email3 = source.Email3;
        target.Website = source.Website;
        target.Remark = source.Remark;
        target.IsDelete = source.IsDelete;
    }

    private static async Task LoadAuditNamesAsync(
        UBDbContext db,
        LocationEntity item,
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