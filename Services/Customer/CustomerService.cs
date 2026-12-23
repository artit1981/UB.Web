using UB.Web.Services.Tenancy;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using CustomerEntity = UB.Web.Data.Entities.Customer;
using NoteEntity = UB.Web.Data.Entities.Note;
using FileAttachmentEntity = UB.Web.Data.Entities.FileAttachment;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.Customer;

public sealed class CustomerService : ICustomerService
{
    private const string AccountsType = "Accounts";
    private const string ContactsType = "Contacts";
    private const string AgencyType = "Agency";          // เจ้าหนี้ (suppliers) – same Customer table, MasterType 47

    // Legacy MasterType / RunningFormat MenuID: Contacts = 26, Accounts = 27
    private static string Norm(string? type) => string.Equals(type, ContactsType, StringComparison.OrdinalIgnoreCase) ? ContactsType : string.Equals(type, AgencyType, StringComparison.OrdinalIgnoreCase) ? AgencyType : AccountsType;
    private static string RouteOf(string type) => type == AgencyType ? "/agency" : "/customer";   // companies and people are one screen now
    private static long MenuIdOf(string type) => type == ContactsType ? 26 : type == AgencyType ? 47 : 27;
    private static string TypeLabel(string type) => type == ContactsType ? "ผู้ติดต่อ" : type == AgencyType ? "เจ้าหนี้" : "ลูกค้า";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly AuthenticationStateProvider _auth;
    private readonly ICurrentMenuPermissionService _permission;

    private readonly UB.Web.Services.Subscription.ISubscriptionService _subscription;

    public CustomerService(IDbContextFactory<UBDbContext> dbFactory, AuthenticationStateProvider auth, ICurrentMenuPermissionService permission, UB.Web.Services.Subscription.ISubscriptionService subscription)
    { _dbFactory = dbFactory; _auth = auth; _permission = permission; _subscription = subscription; }

