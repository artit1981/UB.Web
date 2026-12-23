using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Services.Common;
using CustomerEntity = UB.Web.Data.Entities.Customer;

namespace UB.Web.Services.Customer;

/// <summary>One row of the account / contact / supplier import file (legacy CustomerProperty). Column order of the file = property order.</summary>
public sealed class CustomerImportRow
{
    public int RowNo { get; set; }
    public bool IsSelect { get; set; }
    public string Error { get; set; } = "";
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string NickName { get; set; } = "";
    public string AddressName { get; set; } = "";
    public string AddressNo { get; set; } = "";
    public string GroupNo { get; set; } = "";
    public string Street { get; set; } = "";
    public string District { get; set; } = "";
    public string Amphur { get; set; } = "";
    public string Province { get; set; } = "";
    public string Country { get; set; } = "";
    public string PostalCode { get; set; } = "";
    public string Phone1 { get; set; } = "";
    public string Fax { get; set; } = "";
    public string Email1 { get; set; } = "";
    public string Website { get; set; } = "";
    /// <summary>Y / N</summary>
    public string IsCorporation { get; set; } = "";
    public string CustomerGroup { get; set; } = "";
    public string CustomerZone { get; set; } = "";
    public string Emp { get; set; } = "";
    public string CriterionPrice { get; set; } = "";
    public string ContactPerson { get; set; } = "";
    public decimal CreditAmount { get; set; }
    public string CreditRule { get; set; } = "";
    public string VatType { get; set; } = "";
    public string Branch { get; set; } = "";
    public string TaxId { get; set; } = "";
    /// <summary>Y = new, N = update the existing one with the same code.</summary>
    public string IsNew { get; set; } = "Y";
    internal long CustomerId, GroupId, ZoneId, EmpId, CriterionPriceId, ContactPersonId, CreditRuleId, VatTypeId;
}

public interface ICustomerImportService
{
    /// <param name="type">"Accounts" | "Contacts" | "Agency"</param>
    Task<bool> CanImportAsync(string type, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerImportRow>> ParseAsync(string type, Stream file, string fileName, CancellationToken ct = default);
    Task<(int Total, int Success)> ImportAsync(string type, IReadOnlyList<CustomerImportRow> rows, CancellationToken ct = default);
}

/// <summary>
/// Legacy frmImport + CustomerImport for Accounts (27), Contacts (26) and Agency / suppliers (47): read an Excel file, check every row,
/// then save the ticked rows through the normal customer save (Customer + Address + History), with an ImportLog row.
/// </summary>
public sealed class CustomerImportService : ICustomerImportService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;
    private readonly ICustomerService _customers;
    private readonly UB.Web.Services.Subscription.ISubscriptionService _subscription;

