using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using UB.Web.Models.Common;
using CurrencyEntity = UB.Web.Data.Entities.Currency;

namespace UB.Web.Services.Currency;

public sealed class CurrencyService : ICurrencyService
{
    private const string PermissionRoute = "/master/currency";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public CurrencyService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService menuPermissionService,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<(IReadOnlyList<CurrencyEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();

        page = Math.Max(1, page);
        pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query = db.Currencies
            .AsNoTracking()
            .Where(x => x.IsDelete == 0);

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.CurrencyCode ?? string.Empty).Contains(keyword) ||
                (x.NameThai ?? string.Empty).Contains(keyword) ||
                (x.NameEng ?? string.Empty).Contains(keyword));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(x => x.CurrencyCode)
            .ThenBy(x => x.NameThai)
            .ThenBy(x => x.CurrencyId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        foreach (var item in items)
            await LoadAuditNamesAsync(db, item, cancellationToken);

        return (items, total);
    }

    public async Task<CurrencyEntity?> GetByIdAsync(
        long currencyId,
        CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var item = await db.Currencies
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.CurrencyId == currencyId && x.IsDelete == 0,
                cancellationToken);

        if (item is null)
            return null;

        await LoadAuditNamesAsync(db, item, cancellationToken);
        return item;
    }

    public async Task<long> SaveAsync(
        CurrencyEntity currency,
        CancellationToken cancellationToken = default)
    {
        var permission = await GetPermissionAsync();

        if (currency.CurrencyId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มสกุลเงิน");

        if (currency.CurrencyId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขสกุลเงิน");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var code = currency.CurrencyCode?.Trim() ?? string.Empty;
        var nameThai = currency.NameThai?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("กรุณาระบุรหัสสกุลเงิน");

        if (string.IsNullOrWhiteSpace(nameThai))
            throw new InvalidOperationException("กรุณาระบุชื่อสกุลเงิน");

        if (currency.ExchangeRate < 0)
            throw new InvalidOperationException("อัตราแลกเปลี่ยนต้องมากกว่าหรือเท่ากับ 0");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var duplicate = await db.Currencies
                .AsNoTracking()
                .AnyAsync(
                    x => x.IsDelete == 0 &&
                         x.CurrencyId != currency.CurrencyId &&
                         x.CurrencyCode == code,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("รหัสสกุลเงินนี้มีอยู่แล้วในระบบ");

            currency.CurrencyCode = code;
            currency.NameThai = nameThai;
            currency.NameEng = currency.NameEng?.Trim();
            currency.Remark = currency.Remark?.Trim();

            var now = DateTime.Now;

            if (currency.CurrencyId == 0)
            {
                var id = (await db.Currencies
                    .MaxAsync(x => (long?)x.CurrencyId, cancellationToken) ?? 0) + 1;

                var entity = new CurrencyEntity
                {
                    CurrencyId = id,
                    CurrencyCode = currency.CurrencyCode,
                    NameThai = currency.NameThai,
                    NameEng = currency.NameEng,
                    Remark = currency.Remark,
                    ExchangeRate = currency.ExchangeRate,
                    IsInActive = currency.IsInActive,
                    IsDelete = 0,
                    CreateBy = currentUserId,
                    CreateTime = now
                };

                db.Currencies.Add(entity);
                await db.SaveChangesAsync(cancellationToken);
                currency.CurrencyId = id;
            }
            else
            {
                var entity = await db.Currencies
                    .FirstOrDefaultAsync(
                        x => x.CurrencyId == currency.CurrencyId && x.IsDelete == 0,
                        cancellationToken);

                if (entity is null)
                    throw new InvalidOperationException("ไม่พบข้อมูลสกุลเงินที่ต้องการแก้ไข");

                entity.CurrencyCode = currency.CurrencyCode;
                entity.NameThai = currency.NameThai;
                entity.NameEng = currency.NameEng;
                entity.Remark = currency.Remark;
                entity.ExchangeRate = currency.ExchangeRate;
                entity.IsInActive = currency.IsInActive;
                entity.ModifiedBy = currentUserId;
                entity.ModifiedTime = now;

                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return currency.CurrencyId;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteAsync(
        long currencyId,
        CancellationToken cancellationToken = default)
    {
        var permission = await GetPermissionAsync();

        if (!permission.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบสกุลเงิน");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await db.Currencies
            .FirstOrDefaultAsync(
                x => x.CurrencyId == currencyId && x.IsDelete == 0,
                cancellationToken);

        if (entity is null)
            return;

        entity.IsDelete = 1;
        entity.ModifiedBy = currentUserId;
        entity.ModifiedTime = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<MenuItemModel> GetPermissionAsync()
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลสกุลเงิน");
        return permission;
    }

    private async Task EnsurePermissionAsync() => _ = await GetPermissionAsync();

    private async Task LoadAuditNamesAsync(
        UBDbContext db,
        CurrencyEntity item,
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

        if (item.ModifiedBy.HasValue && item.ModifiedBy.Value > 0)
        {
            item.ModifiedByUserName = await db.AdminUsers
                .AsNoTracking()
                .Where(x => x.UserId == item.ModifiedBy.Value && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (item.ModifiedBy == item.CreateBy)
            item.ModifiedByUserName = item.CreateByUserName;
    }

    private async Task<long> GetCurrentUserIdAsync()
    {
        var state = await _authenticationStateProvider.GetAuthenticationStateAsync();
        var user = state.User;

        if (user.Identity?.IsAuthenticated != true)
            return 0;

        var value = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? user.FindFirst("UserId")?.Value;

        return long.TryParse(value, out var userId) ? userId : 0;
    }
}
