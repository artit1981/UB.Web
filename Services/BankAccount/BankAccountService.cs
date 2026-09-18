using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Models.Common;
using UB.Web.Services.Common;
using BankAccountEntity = UB.Web.Data.Entities.BankAccount;
using BankEntity = UB.Web.Data.Entities.Bank;
using CustomerLookupEntity = UB.Web.Data.Entities.CustomerLookup;
using NoteEntity = UB.Web.Data.Entities.Note;

namespace UB.Web.Services.BankAccount;

public sealed class BankAccountService : IBankAccountService
{
    private const string PermissionRoute = "/master/bank-account";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public BankAccountService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService menuPermissionService,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<(IReadOnlyList<BankAccountEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();

        page = Math.Max(1, page);
        pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query =
            from account in db.BankAccounts.AsNoTracking()
            join bank in db.Banks.AsNoTracking()
                on account.BankId equals bank.BankId into banks
            from bank in banks.DefaultIfEmpty()
            join customer in db.CustomerLookups.AsNoTracking()
                on account.CustomerId equals customer.CustomerId into customers
            from customer in customers.DefaultIfEmpty()
            where account.IsDelete == 0
            select new BankAccountEntity
            {
                BankAccountId = account.BankAccountId,
                BankId = account.BankId,
                CustomerId = account.CustomerId,
                BankAccountCode = account.BankAccountCode,
                BankAccountNo = account.BankAccountNo,
                Remark = account.Remark,
                IsInActive = account.IsInActive,
                IsDelete = account.IsDelete,
                CreateBy = account.CreateBy,
                CreateTime = account.CreateTime,
                ModifiedBy = account.ModifiedBy,
                ModifiedTime = account.ModifiedTime,
                BankCode = bank != null ? bank.BankCode : null,
                BankNameThai = bank != null ? bank.NameThai : null,
                CustomerName = customer == null
                    ? null
                    : (customer.CompanyName ?? "") == ""
                        ? ((customer.Title ?? "") + (customer.Firstname ?? "") + " " + (customer.LastName ?? "")).Trim()
                        : customer.CompanyName
            };

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.BankAccountCode ?? "").Contains(keyword) ||
                (x.BankAccountNo ?? "").Contains(keyword) ||
                (x.BankCode ?? "").Contains(keyword) ||
                (x.BankNameThai ?? "").Contains(keyword) ||
                (x.CustomerName ?? "").Contains(keyword));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(x => x.BankAccountCode)
            .ThenBy(x => x.BankAccountNo)
            .ThenBy(x => x.BankAccountId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        foreach (var item in items)
            await LoadAuditNamesAsync(db, item, cancellationToken);

        return (items, total);
    }

    public async Task<BankAccountEntity?> GetByIdAsync(
        long bankAccountId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var item = await db.BankAccounts.AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.BankAccountId == bankAccountId && x.IsDelete == 0,
                cancellationToken);

        if (item is null)
            return null;

        await LoadDisplayNamesAsync(db, item, cancellationToken);
        await LoadAuditNamesAsync(db, item, cancellationToken);

        return item;
    }

    public async Task<IReadOnlyList<BankEntity>> GetBanksAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.Banks.AsNoTracking()
            .Where(x => x.IsDelete == 0 && x.IsInActive == 0)
            .OrderBy(x => x.BankCode)
            .ThenBy(x => x.NameThai)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CustomerLookupEntity>> GetCustomersAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.CustomerLookups.AsNoTracking()
            .OrderBy(x => x.CompanyName)
            .ThenBy(x => x.Firstname)
            .ThenBy(x => x.LastName)
            .ThenBy(x => x.CustomerId)
            .ToListAsync(cancellationToken);
    }

    public async Task<long> SaveAsync(
        BankAccountEntity bankAccount,
        CancellationToken cancellationToken = default)
    {
        var permission = await GetPermissionAsync();

        if (bankAccount.BankAccountId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มบัญชีธนาคาร");

        if (bankAccount.BankAccountId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขบัญชีธนาคาร");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var code = bankAccount.BankAccountCode?.Trim() ?? string.Empty;
        var accountNo = bankAccount.BankAccountNo?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("กรุณาระบุรหัสบัญชี");

        if (string.IsNullOrWhiteSpace(accountNo))
            throw new InvalidOperationException("กรุณาระบุชื่อบัญชี");

        if (bankAccount.BankId <= 0)
            throw new InvalidOperationException("กรุณาระบุธนาคาร");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            // Matches legacy BankAccountDAO.CheckExist(): code is unique
            // among non-deleted records, independent of bank/customer.
            var duplicate = await db.BankAccounts.AsNoTracking()
                .AnyAsync(
                    x => x.IsDelete == 0 &&
                         x.BankAccountId != bankAccount.BankAccountId &&
                         x.BankAccountCode == code,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("รหัสบัญชีนี้มีอยู่แล้วในระบบ");

            var bankExists = await db.Banks.AsNoTracking()
                .AnyAsync(
                    x => x.BankId == bankAccount.BankId &&
                         x.IsDelete == 0,
                    cancellationToken);

            if (!bankExists)
                throw new InvalidOperationException("ไม่พบธนาคารที่เลือก");

            bankAccount.BankAccountCode = code;
            bankAccount.BankAccountNo = accountNo;
            bankAccount.Remark = bankAccount.Remark?.Trim();

            var now = DateTime.Now;

            if (bankAccount.BankAccountId == 0)
            {
                var id = (await db.BankAccounts
                    .MaxAsync(x => (long?)x.BankAccountId, cancellationToken) ?? 0) + 1;

                var entity = new BankAccountEntity
                {
                    BankAccountId = id,
                    BankId = bankAccount.BankId,
                    CustomerId = bankAccount.CustomerId,
                    BankAccountCode = code,
                    BankAccountNo = accountNo,
                    Remark = bankAccount.Remark,
                    IsInActive = bankAccount.IsInActive,
                    IsDelete = 0,
                    CreateBy = currentUserId,
                    CreateTime = now
                };

                db.BankAccounts.Add(entity);
                await db.SaveChangesAsync(cancellationToken);
                bankAccount.BankAccountId = id;
            }
            else
            {
                var entity = await db.BankAccounts
                    .FirstOrDefaultAsync(
                        x => x.BankAccountId == bankAccount.BankAccountId &&
                             x.IsDelete == 0,
                        cancellationToken);

                if (entity is null)
                    throw new InvalidOperationException("ไม่พบข้อมูลบัญชีธนาคารที่ต้องการแก้ไข");

                entity.BankId = bankAccount.BankId;
                entity.CustomerId = bankAccount.CustomerId;
                entity.BankAccountCode = code;
                entity.BankAccountNo = accountNo;
                entity.Remark = bankAccount.Remark;
                entity.IsInActive = bankAccount.IsInActive;
                entity.ModifiedBy = currentUserId;
                entity.ModifiedTime = now;

                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return bankAccount.BankAccountId;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<long> SaveWithNotesAsync(
        BankAccountEntity bankAccount,
        IReadOnlyList<NoteEntity> notes,
        CancellationToken cancellationToken = default)
    {
        var permission = await GetPermissionAsync();

        if (bankAccount.BankAccountId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มบัญชีธนาคาร");

        if (bankAccount.BankAccountId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขบัญชีธนาคาร");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var code = bankAccount.BankAccountCode?.Trim() ?? string.Empty;
        var accountNo = bankAccount.BankAccountNo?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("กรุณาระบุรหัสบัญชี");
        if (string.IsNullOrWhiteSpace(accountNo))
            throw new InvalidOperationException("กรุณาระบุชื่อบัญชี");
        if (bankAccount.BankId <= 0)
            throw new InvalidOperationException("กรุณาระบุธนาคาร");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var duplicate = await db.BankAccounts.AsNoTracking()
                .AnyAsync(x => x.IsDelete == 0 &&
                               x.BankAccountId != bankAccount.BankAccountId &&
                               x.BankAccountCode == code, cancellationToken);
            if (duplicate)
                throw new InvalidOperationException("รหัสบัญชีนี้มีอยู่แล้วในระบบ");

            var bankExists = await db.Banks.AsNoTracking()
                .AnyAsync(x => x.BankId == bankAccount.BankId && x.IsDelete == 0, cancellationToken);
            if (!bankExists)
                throw new InvalidOperationException("ไม่พบธนาคารที่เลือก");

            bankAccount.BankAccountCode = code;
            bankAccount.BankAccountNo = accountNo;
            bankAccount.Remark = bankAccount.Remark?.Trim();

            var now = DateTime.Now;
            if (bankAccount.BankAccountId == 0)
            {
                var id = (await db.BankAccounts.MaxAsync(x => (long?)x.BankAccountId, cancellationToken) ?? 0) + 1;
                db.BankAccounts.Add(new BankAccountEntity
                {
                    BankAccountId = id, BankId = bankAccount.BankId, CustomerId = bankAccount.CustomerId,
                    BankAccountCode = code, BankAccountNo = accountNo, Remark = bankAccount.Remark,
                    IsInActive = bankAccount.IsInActive, IsDelete = 0, CreateBy = currentUserId, CreateTime = now
                });
                bankAccount.BankAccountId = id;
            }
            else
            {
                var entity = await db.BankAccounts.FirstOrDefaultAsync(
                    x => x.BankAccountId == bankAccount.BankAccountId && x.IsDelete == 0, cancellationToken);
                if (entity is null)
                    throw new InvalidOperationException("ไม่พบข้อมูลบัญชีธนาคารที่ต้องการแก้ไข");

                entity.BankId = bankAccount.BankId;
                entity.CustomerId = bankAccount.CustomerId;
                entity.BankAccountCode = code;
                entity.BankAccountNo = accountNo;
                entity.Remark = bankAccount.Remark;
                entity.IsInActive = bankAccount.IsInActive;
                entity.ModifiedBy = currentUserId;
                entity.ModifiedTime = now;
            }

            // Legacy SaveData commits BankAccount and Note in the same SQL transaction.
            var existingNotes = await db.Notes
                .Where(x => x.RefTable == "BankAccount" && x.RefId == bankAccount.BankAccountId)
                .ToListAsync(cancellationToken);
            var incomingIds = notes.Where(x => x.NoteId > 0).Select(x => x.NoteId).ToHashSet();
            foreach (var row in existingNotes.Where(x => !incomingIds.Contains(x.NoteId)))
                db.Notes.Remove(row);

            var seq = 1;
            foreach (var note in notes)
            {
                var description = note.Description?.Trim();
                if (string.IsNullOrWhiteSpace(description))
                    continue;

                if (note.NoteId > 0)
                {
                    var entity = existingNotes.FirstOrDefault(x => x.NoteId == note.NoteId);
                    if (entity is null)
                        continue;
                    entity.Description = description;
                    entity.Seq = seq++;
                    entity.CreateBy = currentUserId;
                    entity.CreateTime = now;
                }
                else
                {
                    var noteId = (await db.Notes.MaxAsync(x => (long?)x.NoteId, cancellationToken) ?? 0) + 1;
                    db.Notes.Add(new NoteEntity
                    {
                        NoteId = noteId, RefId = bankAccount.BankAccountId, RefTable = "BankAccount",
                        Description = description, CreateBy = currentUserId, CreateTime = now, Seq = seq++
                    });
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return bankAccount.BankAccountId;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteAsync(
        long bankAccountId, CancellationToken cancellationToken = default)
    {
        var permission = await GetPermissionAsync();

        if (!permission.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบบัญชีธนาคาร");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await db.BankAccounts
            .FirstOrDefaultAsync(
                x => x.BankAccountId == bankAccountId && x.IsDelete == 0,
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
            throw new UnauthorizedAccessException(
                "คุณไม่มีสิทธิ์เข้าใช้งานหน้าบัญชีธนาคาร");

        return permission;
    }

    private async Task EnsurePermissionAsync()
        => _ = await GetPermissionAsync();

    private static async Task LoadDisplayNamesAsync(
        UBDbContext db,
        BankAccountEntity item,
        CancellationToken cancellationToken)
    {
        item.BankCode = await db.Banks.AsNoTracking()
            .Where(x => x.BankId == item.BankId && x.IsDelete == 0)
            .Select(x => x.BankCode)
            .FirstOrDefaultAsync(cancellationToken);

        item.BankNameThai = await db.Banks.AsNoTracking()
            .Where(x => x.BankId == item.BankId && x.IsDelete == 0)
            .Select(x => x.NameThai)
            .FirstOrDefaultAsync(cancellationToken);

        var customer = await db.CustomerLookups.AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.CustomerId == item.CustomerId,
                cancellationToken);

        if (customer is not null)
        {
            item.CustomerName = string.IsNullOrWhiteSpace(customer.CompanyName)
                ? $"{customer.Title}{customer.Firstname} {customer.LastName}".Trim()
                : customer.CompanyName;
        }
    }

    private static async Task LoadAuditNamesAsync(
        UBDbContext db,
        BankAccountEntity item,
        CancellationToken cancellationToken)
    {
        if (item.CreateBy.HasValue && item.CreateBy.Value > 0)
        {
            item.CreateByUserName = await db.AdminUsers.AsNoTracking()
                .Where(x => x.UserId == item.CreateBy.Value &&
                            (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (item.ModifiedBy.HasValue && item.ModifiedBy.Value > 0)
        {
            item.ModifiedByUserName = await db.AdminUsers.AsNoTracking()
                .Where(x => x.UserId == item.ModifiedBy.Value &&
                            (x.IsDelete ?? 0) == 0)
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