    public CustomerImportService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth, ICustomerService customers, UB.Web.Services.Subscription.ISubscriptionService subscription)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; _customers = customers; _subscription = subscription; }

    private static string Norm(string? t) => t == "Contacts" ? "Contacts" : t == "Agency" ? "Agency" : "Accounts";
    private static string RouteOf(string t) => t == "Agency" ? "/agency" : "/customer";
    private static long MenuIdOf(string t) => t == "Contacts" ? 26 : t == "Agency" ? 47 : 27;

    public async Task<bool> CanImportAsync(string type, CancellationToken ct = default)
    {
        var p = await _permission.GetAsync(RouteOf(Norm(type)));
        return p is not null && p.IsVisible && p.IsEnable && p.CanImport;
    }

    private async Task RequireAsync(string type)
    {
        if (!await CanImportAsync(type, default)) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์นำเข้าข้อมูล");
    }

    private async Task<long> UserIdAsync()
    {
        var s = await _auth.GetAuthenticationStateAsync();
        var v = s.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? s.User.FindFirst("UserId")?.Value;
        return long.TryParse(v, out var id) ? id : 0;
    }

    public async Task<IReadOnlyList<CustomerImportRow>> ParseAsync(string type, Stream file, string fileName, CancellationToken ct = default)
    {
        type = Norm(type);
        await RequireAsync(type);
        var rows = new List<CustomerImportRow>();
        foreach (var dr in ImportFile.ReadRows(file, fileName))
        {
            string S(int i, int max = 50) => ImportFile.Str(dr, i, max);
            if (Enumerable.Range(0, 30).All(i => ImportFile.Str(dr, i) == "")) continue;   // empty line
            rows.Add(new CustomerImportRow
            {
                IsSelect = true,
                Code = ImportFile.Str(dr, 0) == "" ? "อัตโนมัติ" : ImportFile.Str(dr, 0),
                Title = S(1), FirstName = S(2, 100), LastName = S(3, 100), NickName = S(4),
                AddressName = S(5), AddressNo = S(6), GroupNo = S(7), Street = S(8), District = S(9), Amphur = S(10), Province = S(11),
                Country = S(12), PostalCode = S(13), Phone1 = S(14), Fax = S(15), Email1 = S(16), Website = S(17),
                IsCorporation = S(18), CustomerGroup = S(19), CustomerZone = S(20), Emp = S(21), CriterionPrice = S(22), ContactPerson = S(23),
                CreditAmount = ImportFile.Dec(dr, 24), CreditRule = S(25), VatType = S(26), Branch = S(27), TaxId = S(28), IsNew = ImportFile.Str(dr, 29)
            });
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var n = 1;
        foreach (var r in rows)
        {
            r.RowNo = n++;
            r.Error = await CheckAsync(db, type, r, ct);
            r.IsSelect = r.Error == "";
        }
        return rows;
    }

    private static async Task<long> FindAsync(UBDbContext db, string sql, object value, CancellationToken ct)
        => (await db.Database.SqlQueryRaw<long>(sql, value).ToListAsync(ct)).FirstOrDefault();

    private static async Task<string> CheckAsync(UBDbContext db, string type, CustomerImportRow r, CancellationToken ct)
    {
        var err = new List<string>();
        if (r.IsNew == "") r.IsNew = "Y";
        else if (r.IsNew != "Y" && r.IsNew != "N") err.Add("ข้อมูล IsNew ไม่ถูกต้อง[Y,N]");
        var isNew = r.IsNew == "Y";

        if (r.Code == "") err.Add("กรุณาระบุข้อมูลรหัส");
        else if (r.Code != "อัตโนมัติ")
        {
            var id = (await db.Database.SqlQueryRaw<long>("SELECT TOP 1 CAST(CustomerID AS bigint) AS Value FROM Customer WHERE IsDelete = 0 AND CustomerCode = {0} AND ((CustomerType = 'Agency' AND {1} = 'Agency') OR (CustomerType <> 'Agency' AND {1} <> 'Agency'))", r.Code, type).ToListAsync(ct)).FirstOrDefault();
            if (isNew && id > 0) err.Add("รหัสซ้ำ");
            if (!isNew && id == 0) err.Add("ไม่พบรหัส : " + r.Code);
            r.CustomerId = id;   // legacy found the record to update by first name; the code is used here
        }
        if (!isNew && r.Code == "อัตโนมัติ") err.Add("ไม่พบรหัส : " + r.Code);

        if (r.FirstName == "") err.Add("กรุณาระบุชื่อ");
        if (r.IsCorporation == "") err.Add("กรุณาระบุข้อมูลนิติบุคคล");
        else if (r.IsCorporation != "Y" && r.IsCorporation != "N") err.Add("ข้อมูลไม่ถูกต้อง [Y,N] : " + r.IsCorporation);

        async Task<long> Opt(string value, string sql, object arg, string msg)
        {
            if (value == "") return 0;
            var id = await FindAsync(db, sql, arg, ct);
            if (id <= 0) err.Add(msg);
            return id;
        }
        r.GroupId = await Opt(r.CustomerGroup, "SELECT TOP 1 CAST(MasterID AS bigint) AS Value FROM CustomerGroup WHERE CodeThai = {0}", r.CustomerGroup, "ไม่พบกลุ่มลูกค้าในระบบ");
        r.ZoneId = await Opt(r.CustomerZone, "SELECT TOP 1 CAST(MasterID AS bigint) AS Value FROM CustomerZone WHERE CodeThai = {0}", r.CustomerZone, "ไม่พบเขตลูกค้าในระบบ");
        r.EmpId = await Opt(r.Emp, "SELECT TOP 1 CAST(EmpID AS bigint) AS Value FROM Employee WHERE Firstname LIKE {0}", "%" + r.Emp + "%", "ไม่พบพนักงานในระบบ");
        r.CriterionPriceId = await Opt(r.CriterionPrice, "SELECT TOP 1 CAST(MasterID AS bigint) AS Value FROM CriterionPrice WHERE CodeThai = {0}", r.CriterionPrice, "ไม่พบเกณฑ์ราคาในระบบ");
        r.ContactPersonId = await Opt(r.ContactPerson, "SELECT TOP 1 CAST(CustomerID AS bigint) AS Value FROM Customer WHERE IsDelete = 0 AND CustomerType = 'Contacts' AND Firstname LIKE {0}", "%" + r.ContactPerson + "%", "ไม่พบผู้ติดต่อในระบบ");
        r.CreditRuleId = await Opt(r.CreditRule, "SELECT TOP 1 CAST(CreditRoleID AS bigint) AS Value FROM CreditRole WHERE CreditRoleCode LIKE {0}", "%" + r.CreditRule + "%", "ไม่พบเงื่อนไขการชำระเงินในระบบ");
        r.VatTypeId = await Opt(r.VatType, "SELECT TOP 1 CAST(VatTypeID AS bigint) AS Value FROM VatType WHERE VatTypeCode LIKE {0}", "%" + r.VatType + "%", "ไม่พบรูปแบบภาษีในระบบ");

        // credit rule / VAT type may be left empty: the first one is used (same default as the customer form)
        return string.Join(" | ", err);
    }

    public async Task<(int Total, int Success)> ImportAsync(string type, IReadOnlyList<CustomerImportRow> rows, CancellationToken ct = default)
    {
        type = Norm(type);
        await RequireAsync(type);
        var uid = await UserIdAsync();
        var picked = rows.Where(x => x.IsSelect && x.Error == "").ToList();
        if (picked.Count == 0) return (rows.Count, 0);
        if (type != "Agency") await _subscription.EnsureCanAddAsync("Customer", picked.Count(x => x.IsNew == "Y"), ct);   // plan limit for the whole file

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var menuId = MenuIdOf(type);
        var importId = (await db.Database.SqlQueryRaw<long>("SELECT CAST(ISNULL(MAX(ImportTXID), 0) + 1 AS bigint) AS Value FROM ImportLog").ToListAsync(ct)).First();
        await db.Database.ExecuteSqlRawAsync("INSERT INTO ImportLog (ImportTXID, TableID, ImportRow, UserID, ImportDate) VALUES ({0}, {1}, 0, {2}, {3})", new object[] { importId, menuId, uid, DateTime.Now }, ct);

        var ok = 0;
        foreach (var r in picked)
        {
            try
            {
                var c = r.IsNew == "Y" ? new CustomerEntity { CustomerType = type, IsInActive = 0, IsMainCompany = 0, IsCorporation = 0, IsHoldButget = 0, Address = new Address(), ShippingAddress = new Address(), History = new History(), Notes = [] }
                                       : await _customers.GetByIdAsync(r.CustomerId, type, ct) ?? throw new InvalidOperationException("ไม่พบรหัส : " + r.Code);
                c.Address ??= new Address(); c.History ??= new History();
                c.CustomerCode = r.Code == "อัตโนมัติ" ? await _customers.GetNextCodeAsync(type, ct) : r.Code;
                c.CompanyName = r.FirstName; c.Firstname = r.FirstName; c.Title = r.Title; c.LastName = r.LastName;
                c.Address.AddressName = r.AddressName; c.Address.AddressNo = r.AddressNo; c.Address.GroupNo = r.GroupNo; c.Address.Street = r.Street;
                c.Address.District = r.District; c.Address.Amphur = r.Amphur; c.Address.Province = r.Province; c.Address.PostalCode = r.PostalCode;
                c.Address.Country = r.Country; c.Address.Phone1 = r.Phone1; c.Address.Fax = r.Fax; c.Address.Email1 = r.Email1; c.Address.Website = r.Website;
                c.IsCorporation = r.IsCorporation == "Y" ? 1 : 0;
                c.CustomerGroupId = r.GroupId; c.CustomerZoneId = r.ZoneId; c.EmpId = r.EmpId; c.CriterionPriceId = r.CriterionPriceId; c.ContactPersonId = r.ContactPersonId;
                c.CreditAmount = r.CreditAmount; if (r.CreditRuleId > 0) c.CreditRuleId = r.CreditRuleId; if (r.VatTypeId > 0) c.VatTypeId = r.VatTypeId;
                if (c.CreditRuleId.GetValueOrDefault() <= 0) c.CreditRuleId = (await db.Database.SqlQueryRaw<long>("SELECT TOP 1 CAST(CreditRoleID AS bigint) AS Value FROM CreditRole WHERE ISNULL(IsDelete, 0) = 0 ORDER BY CreditRoleID").ToListAsync(ct)).FirstOrDefault();
                if (c.VatTypeId.GetValueOrDefault() <= 0) c.VatTypeId = (await db.Database.SqlQueryRaw<long>("SELECT TOP 1 CAST(VatTypeID AS bigint) AS Value FROM VatType WHERE ISNULL(IsDelete, 0) = 0 ORDER BY VatTypeID").ToListAsync(ct)).FirstOrDefault(); c.Branch = r.Branch;
                c.History.TaxId = r.TaxId;
                c.CurrencyId = 1; c.Rating = "Nomal"; c.ImportTxId = importId;
                await _customers.SaveAsync(c, ct);
                ok++;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"บันทึกแถว {r.RowNo} ({r.Code}) ไม่สำเร็จ : {ex.Message} — บันทึกไปแล้ว {ok} แถว (ก่อนแถวนี้)");
            }
        }
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Activity (ActivityDate, MenuID, UserID, Action, ComputerName, Remark) VALUES ({0}, {1}, {2}, 'Import', {3}, '')", new object[] { DateTime.Now, menuId, uid, Environment.MachineName }, ct);
        return (rows.Count, ok);
    }
}