    public async Task<(IReadOnlyList<CustomerEntity> Items, int TotalCount)> GetPageAsync(string? searchText, int page, int pageSize, string customerType = "Accounts", CancellationToken cancellationToken = default)
    {
        var both = string.Equals(customerType, "Both", StringComparison.OrdinalIgnoreCase);   // companies + people on one list
        var type = both ? AccountsType : Norm(customerType);
        page = Math.Max(1, page); pageSize = pageSize is 25 or 50 or 100 or 200 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var q = db.Set<CustomerEntity>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && (both ? (x.CustomerType == AccountsType || x.CustomerType == ContactsType) : x.CustomerType == type));
        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var s = searchText.Trim();
            q = both || type == ContactsType
                ? q.Where(x => (x.CustomerCode ?? "").Contains(s) || (x.Firstname ?? "").Contains(s) || (x.LastName ?? "").Contains(s) || (x.CompanyName ?? "").Contains(s) || (x.Branch ?? "").Contains(s))
                : q.Where(x => (x.CustomerCode ?? "").Contains(s) || (x.CompanyName ?? "").Contains(s) || (x.Branch ?? "").Contains(s));
        }
        var total = await q.CountAsync(cancellationToken);
        var items = await q.OrderBy(x => x.CustomerCode).ThenBy(x => x.CustomerId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<CustomerEntity?> GetByIdAsync(long customerId, string customerType = "Accounts", CancellationToken cancellationToken = default)
    {
        var both = string.Equals(customerType, "Both", StringComparison.OrdinalIgnoreCase);
        var type = both ? AccountsType : Norm(customerType);
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var c = await db.Set<CustomerEntity>().AsNoTracking().FirstOrDefaultAsync(x => x.CustomerId == customerId && (x.IsDelete ?? 0) == 0 && (both ? (x.CustomerType == AccountsType || x.CustomerType == ContactsType) : x.CustomerType == type), cancellationToken);
        if (c is null) return null;
        type = Norm(c.CustomerType);
        c.Address = c.AddressId.GetValueOrDefault() > 0 ? await db.Addresses.AsNoTracking().FirstOrDefaultAsync(x => x.AddressId == c.AddressId, cancellationToken) : new Address();
        c.ShippingAddress = c.AddressIdShip.GetValueOrDefault() > 0 ? await db.Addresses.AsNoTracking().FirstOrDefaultAsync(x => x.AddressId == c.AddressIdShip, cancellationToken) : new Address();
        c.History = c.HistoryId.GetValueOrDefault() > 0 ? await db.Set<History>().AsNoTracking().FirstOrDefaultAsync(x => x.HistoryId == c.HistoryId, cancellationToken) : new History();
        c.Notes = await db.Notes.AsNoTracking().Where(x => x.RefTable == type && x.RefId == customerId).OrderBy(x => x.Seq).ThenBy(x => x.NoteId).ToListAsync(cancellationToken);
        await LoadUserNamesAsync(db, c, cancellationToken);
        return c;
    }

    private static async Task LoadUserNamesAsync(UBDbContext db, CustomerEntity c, CancellationToken ct)
    {
        if (c.CreateBy.GetValueOrDefault() > 0) c.CreateByUserName = (await db.AdminUsers.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == c.CreateBy, ct))?.UserName;
        if (c.ModifiedBy.GetValueOrDefault() > 0) c.ModifiedByUserName = (await db.AdminUsers.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == c.ModifiedBy, ct))?.UserName;
    }

    public async Task<string?> GetNextCodeAsync(string customerType = "Accounts", CancellationToken cancellationToken = default)
    {
        var type = Norm(customerType);
        if (type == ContactsType) type = AccountsType;   // people and companies share the Accounts code format and sequence
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        // Legacy keys RunningFormat by MenuID (MasterType); fall back to the menu display name.
        var menuId = MenuIdOf(type);
        var format = await db.RunningFormats.AsNoTracking().FirstOrDefaultAsync(x => x.MenuId == menuId, cancellationToken)
            ?? await db.RunningFormats.AsNoTracking().FirstOrDefaultAsync(x => type == ContactsType
                ? (x.MenuDisplay ?? "").Contains("Contact") || (x.MenuDisplay ?? "").Contains("ผู้ติดต่อ")
                : type == AgencyType ? (x.MenuDisplay ?? "").Contains("Agency") || (x.MenuDisplay ?? "").Contains("เจ้าหนี้")
                : (x.MenuDisplay ?? "").Contains("Account") || (x.MenuDisplay ?? "").Contains("ลูกค้า"), cancellationToken);
        if (format is null) return await NextNumericCodeAsync(db, type, cancellationToken);
        var width = Math.Clamp(format.RunningCount.GetValueOrDefault(), 1, 10);
        var codes = await db.Set<CustomerEntity>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && (type == AccountsType ? (x.CustomerType == AccountsType || x.CustomerType == ContactsType) : x.CustomerType == type) && x.CustomerCode != null).Select(x => x.CustomerCode!).ToListAsync(cancellationToken);
        long last = 0;
        if (format.IsReset != 1) foreach (var code in codes) if (code.Length >= width && long.TryParse(code[^width..], NumberStyles.None, CultureInfo.InvariantCulture, out var n)) last = Math.Max(last, n);
        var prefix = string.Equals(format.FormatFront, "None", StringComparison.OrdinalIgnoreCase) ? "" : format.FormatFront ?? "";
        if (!string.Equals(format.FormatDate, "None", StringComparison.OrdinalIgnoreCase)) prefix += DateTime.Now.ToString((format.FormatDate ?? "").Replace("mm", "MM", StringComparison.Ordinal), CultureInfo.GetCultureInfo(string.Equals(format.FormatYear, "TH", StringComparison.OrdinalIgnoreCase) ? "th-TH" : "en-US"));
        if (!string.Equals(format.FormatMidle, "None", StringComparison.OrdinalIgnoreCase)) prefix += format.FormatMidle ?? "";
        return prefix + (last + 1).ToString(new string('0', width), CultureInfo.InvariantCulture);
    }
    private static async Task<string> NextNumericCodeAsync(UBDbContext db, string type, CancellationToken ct)
    {
        var codes = await db.Set<CustomerEntity>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && (type == AccountsType ? (x.CustomerType == AccountsType || x.CustomerType == ContactsType) : x.CustomerType == type) && x.CustomerCode != null).Select(x => x.CustomerCode!).ToListAsync(ct);
        long last = 0; foreach (var code in codes) if (long.TryParse(code, out var n)) last = Math.Max(last, n); return (last + 1).ToString("000000", CultureInfo.InvariantCulture);
    }

    /// <summary>Suppliers (CustomerType = Agency) for purchase documents.</summary>
    public async Task<IReadOnlyList<CustomerLookupOption>> GetAgencyOptionsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Set<CustomerEntity>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && (x.IsInActive ?? 0) == 0 && x.CustomerType == AgencyType)
            .OrderBy(x => x.CustomerCode)
            .Select(x => new CustomerLookupOption { Id = x.CustomerId, Text = (x.CustomerCode ?? "") + " - " + (x.CompanyName ?? "") }).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetCustomerOptionsAsync(bool contactsOnly = false, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var q = db.Set<CustomerEntity>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && (contactsOnly ? x.CustomerType == "Contacts" : (x.CustomerType == "Accounts" || x.CustomerType == "Contacts")));
        return await q.OrderBy(x => x.CustomerCode).Select(x => new CustomerLookupOption { Id = x.CustomerId, Text = (x.CustomerCode ?? "") + " - " + ((x.CompanyName ?? "") == "" ? ((x.Title ?? "") + (x.Firstname ?? "") + " " + (x.LastName ?? "")) : x.CompanyName) }).ToListAsync(cancellationToken);
    }
    public async Task<IReadOnlyList<CustomerLookupOption>> GetCompanyOptionsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Set<CustomerEntity>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && x.CustomerType == AccountsType)
            .OrderBy(x => x.CustomerCode).Select(x => new CustomerLookupOption { Id = x.CustomerId, Text = (x.CustomerCode ?? "") + " - " + (x.CompanyName ?? "") }).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CustomerEntity>> GetPeopleOfAsync(long companyId, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Set<CustomerEntity>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && x.CustomerType == ContactsType && x.CompanyRelateId == companyId)
            .OrderBy(x => x.CustomerCode).ToListAsync(cancellationToken);
    }

    public Task<IReadOnlyList<CustomerLookupOption>> GetContactOptionsAsync(CancellationToken cancellationToken = default) => GetCustomerOptionsAsync(true, cancellationToken);

    public async Task<IReadOnlyList<Province>> GetProvincesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Provinces.AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && (x.IsInActive ?? 0) == 0).OrderBy(x => x.ProvinceName).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetGenericOptionsAsync(string tableName, CancellationToken cancellationToken = default)
    {
        // CreditRule is a UI/business name in the legacy form, but the legacy
        // lookup is CreditRole (see ucCreditInfo.SetComboCreditRole /
        // SetLookUpCreditRole). It is not a BasicMaster table and therefore
        // must not be queried as SELECT MasterID, CodeThai, CodeEng FROM CreditRule.
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var cn = db.Database.GetDbConnection();
        await cn.OpenAsync(cancellationToken);

        if (string.Equals(tableName, "CreditRule", StringComparison.OrdinalIgnoreCase))
        {
            await using var cmd = cn.CreateCommand();
            cmd.CommandText = "SELECT CreditRoleID, CreditRoleCode, NameThai, CreditDay FROM CreditRole WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY CreditRoleCode";
            cmd.TenantScope(db);
            var result = new List<CustomerLookupOption>();
            await using var rd = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await rd.ReadAsync(cancellationToken))
            {
                var code = rd[1]?.ToString() ?? string.Empty;
                var name = rd[2]?.ToString() ?? string.Empty;
                var days = rd[3] == DBNull.Value ? string.Empty : $" ({rd[3]})";
                result.Add(new CustomerLookupOption { Id = Convert.ToInt64(rd[0]), Text = $"{code} - {name}{days}" });
            }
            return result;
        }

        if (string.Equals(tableName, "CreditGroup", StringComparison.OrdinalIgnoreCase))
        {
            await using var cmd = cn.CreateCommand();
            cmd.CommandText = "SELECT CreditGroupID, CreditGroupCode, NameThai, CreditAmount FROM CreditGroup WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY CreditGroupCode";
            cmd.TenantScope(db);
            var result = new List<CustomerLookupOption>();
            await using var rd = await cmd.ExecuteReaderAsync(cancellationToken);
            while (await rd.ReadAsync(cancellationToken))
            {
                var code = rd[1]?.ToString() ?? string.Empty;
                var name = rd[2]?.ToString() ?? string.Empty;
                var amount = rd[3] == DBNull.Value ? string.Empty : $" ({rd[3]})";
                result.Add(new CustomerLookupOption { Id = Convert.ToInt64(rd[0]), Text = $"{code} - {name}{amount}" });
            }
            return result;
        }

        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "CriterionPrice", "CompanyType", "IndustryType", "BusinessType", "Source", "CustomerZone", "CustomerGroup", "Prefix" };
        if (!allowed.Contains(tableName)) throw new ArgumentException("ไม่รองรับ master นี้", nameof(tableName));

        // These are Basic Master tables, so their schema follows BasicMasterCatalog.
        var definition = UB.Web.Services.Master.BasicMasterCatalog.TryGet(tableName, out var d) ? d : null;
        if (definition is null) throw new InvalidOperationException($"ยังไม่พบ BasicMasterCatalog สำหรับ {tableName}");

        await using var cmdGeneric = cn.CreateCommand();
        cmdGeneric.CommandText = $"SELECT MasterID, CodeThai, CodeEng FROM {definition.TableName} WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY CodeThai";
        cmdGeneric.TenantScope(db);
        var genericResult = new List<CustomerLookupOption>();
        await using var genericReader = await cmdGeneric.ExecuteReaderAsync(cancellationToken);
        while (await genericReader.ReadAsync(cancellationToken))
        {
            var thai = genericReader[1]?.ToString() ?? string.Empty;
            var eng = genericReader[2]?.ToString() ?? string.Empty;
            genericResult.Add(new CustomerLookupOption { Id = Convert.ToInt64(genericReader[0]), Text = string.IsNullOrWhiteSpace(thai) ? eng : thai });
        }
        return genericResult;
    }

    public async Task<long> SaveAsync(CustomerEntity c, CancellationToken cancellationToken = default)
    {
        var type = Norm(c.CustomerType); var label = TypeLabel(type);
        var p = await _permission.GetAsync(RouteOf(type)); if (p is null) throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์เข้าใช้งานหน้า{label}");
        if (c.CustomerId == 0 && !p.CanAdd) throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์เพิ่ม{label}");
        if (c.CustomerId != 0 && !p.CanEdit) throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์แก้ไข{label}");
        if (c.CustomerId == 0 && type != AgencyType) await _subscription.EnsureCanAddAsync("Customer", 1, cancellationToken);   // plan limit (trial = 10 customers)
        var uid = await CurrentUserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken); await using var tr = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            c.CustomerType = type; c.CustomerCode = c.CustomerCode?.Trim(); c.CompanyName = c.CompanyName?.Trim(); c.Firstname = c.Firstname?.Trim(); c.LastName = c.LastName?.Trim(); c.Title = c.Title?.Trim(); c.Position = c.Position?.Trim(); c.Remark = c.Remark?.Trim();
            if (string.IsNullOrWhiteSpace(c.CustomerCode)) throw new InvalidOperationException("กรุณาระบุรหัสลูกค้า");
            // Legacy: Accounts require company name, Contacts require first name.
            if (type == ContactsType ? string.IsNullOrWhiteSpace(c.Firstname) : string.IsNullOrWhiteSpace(c.CompanyName)) throw new InvalidOperationException("กรุณาระบุชื่อลูกค้า");
            if (c.CreditRuleId.GetValueOrDefault() <= 0) throw new InvalidOperationException("กรุณาระบุกฎเครดิต");
            if (c.VatTypeId.GetValueOrDefault() <= 0) throw new InvalidOperationException("กรุณาระบุรูปแบบภาษี");
            if (c.CurrencyId.GetValueOrDefault() <= 0) throw new InvalidOperationException("กรุณาระบุสกุลเงิน");
            var duplicate = await db.Set<CustomerEntity>().AnyAsync(x => (x.IsDelete ?? 0) == 0 && (type == AgencyType ? x.CustomerType == AgencyType : x.CustomerType != AgencyType) && x.CustomerCode == c.CustomerCode && x.CustomerId != c.CustomerId, cancellationToken); if (duplicate) throw new InvalidOperationException("มีรหัสลูกค้านี้อยู่แล้ว");
            c.IsQuick = "No"; c.IsDelete = c.IsDelete ?? 0; c.EmpId = c.EmpId.GetValueOrDefault() > 0 ? c.EmpId : uid; c.LeadStatus = c.LeadStatus ?? "New"; c.EsttablishedDate ??= DateTime.Now;
            c.AddressId = await SaveAddressAsync(db, c.Address, c.AddressId, cancellationToken); c.AddressIdShip = await SaveAddressAsync(db, c.ShippingAddress, c.AddressIdShip, cancellationToken);
            c.HistoryId = await SaveHistoryAsync(db, c.History, c.HistoryId, cancellationToken);
            if (c.History is not null && c.HistoryId.GetValueOrDefault() > 0)
            {
                if (c.History.RemoveImage && c.History.ImageId.GetValueOrDefault() > 0)
                {
                    await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM AttachFile WHERE FileID = {c.History.ImageId.Value}", cancellationToken);
                    c.History.ImageId = null;
                }
                if (c.History.PendingImageData is { Length: > 0 })
                {
                    if (c.History.ImageId.GetValueOrDefault() > 0)
                        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM AttachFile WHERE FileID = {c.History.ImageId.Value}", cancellationToken);
                    var imageId = (await db.FileAttachments.MaxAsync(x => (long?)x.FileId, cancellationToken) ?? 0) + 1;
                    db.FileAttachments.Add(new FileAttachmentEntity { FileId = imageId, RefId = c.HistoryId.Value, RefTable = "History", FileName = c.History.PendingImageName ?? "history-photo", FileType = c.History.PendingImageType ?? "jpg", FileSize = c.History.PendingImageSize ?? Math.Round(c.History.PendingImageData.Length / 1024m, 2), FilePath = string.Empty, FileData = c.History.PendingImageData, CreateBy = uid, CreateTime = DateTime.Now });
                    c.History.ImageId = imageId;
                    await db.SaveChangesAsync(cancellationToken);
                    await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE History SET ImageID = {imageId} WHERE HistoryID = {c.HistoryId.Value}", cancellationToken);
                }
            }
            var now = DateTime.Now;
            if (c.CustomerId == 0) { c.CustomerId = (await db.Set<CustomerEntity>().MaxAsync(x => (long?)x.CustomerId, cancellationToken) ?? 0) + 1; c.CreateBy = uid; c.CreateTime = now; db.Set<CustomerEntity>().Add(c); }
            else { var entity = await db.Set<CustomerEntity>().FirstOrDefaultAsync(x => x.CustomerId == c.CustomerId, cancellationToken) ?? throw new InvalidOperationException("ไม่พบข้อมูลลูกค้า"); c.CreateBy = entity.CreateBy; c.CreateTime = entity.CreateTime; c.ModifiedBy = uid; c.ModifiedTime = now; db.Entry(entity).CurrentValues.SetValues(c); }
            await db.SaveChangesAsync(cancellationToken);
            await SaveNotesAsync(db, type, c.CustomerId, c.Notes, uid, now, cancellationToken);
            await tr.CommitAsync(cancellationToken); return c.CustomerId;
        }
        catch { await tr.RollbackAsync(cancellationToken); throw; }
    }

    private static async Task<long> SaveAddressAsync(UBDbContext db, Address? address, long? id, CancellationToken ct)
    {
        address ??= new Address();
        if (id.GetValueOrDefault() <= 0) { id = (await db.Addresses.MaxAsync(x => (long?)x.AddressId, ct) ?? 0) + 1; address.AddressId = id.Value; address.IsDelete = 0; db.Addresses.Add(address); }
        else { var e = await db.Addresses.FirstOrDefaultAsync(x => x.AddressId == id.Value, ct); if (e is null) { address.AddressId = id.Value; address.IsDelete = 0; db.Addresses.Add(address); } else db.Entry(e).CurrentValues.SetValues(address); }
        // flush now: the next call (shipping address) computes MAX+1 from the database and must see this row
        await db.SaveChangesAsync(ct);
        return id.Value;
    }
    private static async Task<long> SaveHistoryAsync(UBDbContext db, History? h, long? id, CancellationToken ct)
    {
        if (h is null) return id.GetValueOrDefault();
        var isNew = id.GetValueOrDefault() <= 0;
        if (isNew) { id = (await db.Set<History>().MaxAsync(x => (long?)x.HistoryId, ct) ?? 0) + 1; h.HistoryId = id.Value; h.IsDelete = 0; }
        var conn = db.Database.GetDbConnection();
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        cmd.CommandText = isNew
            ? "INSERT INTO History (HistoryID,ImageID,IdentityCard,IdentityCardIssueAt,IdentityCardDate,IdentityCardExpire,Gender,BirthDate,Height,Weight,BloodGroups,Race,Nationality,Religion,TaxID,MaritalStatus,MaritalName,MilitaryStatus,IsDelete) VALUES (@ID,@ImageID,@IdentityCard,@Issue,@Date,@Expire,@Gender,@Birth,@Height,@Weight,@Blood,@Race,@Nationality,@Religion,@TaxID,@MaritalStatus,@MaritalName,@MilitaryStatus,0)"
            : "UPDATE History SET ImageID=@ImageID,IdentityCard=@IdentityCard,IdentityCardIssueAt=@Issue,IdentityCardDate=@Date,IdentityCardExpire=@Expire,Gender=@Gender,BirthDate=@Birth,Height=@Height,Weight=@Weight,BloodGroups=@Blood,Race=@Race,Nationality=@Nationality,Religion=@Religion,TaxID=@TaxID,MaritalStatus=@MaritalStatus,MaritalName=@MaritalName,MilitaryStatus=@MilitaryStatus,IsDelete=0 WHERE HistoryID=@ID";
        cmd.TenantScope(db);
        void P(string n, object? v) { var p=cmd.CreateParameter(); p.ParameterName=n; p.Value=v ?? DBNull.Value; cmd.Parameters.Add(p); }
        P("@ID",id); P("@ImageID",h.ImageId); P("@IdentityCard",h.IdentityCard); P("@Issue",h.IdentityCardIssueAt); P("@Date",h.IdentityCardDate); P("@Expire",h.IdentityCardExpire); P("@Gender",h.Gender); P("@Birth",h.BirthDate); P("@Height",h.Height); P("@Weight",h.Weight); P("@Blood",h.BloodGroups); P("@Race",h.Race); P("@Nationality",h.Nationality); P("@Religion",h.Religion); P("@TaxID",h.TaxId); P("@MaritalStatus",h.MaritalStatus); P("@MaritalName",h.MaritalName); P("@MilitaryStatus",h.MilitaryStatus); await cmd.ExecuteNonQueryAsync(ct); return id.Value;
    }
    private static async Task SaveNotesAsync(UBDbContext db, string type, long id, IReadOnlyList<NoteEntity> notes, long? uid, DateTime now, CancellationToken ct)
    { var old=await db.Notes.Where(x=>x.RefTable==type&&x.RefId==id).ToListAsync(ct); db.Notes.RemoveRange(old); long next=(await db.Notes.MaxAsync(x=>(long?)x.NoteId,ct)??0)+1; var seq=1; foreach(var n in notes.Where(x=>!string.IsNullOrWhiteSpace(x.Description))){ db.Notes.Add(new NoteEntity{NoteId=next++,RefId=id,RefTable=type,Description=n.Description!.Trim(),CreateBy=uid,CreateTime=now,Seq=seq++}); } await db.SaveChangesAsync(ct); }

    public async Task DeleteAsync(long customerId, string customerType = "Accounts", CancellationToken cancellationToken = default)
    { var type=Norm(customerType); var p=await _permission.GetAsync(RouteOf(type)); if(p?.CanDelete!=true) throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์ลบ{TypeLabel(type)}"); await using var db=await _dbFactory.CreateDbContextAsync(cancellationToken); var c=await db.Set<CustomerEntity>().FirstOrDefaultAsync(x=>x.CustomerId==customerId&&x.CustomerType==type,cancellationToken); if(c is null)return; c.IsDelete=1;c.ModifiedTime=DateTime.Now;c.ModifiedBy=await CurrentUserIdAsync();await db.SaveChangesAsync(cancellationToken); }
    private async Task<long?> CurrentUserIdAsync(){var s=await _auth.GetAuthenticationStateAsync();var v=s.User.FindFirst(ClaimTypes.NameIdentifier)?.Value??s.User.FindFirst("UserId")?.Value;return long.TryParse(v,out var id)?id:null;}
}
