using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Services.Common;
using UB.Web.Models.Common;
using RunningFormatEntity = UB.Web.Data.Entities.RunningFormat;

namespace UB.Web.Services.RunningFormat;

public sealed class RunningFormatService : IRunningFormatService
{
    private const string PermissionRoute = "/running-format";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permissionService;
    private readonly AuthenticationStateProvider _authStateProvider;

    public RunningFormatService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService permissionService,
        AuthenticationStateProvider authStateProvider)
    {
        _dbFactory = dbFactory;
        _permissionService = permissionService;
        _authStateProvider = authStateProvider;
    }

    public async Task<IReadOnlyList<RunningFormatEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var permission = await RequirePermissionAsync();

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query = db.RunningFormats
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.System ?? string.Empty).Contains(keyword) ||
                (x.Module ?? string.Empty).Contains(keyword) ||
                (x.MenuDisplay ?? string.Empty).Contains(keyword));
        }

        var items = await query
            .OrderBy(x => x.System)
            .ThenBy(x => x.MenuDisplay)
            .ToListAsync(cancellationToken);

        foreach (var item in items)
            item.LastNo = await GetLastNoAsync(db, item, cancellationToken);

        return items;
    }

    public async Task<(IReadOnlyList<RunningFormatEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await RequirePermissionAsync();
        page = Math.Max(1, page); pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.RunningFormats.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(searchText)) { var keyword = searchText.Trim(); query = query.Where(x => (x.System ?? string.Empty).Contains(keyword) || (x.Module ?? string.Empty).Contains(keyword) || (x.MenuDisplay ?? string.Empty).Contains(keyword)); }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.System).ThenBy(x => x.MenuDisplay).ThenBy(x => x.MenuId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        foreach (var item in items) item.LastNo = await GetLastNoAsync(db, item, cancellationToken);
        return (items, total);
    }

    public async Task<RunningFormatEntity?> GetByMenuIdAsync(
        long menuId,
        CancellationToken cancellationToken = default)
    {
        await RequirePermissionAsync();

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var item = await db.RunningFormats
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.MenuId == menuId, cancellationToken);

        if (item is null)
            return null;

        item.LastNo = await GetLastNoAsync(db, item, cancellationToken);
        await LoadAuditNamesAsync(db, item, cancellationToken);
        return item;
    }

    public async Task<IReadOnlyList<LocationDetail>> GetLocationDetailsAsync(
        long? locationId,
        CancellationToken cancellationToken = default)
    {
        await RequirePermissionAsync();

        if (!locationId.HasValue || locationId.Value <= 0)
            return [];

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.LocationDetails
            .AsNoTracking()
            .Where(x => x.RefId == locationId.Value)
            .OrderBy(x => x.IdCode)
            .ThenBy(x => x.NameThai)
            .ToListAsync(cancellationToken);
    }

    public async Task<string> PreviewCodeAsync(
        RunningFormatEntity format,
        CancellationToken cancellationToken = default)
    {
        await RequirePermissionAsync();

        var lastNo = format.IsReset == 1
            ? 0
            : format.LastNo;

        // A preview generated from an edit form must reflect the current
        // database value, not only the value originally loaded into the form.
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var current = await db.RunningFormats
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.MenuId == format.MenuId, cancellationToken);

        if (current is not null)
        {
            lastNo = current.IsReset == 1
                ? 0
                : await GetLastNoAsync(db, current, cancellationToken);
        }

        return RunningNumberFormatter.Build(format, lastNo + 1);
    }

    public async Task SaveAsync(
        RunningFormatEntity format,
        CancellationToken cancellationToken = default)
    {
        var permission = await RequirePermissionAsync();
        if (!permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขรูปแบบการสร้างรหัส");

        var userId = await GetCurrentUserIdAsync();
        if (userId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        format.FormatFront = string.IsNullOrWhiteSpace(format.FormatFront)
            ? "None"
            : format.FormatFront.Trim();
        format.FormatDate = string.IsNullOrWhiteSpace(format.FormatDate)
            ? "None"
            : format.FormatDate.Trim();
        format.FormatMidle = string.IsNullOrWhiteSpace(format.FormatMidle)
            ? "None"
            : format.FormatMidle.Trim();
        format.FormatYear = string.IsNullOrWhiteSpace(format.FormatYear)
            ? "EN"
            : format.FormatYear.Trim().ToUpperInvariant();
        format.RunningCount ??= 0;

        if (format.MenuId <= 0)
            throw new InvalidOperationException("ไม่พบ MenuID ของรูปแบบการสร้างรหัส");

        if (format.RunningCount < 0 || format.RunningCount > 10)
            throw new InvalidOperationException("จำนวนหลักไม่ควรมากกว่า 10");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var existing = await db.RunningFormats
            .FirstOrDefaultAsync(x => x.MenuId == format.MenuId, cancellationToken);

        if (existing is null)
            throw new InvalidOperationException("ไม่พบข้อมูลรูปแบบการสร้างรหัส");

        existing.FormatFront = format.FormatFront;
        existing.FormatDate = format.FormatDate;
        existing.FormatMidle = format.FormatMidle;
        existing.RunningCount = format.RunningCount;
        existing.FormatYear = format.FormatYear;
        existing.LocationDTLID = format.LocationDTLID;
        existing.IsReset = format.IsReset == 1 ? 1 : 0;
        existing.ModifiedBy = userId;
        existing.ModifiedTime = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<MenuItemModel> RequirePermissionAsync()
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานรูปแบบการสร้างรหัส");

        return permission;
    }

    private static async Task<long> GetLastNoAsync(
        UBDbContext db,
        RunningFormatEntity format,
        CancellationToken cancellationToken)
    {
        if (format.IsReset == 1 || format.RunningCount.GetValueOrDefault() <= 0)
            return 0;

        var width = Math.Clamp(format.RunningCount!.Value, 1, 10);
        IEnumerable<string?> codes = [];

        switch (format.MenuId)
        {
            case 22: // Product
                codes = await db.Products.AsNoTracking()
                    .Where(x => (x.IsDelete ?? 0) == 0 && x.ProductCode != null)
                    .Select(x => x.ProductCode)
                    .ToListAsync(cancellationToken);
                break;

            case 12: // Employee
                codes = await db.Employees.AsNoTracking()
                    .Where(x => (x.IsDelete ?? 0) == 0 && x.EmpCode != null)
                    .Select(x => x.EmpCode)
                    .ToListAsync(cancellationToken);
                break;

            default:
                // Other legacy target tables will be migrated when their
                // transaction/master entities are introduced.
                break;
        }

        var max = 0L;
        foreach (var code in codes)
        {
            if (string.IsNullOrWhiteSpace(code) || code.Length < width)
                continue;

            var suffix = code[^width..];
            if (long.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > max)
                max = value;
        }

        return max;
    }


    private static async Task LoadAuditNamesAsync(
        UBDbContext db,
        RunningFormatEntity item,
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
        var principal = state.User;
        var value = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? principal.FindFirst("UserId")?.Value;
        return long.TryParse(value, out var userId) ? userId : 0;
    }
}
