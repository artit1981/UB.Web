using UB.Web.Services.Tenancy;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Services.Common;
using UB.Web.Services.Master;
using UB.Web.Services.Position;

using EmployeeEntity = UB.Web.Data.Entities.Employee;
using FileAttachmentEntity = UB.Web.Data.Entities.FileAttachment;

namespace UB.Web.Services.Employee;

public sealed class EmployeeService : IEmployeeService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;
    private readonly IBasicMasterService _basicMasterService;
    private readonly IPositionService _positionService;

    public EmployeeService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService menuPermissionService,
        AuthenticationStateProvider authenticationStateProvider,
        IBasicMasterService basicMasterService,
        IPositionService positionService)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
        _basicMasterService = basicMasterService;
        _positionService = positionService;
    }

    public async Task<(IReadOnlyList<EmployeeEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync("/employee");
        if (permission is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าพนักงาน");
        page = Math.Max(1, page); pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Employees.AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0);
        if (!string.IsNullOrWhiteSpace(searchText)) { var keyword = searchText.Trim(); query = query.Where(x => (x.EmpCode ?? string.Empty).Contains(keyword) || (x.Firstname ?? string.Empty).Contains(keyword) || (x.LastName ?? string.Empty).Contains(keyword) || (x.NickName ?? string.Empty).Contains(keyword) || (x.FirstnameEng ?? string.Empty).Contains(keyword) || (x.LastNameEng ?? string.Empty).Contains(keyword)); }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.EmpCode).ThenBy(x => x.Firstname).ThenBy(x => x.LastName).ThenBy(x => x.EmpId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<EmployeeEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync("/employee");
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าพนักงาน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query = db.Employees.AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0);

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            searchText = searchText.Trim();
            query = query.Where(x =>
                (x.EmpCode ?? string.Empty).Contains(searchText) ||
                (x.Firstname ?? string.Empty).Contains(searchText) ||
                (x.LastName ?? string.Empty).Contains(searchText) ||
                (x.NickName ?? string.Empty).Contains(searchText) ||
                (x.FirstnameEng ?? string.Empty).Contains(searchText) ||
                (x.LastNameEng ?? string.Empty).Contains(searchText));
        }

        return await query
            .OrderBy(x => x.EmpCode)
            .ThenBy(x => x.Firstname)
            .ThenBy(x => x.LastName)
            .ToListAsync(cancellationToken);
    }

    public async Task<EmployeeEntity?> GetByIdAsync(
        long employeeId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync("/employee");
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าพนักงาน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var employee = await db.Employees
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.EmpId == employeeId && (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (employee is null)
            return null;

        if (employee.AddressId.HasValue && employee.AddressId.Value > 0)
        {
            employee.Address = await db.Addresses
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.AddressId == employee.AddressId.Value && (x.IsDelete ?? 0) == 0,
                    cancellationToken);
        }

        if (employee.HistoryId.HasValue && employee.HistoryId.Value > 0)
        {
            employee.History = await db.Set<History>()
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.HistoryId == employee.HistoryId.Value && (x.IsDelete ?? 0) == 0,
                    cancellationToken);
        }

        employee.Address ??= new Address { Country = "ไทย" };
        employee.History ??= new History();

        employee.Users = await db.AdminUsers
            .AsNoTracking()
            .Where(x => x.EmpId == employee.EmpId && (x.IsDelete ?? 0) == 0)
            .OrderBy(x => x.UserName)
            .ToListAsync(cancellationToken);

        await LoadAuditNamesAsync(db, employee, cancellationToken);

        return employee;
    }

    public async Task<IReadOnlyList<Province>> GetProvincesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.Provinces
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0 && (x.IsInActive ?? 0) == 0)
            .OrderBy(x => x.ProvinceName)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UB.Web.Models.Employee.EmployeeLookupOption>> GetPositionOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var items = await _positionService.GetListAsync(null, cancellationToken);
        return items
            .Where(x => (x.IsInActive ?? 0) == 0)
            .Select(x => new UB.Web.Models.Employee.EmployeeLookupOption
            {
                Id = x.PositionId,
                Code = x.Code,
                Name = x.NameThai
            })
            .ToList();
    }

    public async Task<IReadOnlyList<UB.Web.Models.Employee.EmployeeLookupOption>> GetEmpGroupOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var items = await _basicMasterService.GetListAsync("EmpGroup", true, cancellationToken);
        return items
            .Select(x => new UB.Web.Models.Employee.EmployeeLookupOption
            {
                Id = x.Id,
                Code = x.CodeThai,
                Name = x.CodeThai
            })
            .ToList();
    }

    public async Task<IReadOnlyList<UB.Web.Models.Employee.EmployeeLookupOption>> GetTerritoryOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT TerritoryID AS ID, TerritoryCode, NameThai " +
            "FROM Territory WHERE IsDelete = 0 AND IsInActive = 0 " +
            "ORDER BY TerritoryCode, NameThai";
        command.TenantScope(db);

        var result = new List<UB.Web.Models.Employee.EmployeeLookupOption>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new UB.Web.Models.Employee.EmployeeLookupOption
            {
                Id = Convert.ToInt64(reader["ID"]),
                Code = reader["TerritoryCode"] == DBNull.Value ? null : Convert.ToString(reader["TerritoryCode"]),
                Name = reader["NameThai"] == DBNull.Value ? null : Convert.ToString(reader["NameThai"])
            });
        }

        return result;
    }

    public async Task<IReadOnlyList<UB.Web.Models.Employee.EmployeeLookupOption>> GetPrefixThaiOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var items = await _basicMasterService.GetListAsync("Prefix", true, cancellationToken);
        return items.Select(x => new UB.Web.Models.Employee.EmployeeLookupOption
        {
            Id = x.Id, Code = x.CodeThai, Name = x.CodeThai
        }).ToList();
    }

    public async Task<IReadOnlyList<UB.Web.Models.Employee.EmployeeLookupOption>> GetPrefixEngOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var items = await _basicMasterService.GetListAsync("Prefix", true, cancellationToken);
        return items.Select(x => new UB.Web.Models.Employee.EmployeeLookupOption
        {
            Id = x.Id, Code = x.CodeEng, Name = x.CodeEng
        }).ToList();
    }

    public async Task<long> SaveAsync(
        EmployeeEntity employee,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync("/employee");
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าพนักงาน");

        if (employee.EmpId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มพนักงาน");

        if (employee.EmpId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขพนักงาน");

        employee.EmpCode = employee.EmpCode?.Trim();
        employee.Title = employee.Title?.Trim();
        employee.Firstname = employee.Firstname?.Trim();
        employee.LastName = employee.LastName?.Trim();
        employee.NickName = employee.NickName?.Trim();
        employee.TitleEng = employee.TitleEng?.Trim();
        employee.FirstnameEng = employee.FirstnameEng?.Trim();
        employee.LastNameEng = employee.LastNameEng?.Trim();
        employee.WorkingStatus = employee.WorkingStatus?.Trim();
        employee.Remark = employee.Remark?.Trim();

        if (string.IsNullOrWhiteSpace(employee.EmpCode))
            throw new InvalidOperationException("กรุณาระบุรหัสพนักงาน");

        if (string.IsNullOrWhiteSpace(employee.Firstname))
            throw new InvalidOperationException("กรุณาระบุชื่อพนักงาน");

        var userId = await GetCurrentUserIdAsync();
        var now = DateTime.Now;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var duplicate = await db.Employees
                .AsNoTracking()
                .AnyAsync(
                    x => x.EmpId != employee.EmpId &&
                         (x.IsDelete ?? 0) == 0 &&
                         x.EmpCode == employee.EmpCode,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("มีรหัสพนักงานนี้อยู่แล้ว");

            await SaveHistoryAsync(db, employee, cancellationToken);
            await SaveAddressAsync(db, employee, cancellationToken);

            if (employee.EmpId == 0)
            {
                employee.EmpId = (await db.Employees.MaxAsync(x => (long?)x.EmpId, cancellationToken) ?? 0) + 1;
                employee.IsDelete ??= 0;
                employee.IsInActive ??= 0;
                employee.CreateTime = now;
                employee.ModifiedTime = now;
                employee.CreateBy = userId;
                employee.ModifiedBy = userId;
                db.Employees.Add(employee);
            }
            else
            {
                var existing = await db.Employees.FirstOrDefaultAsync(
                    x => x.EmpId == employee.EmpId && (x.IsDelete ?? 0) == 0,
                    cancellationToken);

                if (existing is null)
                    throw new InvalidOperationException("ไม่พบข้อมูลพนักงาน");

                employee.CreateBy = existing.CreateBy;
                employee.CreateTime = existing.CreateTime;
                employee.ModifiedBy = userId;
                employee.ModifiedTime = now;
                employee.IsDelete = existing.IsDelete;

                db.Entry(existing).CurrentValues.SetValues(employee);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return employee.EmpId;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteAsync(
        long employeeId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync("/employee");
        if (permission is null || !permission.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบพนักงาน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var employee = await db.Employees.FirstOrDefaultAsync(
            x => x.EmpId == employeeId && (x.IsDelete ?? 0) == 0,
            cancellationToken);

        if (employee is null)
            throw new InvalidOperationException("ไม่พบข้อมูลพนักงาน");

        employee.IsDelete = 1;
        employee.ModifiedTime = DateTime.Now;
        employee.ModifiedBy = await GetCurrentUserIdAsync();

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SaveAddressAsync(
        UBDbContext db,
        EmployeeEntity employee,
        CancellationToken cancellationToken)
    {
        if (employee.Address is null)
            return;

        var address = employee.Address;

        if (address.AddressId == 0)
        {
            address.AddressId = (await db.Addresses.MaxAsync(x => (long?)x.AddressId, cancellationToken) ?? 0) + 1;
            address.IsDelete ??= 0;
            employee.AddressId = address.AddressId;
            db.Addresses.Add(address);
            return;
        }

        var existing = await db.Addresses.FirstOrDefaultAsync(
            x => x.AddressId == address.AddressId,
            cancellationToken);

        if (existing is null)
        {
            address.IsDelete ??= 0;
            db.Addresses.Add(address);
        }
        else
        {
            db.Entry(existing).CurrentValues.SetValues(address);
        }

        employee.AddressId = address.AddressId;
    }

    private static async Task SaveHistoryAsync(
        UBDbContext db,
        EmployeeEntity employee,
        CancellationToken cancellationToken)
    {
        var history = employee.History;
        if (history is null)
            return;

        if (history.HistoryId == 0)
        {
            history.HistoryId = (await db.Set<History>().MaxAsync(x => (long?)x.HistoryId, cancellationToken) ?? 0) + 1;
            history.IsDelete = 0;

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO History
                (HistoryID, ImageID, IdentityCard, IdentityCardIssueAt,
                 IdentityCardDate, IdentityCardExpire, Gender, BirthDate,
                 Height, Weight, BloodGroups, Race, Nationality, Religion,
                 TaxID, MaritalStatus, MaritalName, MilitaryStatus, IsDelete)
                VALUES
                ({history.HistoryId}, {history.ImageId}, {history.IdentityCard},
                 {history.IdentityCardIssueAt}, {history.IdentityCardDate},
                 {history.IdentityCardExpire}, {history.Gender}, {history.BirthDate},
                 {history.Height}, {history.Weight}, {history.BloodGroups},
                 {history.Race}, {history.Nationality}, {history.Religion},
                 {history.TaxId}, {history.MaritalStatus}, {history.MaritalName},
                 {history.MilitaryStatus}, {history.IsDelete})
                """, cancellationToken);
        }
        else
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE History SET
                    ImageID = {history.ImageId},
                    IdentityCard = {history.IdentityCard},
                    IdentityCardIssueAt = {history.IdentityCardIssueAt},
                    IdentityCardDate = {history.IdentityCardDate},
                    IdentityCardExpire = {history.IdentityCardExpire},
                    Gender = {history.Gender},
                    BirthDate = {history.BirthDate},
                    Height = {history.Height},
                    Weight = {history.Weight},
                    BloodGroups = {history.BloodGroups},
                    Race = {history.Race},
                    Nationality = {history.Nationality},
                    Religion = {history.Religion},
                    TaxID = {history.TaxId},
                    MaritalStatus = {history.MaritalStatus},
                    MaritalName = {history.MaritalName},
                    MilitaryStatus = {history.MilitaryStatus}
                WHERE HistoryID = {history.HistoryId}
                """, cancellationToken);
        }

        if (history.RemoveImage && history.ImageId.HasValue && history.ImageId.Value > 0)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM AttachFile WHERE FileID = {history.ImageId.Value}",
                cancellationToken);
            history.ImageId = null;
        }

        if (history.PendingImageData is { Length: > 0 })
        {
            if (history.ImageId.HasValue && history.ImageId.Value > 0)
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM AttachFile WHERE FileID = {history.ImageId.Value}",
                    cancellationToken);
            }

            var imageFileId = (await db.FileAttachments.MaxAsync(x => (long?)x.FileId, cancellationToken) ?? 0) + 1;
            db.FileAttachments.Add(new FileAttachmentEntity
            {
                FileId = imageFileId,
                RefId = history.HistoryId,
                RefTable = "History",
                FileName = history.PendingImageName ?? "history-photo",
                FileType = history.PendingImageType ?? "jpg",
                FileSize = history.PendingImageSize ?? Math.Round(history.PendingImageData.Length / 1024m, 2),
                FilePath = string.Empty,
                FileData = history.PendingImageData,
                CreateBy = null,
                CreateTime = DateTime.Now
            });

            history.ImageId = imageFileId;

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE History SET ImageID = {history.ImageId}
                WHERE HistoryID = {history.HistoryId}
                """, cancellationToken);
        }

        employee.HistoryId = history.HistoryId;
    }

    private static async Task LoadAuditNamesAsync(
        UBDbContext db,
        EmployeeEntity employee,
        CancellationToken cancellationToken)
    {
        var ids = new[] { employee.CreateBy, employee.ModifiedBy }
            .Where(x => x.HasValue && x.Value > 0)
            .Select(x => x!.Value)
            .Distinct()
            .ToList();

        foreach (var userId in ids)
        {
            var userName = await db.AdminUsers
                .AsNoTracking()
                .Where(x => x.UserId == userId && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);

            if (employee.CreateBy == userId)
                employee.CreateByUserName = userName;

            if (employee.ModifiedBy == userId)
                employee.ModifiedByUserName = userName;
        }

        if (employee.ModifiedBy == employee.CreateBy)
            employee.ModifiedByUserName = employee.CreateByUserName;
    }

    private async Task<long?> GetCurrentUserIdAsync()
    {
        var state = await _authenticationStateProvider.GetAuthenticationStateAsync();
        if (state.User.Identity?.IsAuthenticated != true)
            return null;

        var value = state.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? state.User.FindFirst("UserId")?.Value;

        return long.TryParse(value, out var userId) ? userId : null;
    }
}
