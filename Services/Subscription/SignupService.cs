using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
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

    public SignupService(IDbContextFactory<UBDbContext> dbFactory, LegacyPasswordService passwords)
    { _dbFactory = dbFactory; _passwords = passwords; }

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
                "SELECT TOP 1 CAST(PrivilegeID AS bigint) AS Value FROM Privilege WHERE ISNULL(IsDelete, 0) = 0 GROUP BY PrivilegeID ORDER BY COUNT(*) DESC").ToListAsync(ct)).FirstOrDefault();
            if (template == 0) throw new InvalidOperationException("ยังไม่มีกลุ่มสิทธิต้นแบบในระบบ จึงสมัครไม่ได้");

            var tenantId = (await db.Database.SqlQueryRaw<int>("SELECT CAST(ISNULL(MAX(TenantID), 0) + 1 AS int) AS Value FROM Tenant WITH (UPDLOCK, HOLDLOCK)").ToListAsync(ct)).First();
            await db.Database.ExecuteSqlRawAsync("INSERT INTO Tenant (TenantID, TenantName, OwnerEmail) VALUES ({0}, {1}, {2})", new object[] { tenantId, company, email }, ct);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO TenantSubscription (TenantID, PlanID, StartDate, EndDate, Status) SELECT {0}, PlanID, CAST(GETDATE() AS date), NULL, 'Active' FROM SubscriptionPlan WHERE PlanCode = 'TRIAL'",
                new object[] { tenantId }, ct);

            var companyId = (await db.Companies.MaxAsync(x => (long?)x.CompanyId, ct) ?? 0) + 1;
            db.Companies.Add(new Company
            {
                CompanyId = companyId, CompanyName = company, Branch = "สำนักงานใหญ่", IsMainCompany = 1, IsInActive = 0, IsDelete = 0, CreateTime = now,
                IsApproveQua = 0, IsApproveReserve = 0, IsApproveSellOrder = 0, IsApproveOffer = 0, IsApproveBuyOrder = 0, IsApproveInvoice = 0, IsApproveShiping = 0, IsApproveBorrow = 0,
                CheckLimitReserve = 0, CheckLimitSellOrder = 0, CheckLimitInvoice = 0, CheckLimitShiping = 0
            });

            var empId = (await db.Employees.MaxAsync(x => (long?)x.EmpId, ct) ?? 0) + 1;
            var parts = name.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            db.Employees.Add(new Employee
            {
                EmpId = empId, EmpCode = "T" + tenantId + "-01", Firstname = parts[0], LastName = parts.Length > 1 ? parts[1] : "",
                ViewLevel = 3, WorkingStatus = "ทำงาน", IsInActive = 0, IsDelete = 0, CreateTime = now
            });

            var privilegeId = (await db.Privileges.MaxAsync(x => (long?)x.PrivilegeId, ct) ?? 0) + 1;
            var rows = await db.Privileges.AsNoTracking().Where(x => x.PrivilegeId == template && (x.IsDelete ?? 0) == 0).ToListAsync(ct);
            foreach (var p in rows)
                db.Privileges.Add(new Privilege { PrivilegeId = privilegeId, MenuId = p.MenuId, PrivilegeData = p.PrivilegeData, PrivilegeCode = "Admin-" + tenantId, Remark = company, IsInActive = 0, IsDelete = 0, CreateTime = now });

            var userId = (await db.AdminUsers.MaxAsync(x => (long?)x.UserId, ct) ?? 0) + 1;
            db.AdminUsers.Add(new AdminUser
            {
                UserId = userId, UserName = email, Password = _passwords.Encrypt(password), EmpId = empId, PrivilegeId = privilegeId,
                Remark = "สมัครสมาชิก", CreateTime = now, IsInActive = 0, IsDelete = 0
            });
            await db.SaveChangesAsync(ct);

            await db.Database.ExecuteSqlRawAsync("INSERT INTO TenantUser (UserID, TenantID, IsOwner) VALUES ({0}, {1}, 1)", new object[] { userId, tenantId }, ct);
            await db.Database.ExecuteSqlRawAsync("INSERT INTO TenantCompany (CompanyID, TenantID) VALUES ({0}, {1})", new object[] { companyId, tenantId }, ct);
            await tr.CommitAsync(ct);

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
