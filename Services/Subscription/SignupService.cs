using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using AdminUserEntity = UB.Web.Data.Entities.AdminUser;
using CompanyEntity = UB.Web.Data.Entities.Company;
using EmployeeEntity = UB.Web.Data.Entities.Employee;
using PrivilegeEntity = UB.Web.Data.Entities.Privilege;
using UB.Web.Models.Authentication;
using UB.Web.Models.Company;
using UB.Web.Services.Authentication;

namespace UB.Web.Services.Subscription;

public interface ISignupService
{
    /// <summary>Creates a member (tenant) on the trial plan, with its first company, an admin employee / user and a copy of the full-rights privilege group. Throws InvalidOperationException (Thai message) when the data is not valid.</summary>
    Task<(LoginUser User, CompanySelectionItem Company)> SignupAsync(SignupRequest request, CancellationToken ct = default);
}

public sealed class SignupService : ISignupService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly LegacyPasswordService _passwords;
    private readonly UB.Web.Services.Email.IEmailService _email;

    public SignupService(IDbContextFactory<UBDbContext> dbFactory, LegacyPasswordService passwords, UB.Web.Services.Email.IEmailService email)
    { _dbFactory = dbFactory; _passwords = passwords; _email = email; }

    /// <summary>Masters every member needs before the first document (numbering formats, units, credit terms ...) are copied from tenant 1.</summary>
    private static readonly string[] SeedTables =
    [
        "RunningFormat", "RunningFormatSN", "Product_Unit", "Prefix", "CreditRule", "CreditRole", "CreditGroup", "CashItem", "EmpGroup", "Position", "Department", "BillMethod", "ShipingMethod", "ShipingBy", "ShipingRule", "QuotationRemark",
        "CustomerGroup", "ProductGroup", "ProductCategory", "ProductType", "ProductBrand", "Territory", "CustomerZone", "CompanyType", "BusinessType", "IndustryType", "Source"
    ];

    private static async Task SeedMastersAsync(UBDbContext db, int tenantId, CancellationToken ct)
    {
        var scoped = db.TenantId; db.TenantId = 0;
        try
        {
            foreach (var table in SeedTables)
            {
                if ((await db.Database.SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID('dbo.' + {0}, 'U') IS NULL THEN 0 ELSE 1 END AS Value", table).ToListAsync(ct)).First() == 0) continue;
                var cols = await db.Database.SqlQueryRaw<string>(
                    "SELECT c.name AS Value FROM sys.columns c WHERE c.object_id = OBJECT_ID('dbo.' + {0}) AND c.is_computed = 0 AND c.name <> 'TenantID' ORDER BY c.column_id", table).ToListAsync(ct);
                var pk = await db.Database.SqlQueryRaw<string>(
                    "SELECT c.name AS Value FROM sys.indexes i INNER JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id " +
                    "INNER JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id WHERE i.is_primary_key = 1 AND i.object_id = OBJECT_ID('dbo.' + {0}) AND c.name <> 'TenantID'", table).ToListAsync(ct);
                var identity = (await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.columns WHERE object_id = OBJECT_ID('dbo.' + {0}) AND is_identity = 1", table).ToListAsync(ct)).First() > 0;
                if (cols.Count == 0 || identity) continue;

                // a single surrogate key gets new numbers (keys are global); the composite key of RunningFormat (MenuID + TenantID) keeps its values
                var newKey = pk.Count == 1 && !table.Equals("RunningFormat", StringComparison.OrdinalIgnoreCase) ? pk[0] : null;
                var insertCols = string.Join(", ", cols.Select(c => "[" + c + "]")) + ", [TenantID]";
                var selectCols = string.Join(", ", cols.Select(c => c == newKey
                    ? "(SELECT ISNULL(MAX([" + c + "]), 0) FROM [" + table + "]) + ROW_NUMBER() OVER (ORDER BY [" + c + "])"
                    : "[" + c + "]")) + ", " + tenantId;
                var del = cols.Contains("IsDelete") ? " AND ISNULL([IsDelete], 0) = 0" : "";
                await db.Database.ExecuteSqlRawAsync("INSERT INTO [" + table + "] (" + insertCols + ") SELECT " + selectCols + " FROM [" + table + "] WHERE [TenantID] = 1" + del, ct);
            }
        }
        finally { db.TenantId = scoped; }
    }

    public async Task<(LoginUser User, CompanySelectionItem Company)> SignupAsync(SignupRequest r, CancellationToken ct = default)
    {
        var company = (r.CompanyName ?? "").Trim();
        var name = (r.FullName ?? "").Trim();
        var email = (r.Email ?? "").Trim();
        var password = (r.Password ?? "").Trim();   // login compares trimmed passwords
        if (company == "") throw new InvalidOperationException("กรุณาระบุชื่อบริษัท/ร้านค้า");
        if (name == "") throw new InvalidOperationException("กรุณาระบุชื่อผู้ใช้งาน");
        if (email.Length < 5 || !email.Contains('@') || email.Contains(' ')) throw new InvalidOperationException("อีเมลไม่ถูกต้อง");
        if (password.Length < 6) throw new InvalidOperationException("รหัสผ่านต้องยาวอย่างน้อย 6 ตัวอักษร");
        if (password != (r.ConfirmPassword ?? "").Trim()) throw new InvalidOperationException("ยืนยันรหัสผ่านไม่ตรงกัน");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tr = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            if (await db.AdminUsers.AsNoTracking().AnyAsync(x => (x.IsDelete ?? 0) == 0 && x.UserName == email, ct))
                throw new InvalidOperationException("อีเมลนี้ถูกใช้สมัครแล้ว");

            var now = DateTime.Now;

            // template = the privilege group with the most menu rows (the full-rights group)
            var template = (await db.Database.SqlQueryRaw<long>(
                "SELECT TOP 1 CAST(PrivilegeID AS bigint) AS Value FROM Privilege WHERE ISNULL(IsDelete, 0) = 0 AND TenantID = 1 GROUP BY PrivilegeID ORDER BY COUNT(*) DESC").ToListAsync(ct)).FirstOrDefault();
            if (template == 0) throw new InvalidOperationException("ยังไม่มีกลุ่มสิทธิต้นแบบในระบบ จึงสมัครไม่ได้");

            var templateRows = await db.Privileges.AsNoTracking().Where(x => x.PrivilegeId == template && (x.IsDelete ?? 0) == 0).ToListAsync(ct);

            // a member's group gets no rows for menus that are hidden in Sellflow, the old Contacts menu (26),
            // or the shared master data that only the owner manages (currency, VAT type, bank ...)
            var skip = new HashSet<long>(UB.Web.Services.Common.MenuService.HiddenMenuIds) { 26 };
            foreach (var table in UB.Web.Services.Common.MenuService.SharedDataTables)
                foreach (var id in await db.Database.SqlQueryRaw<long>("SELECT CAST(MenuID AS bigint) AS Value FROM Menu WHERE TableName = {0}", table).ToListAsync(ct))
                    skip.Add(id);
            templateRows = templateRows.Where(x => !skip.Contains(x.MenuId)).ToList();

            var tenantId = (await db.Database.SqlQueryRaw<int>("SELECT CAST(ISNULL(MAX(TenantID), 0) + 1 AS int) AS Value FROM Tenant WITH (UPDLOCK, HOLDLOCK)").ToListAsync(ct)).First();
            await db.Database.ExecuteSqlRawAsync("INSERT INTO Tenant (TenantID, TenantName, OwnerEmail) VALUES ({0}, {1}, {2})", new object[] { tenantId, company, email }, ct);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO TenantSubscription (TenantID, PlanID, StartDate, EndDate, Status) SELECT {0}, PlanID, CAST(GETDATE() AS date), NULL, 'Active' FROM SubscriptionPlan WHERE PlanCode = 'TRIAL'",
                new object[] { tenantId }, ct);

            // seed first (unscoped, explicit TenantID), then everything below is stamped / scoped as the new member
            await SeedMastersAsync(db, tenantId, ct);
            db.TenantId = tenantId;

            var companyId = (await db.Companies.MaxAsync(x => (long?)x.CompanyId, ct) ?? 0) + 1;
            db.Companies.Add(new CompanyEntity
            {
                CompanyId = companyId, CompanyName = company, Branch = "สำนักงานใหญ่", IsMainCompany = 1, IsInActive = 0, IsDelete = 0, CreateTime = now,
                IsApproveQua = 0, IsApproveReserve = 0, IsApproveSellOrder = 0, IsApproveOffer = 0, IsApproveBuyOrder = 0, IsApproveInvoice = 0, IsApproveShiping = 0, IsApproveBorrow = 0,
                CheckLimitReserve = 0, CheckLimitSellOrder = 0, CheckLimitInvoice = 0, CheckLimitShiping = 0
            });

            var empId = (await db.Employees.MaxAsync(x => (long?)x.EmpId, ct) ?? 0) + 1;
            var parts = name.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            db.Employees.Add(new EmployeeEntity
            {
                EmpId = empId, EmpCode = "T" + tenantId + "-01", Firstname = parts[0], LastName = parts.Length > 1 ? parts[1] : "",
                ViewLevel = 3, WorkingStatus = "ทำงาน", IsInActive = 0, IsDelete = 0, CreateTime = now
            });

            var privilegeId = (await db.Privileges.MaxAsync(x => (long?)x.PrivilegeId, ct) ?? 0) + 1;
            foreach (var p in templateRows)
                db.Privileges.Add(new PrivilegeEntity { PrivilegeId = privilegeId, MenuId = p.MenuId, PrivilegeData = p.PrivilegeData, PrivilegeCode = "Admin-" + tenantId, Remark = company, IsInActive = 0, IsDelete = 0, CreateTime = now });

            var userId = (await db.AdminUsers.MaxAsync(x => (long?)x.UserId, ct) ?? 0) + 1;
            db.AdminUsers.Add(new AdminUserEntity
            {
                UserId = userId, UserName = email, Password = _passwords.Encrypt(password), EmpId = empId, PrivilegeId = privilegeId,
                Remark = "สมัครสมาชิก", CreateTime = now, IsInActive = 0, IsDelete = 0
            });
            await db.SaveChangesAsync(ct);

            // default warehouses so the member can receive stock and sell at once: a main warehouse + the "sum" warehouse
            // that the sales-order running format points to (RunningFormat.LocationDTLID, menu 34). Keys are global MAX+1 like legacy.
            var locId = (await db.Database.SqlQueryRaw<long>("SELECT CAST(ISNULL(MAX(LocationID), 0) AS bigint) AS Value FROM Product_Location WITH (TABLOCKX)").ToListAsync(ct)).First();
            var dtlId = (await db.Database.SqlQueryRaw<long>("SELECT CAST(ISNULL(MAX(LocationDTLID), 0) AS bigint) AS Value FROM Product_LocationDTL WITH (TABLOCKX)").ToListAsync(ct)).First();
            foreach (var (code, nm, remark) in new[] { ("MAIN", "คลังหลัก", "ตัดสต๊อกเมื่อออกใบกำกับภาษีหรือใบส่งของ"), ("SUM", "คลังรวม", "ตัดสต๊อกเมื่อทำใบสั่งขาย") })
            {
                locId++; dtlId++;
                await db.Database.ExecuteSqlRawAsync("INSERT INTO Product_Location (LocationID, IDCode, NameThai, NameEng, Remark, IsInActive, IsDelete, CreateTime) VALUES ({0}, {1}, {2}, {1}, {4}, 0, 0, {3})", new object[] { locId, code, nm, now, remark }, ct);
                await db.Database.ExecuteSqlRawAsync("INSERT INTO Product_LocationDTL (LocationDTLID, RefID, IDCode, NameThai, Remark) VALUES ({0}, {1}, {2}, {3}, {4})", new object[] { dtlId, locId, code, nm, remark }, ct);
            }
            // dtlId now = the sum warehouse; the copied format row would otherwise point at the first company's warehouse
            await db.Database.ExecuteSqlRawAsync("UPDATE RunningFormat SET LocationDTLID = {0} WHERE MenuID = 34 AND TenantID = {1}", new object[] { dtlId, tenantId }, ct);
            await db.Database.ExecuteSqlRawAsync("UPDATE RunningFormat SET LocationDTLID = NULL WHERE MenuID <> 34 AND TenantID = {0}", new object[] { tenantId }, ct);

            await db.Database.ExecuteSqlRawAsync("INSERT INTO TenantUser (UserID, TenantID, IsOwner) VALUES ({0}, {1}, 1)", new object[] { userId, tenantId }, ct);
            await db.Database.ExecuteSqlRawAsync("INSERT INTO TenantCompany (CompanyID, TenantID) VALUES ({0}, {1})", new object[] { companyId, tenantId }, ct);
            await tr.CommitAsync(ct);

            // tell the program owner about the new member (never blocks the sign-up)
            Func<string?, string> enc = s => System.Net.WebUtility.HtmlEncode(s ?? "");
            _email.Send(_email.AdminEmail, "[Sellflow] มีผู้สมัครใหม่: " + company,
                $"<p>มีผู้สมัครใช้งาน Sellflow ใหม่</p><ul><li>บริษัท/ร้านค้า: {enc(company)}</li><li>ชื่อผู้ใช้งาน: {enc(name)}</li><li>อีเมล: {enc(email)}</li><li>รหัสสมาชิก: {tenantId}</li><li>เวลา: {now:dd/MM/yyyy HH:mm}</li></ul><p>แพ็กเกจเริ่มต้น: ทดลองใช้ฟรี</p>");

            return (
                new LoginUser { UserId = userId, Username = email, EmployeeId = empId, EmployeeName = name, PrivilegeId = privilegeId, PrivilegeCode = "Admin-" + tenantId, ViewLevel = 3, TenantId = tenantId, IsAuthenticated = true },
                new CompanySelectionItem { CompanyId = companyId, CompanyName = company, Branch = "สำนักงานใหญ่" });
        }
        catch (SqlException ex) when (ex.Number == 208)
        {
            await tr.RollbackAsync(ct);
            throw new InvalidOperationException("ยังไม่ได้สร้างตารางสมาชิก (รันสคริปต์ Subscription_Phase1.sql และ Subscription_Phase2.sql ก่อน)");
        }
        catch { await tr.RollbackAsync(ct); throw; }
    }
}
