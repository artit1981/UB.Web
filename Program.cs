using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UB.Web.Components;
using UB.Web.Configuration;
using UB.Web.Data.Context;
using UB.Web.Models.Authentication;
using UB.Web.Services.Authentication;
using UB.Web.Services.Common;
using UB.Web.Services.Bank;
using UB.Web.Services.BankAccount;
using UB.Web.Services.Currency;
using UB.Web.Services.VatType;
using UB.Web.Services.Privilege;
using UB.Web.Services.AdminUser;
using UB.Web.Services.Activity;
using UB.Web.Services.Company;
using UB.Web.Services.Department;
using UB.Web.Services.Employee;
using UB.Web.Services.FileAttachment;
using UB.Web.Services.Note;
using UB.Web.Services.Master;
using UB.Web.Services.Permission;
using UB.Web.Services.Position;
using UB.Web.Services.LocationMaster;
using UB.Web.Services.ProductBrandMaster;
using UB.Web.Services.ProductTypeMaster;
using UB.Web.Services.Product;
using UB.Web.Services.RunningFormat;
using UB.Web.Services.RunningFormatSN;
using UB.Web.Services.OpportunityStageMaster;
using UB.Web.Services.ProvinceMaster;
using UB.Web.Services.Territory;
using UB.Web.Services.CreditGroup;
using UB.Web.Services.CreditRole;
using UB.Web.Services.Unit;
using UB.Web.Services.UserMenu;
using UB.Web.State;

var builder = WebApplication.CreateBuilder(args);

// ============================================================
// Configuration
// ============================================================

builder.Services
    .AddOptions<AuthenticationOptions>()
    .Bind(
        builder.Configuration.GetSection(
            AuthenticationOptions.SectionName));

builder.Services
    .AddOptions<DatabaseOptions>()
    .Bind(
        builder.Configuration.GetSection(
            DatabaseOptions.SectionName));

// ============================================================
// Blazor
// ============================================================

builder.Services
    .AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();

// ============================================================
// Authentication
// ============================================================

builder.Services
    .AddAuthentication(
        CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        var authOptions =
            builder.Configuration
                .GetSection(
                    AuthenticationOptions.SectionName)
                .Get<AuthenticationOptions>()
            ?? new AuthenticationOptions();

        options.Cookie.Name =
            authOptions.CookieName;

        options.LoginPath =
            authOptions.LoginPath;

        options.AccessDeniedPath =
            authOptions.AccessDeniedPath;

        options.ExpireTimeSpan =
            TimeSpan.FromMinutes(
                authOptions.ExpireMinutes);

        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();

// ============================================================
// Database
// Default = SQL Server
// ============================================================
var databaseOptions =
    builder.Configuration
        .GetSection(DatabaseOptions.SectionName)
        .Get<DatabaseOptions>()
    ?? new DatabaseOptions();

var connectionStringName =
    databaseOptions.ConnectionStringName;

if (string.IsNullOrWhiteSpace(connectionStringName))
{
    throw new InvalidOperationException(
        "Database:ConnectionStringName is not configured.");
}

var connectionString =
    builder.Configuration.GetConnectionString(
        connectionStringName);

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        $"ConnectionStrings:{connectionStringName} is not configured.");
}

builder.Services.AddDbContextFactory<UBDbContext>(
    options =>
    {
        if (databaseOptions.Provider.Equals(
                "MySql",
                StringComparison.OrdinalIgnoreCase))
        {
            options.UseMySql(
                connectionString,
                ServerVersion.AutoDetect(
                    connectionString));
        }
        else
        {
            // SQL Server 2012 = compatibility level 110: stops EF Core from emitting OPENJSON for Contains(list)
            options.UseSqlServer(
                connectionString,
                sql => sql.UseCompatibilityLevel(110));
        }

        options.AddInterceptors(new UB.Web.Services.Tenancy.TenantCommandInterceptor());
    });

// one database, many members: SQL is scoped by TenantID (see Services/Tenancy). Off until Database/Subscription_Phase3.sql has been run.
UB.Web.Services.Tenancy.TenantSql.Enabled = builder.Configuration.GetValue<bool>("Subscription:IsolationEnabled");
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IDbContextFactory<UBDbContext>, UB.Web.Services.Tenancy.TenantDbContextFactory>();

// ============================================================
// Application Services
// ============================================================

builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<UserState>();

builder.Services.AddScoped<
    IAuthenticationService,
    AuthenticationService>();

builder.Services.AddScoped<
    LegacyPasswordService>();

builder.Services.AddScoped<
    AuthenticationCookieService>();

builder.Services.AddScoped<
    IPermissionService,
    PermissionService>();

builder.Services.AddScoped<
    IMenuService,
    MenuService>();

builder.Services.AddScoped<
    ICurrentMenuPermissionService,
    CurrentMenuPermissionService>();

builder.Services.AddScoped<
    ICompanyService,
    CompanyService>();

builder.Services.AddScoped<
    IEmployeeService,
    EmployeeService>();

builder.Services.AddScoped<
    IPositionService,
    PositionService>();

builder.Services.AddScoped<
    IProductBrandService,
    ProductBrandService>();
builder.Services.AddScoped<
    IProductTypeService,
    ProductTypeService>();

builder.Services.AddScoped<
    IProductService,
    ProductService>();
builder.Services.AddSingleton<UB.Web.Services.Email.IEmailService, UB.Web.Services.Email.SmtpEmailService>();
builder.Services.AddScoped<UB.Web.Services.Subscription.ISignupService, UB.Web.Services.Subscription.SignupService>();
builder.Services.AddScoped<UB.Web.Services.Subscription.IPaymentService, UB.Web.Services.Subscription.PaymentService>();
builder.Services.AddScoped<UB.Web.Services.Subscription.IOwnerService, UB.Web.Services.Subscription.OwnerService>();
builder.Services.AddScoped<UB.Web.Services.Subscription.ISubscriptionService, UB.Web.Services.Subscription.SubscriptionService>();
builder.Services.AddScoped<UB.Web.Services.Product.IProductImportService, UB.Web.Services.Product.ProductImportService>();
builder.Services.AddScoped<UB.Web.Services.Customer.ICustomerImportService, UB.Web.Services.Customer.CustomerImportService>();
builder.Services.AddScoped<UB.Web.Services.Stock.IStockImportService, UB.Web.Services.Stock.StockImportService>();

builder.Services.AddScoped<
    IRunningFormatService,
    RunningFormatService>();
builder.Services.AddScoped<
    IRunningFormatSNService,
    RunningFormatSNService>();

builder.Services.AddScoped<
    IOpportunityStageService,
    OpportunityStageService>();
builder.Services.AddScoped<
    ITerritoryService,
    TerritoryService>();

builder.Services.AddScoped<IProvinceService, ProvinceService>();

builder.Services.AddScoped<ICreditGroupService, CreditGroupService>();
builder.Services.AddScoped<ICreditRoleService, CreditRoleService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IQuotationService, UB.Web.Services.Quotation.QuotationService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IQuotation2Service, UB.Web.Services.SalesOrder.Quotation2Service>();
builder.Services.AddScoped<UB.Web.Services.Quotation.ISalesOrderService, UB.Web.Services.SalesOrder.SalesOrderService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IReserveService, UB.Web.Services.SalesOrder.ReserveService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IInvoiceService, UB.Web.Services.SalesOrder.InvoiceService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IShipingService, UB.Web.Services.SalesOrder.ShipingService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IAddCreditService, UB.Web.Services.SalesOrder.AddCreditService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IReduceCreditService, UB.Web.Services.SalesOrder.ReduceCreditService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IPurchaseOrderService, UB.Web.Services.SalesOrder.PurchaseOrderService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.ICancelPoService, UB.Web.Services.SalesOrder.CancelPoService>();
builder.Services.AddScoped<UB.Web.Services.Stock.IMakePoService, UB.Web.Services.Stock.MakePoService>();
builder.Services.AddScoped<UB.Web.Models.Quotation.OrderDraftStore>();
builder.Services.AddScoped<UB.Web.Services.InformPrice.IInformPriceService, UB.Web.Services.InformPrice.InformPriceService>();
builder.Services.AddScoped<UB.Web.Services.InformPrice.IInformPriceProService, UB.Web.Services.InformPrice.InformPriceProService>();
builder.Services.AddScoped<UB.Web.Services.InformPrice.IInformPriceBuyService, UB.Web.Services.InformPrice.InformPriceBuyService>();
builder.Services.AddScoped<UB.Web.Services.Commission.ICommissionService, UB.Web.Services.Commission.CommissionService>();
builder.Services.AddScoped<UB.Web.Services.Reports.ICommissionReportService, UB.Web.Services.Reports.CommissionReportService>();
builder.Services.AddScoped<UB.Web.Services.Import.IOnlineSalesImportService, UB.Web.Services.Import.OnlineSalesImportService>();
builder.Services.AddScoped<UB.Web.Services.Reports.ISellAnalyzeReportService, UB.Web.Services.Reports.SellAnalyzeReportService>();
builder.Services.AddScoped<UB.Web.Services.Reports.IDealReportService, UB.Web.Services.Reports.DealReportService>();
builder.Services.AddScoped<UB.Web.Services.Reports.IDebtAnalystReportService, UB.Web.Services.Reports.DebtAnalystReportService>();
builder.Services.AddScoped<UB.Web.Services.Reports.IStockReportService, UB.Web.Services.Reports.StockReportService>();
builder.Services.AddScoped<UB.Web.Services.Reports.IDashboardService, UB.Web.Services.Reports.DashboardService>();
builder.Services.AddScoped<UB.Web.Services.Reports.IDashboardCommissionService, UB.Web.Services.Reports.DashboardCommissionService>();
builder.Services.AddScoped<UB.Web.Services.Shipping.IShippingRecordService, UB.Web.Services.Shipping.ShippingRecordService>();
builder.Services.AddScoped<UB.Web.Services.Reports.IReceiptHistoryService, UB.Web.Services.Reports.ReceiptHistoryService>();
builder.Services.AddScoped<UB.Web.Services.Reports.IOverdueService, UB.Web.Services.Reports.OverdueService>();
builder.Services.AddScoped<UB.Web.Services.Reports.IHomeSummaryService, UB.Web.Services.Reports.HomeSummaryService>();
builder.Services.AddScoped<UB.Web.Services.Reports.ISellHistoryService, UB.Web.Services.Reports.SellHistoryService>();
builder.Services.AddScoped<UB.Web.Services.Reports.IOrderHistoryService, UB.Web.Services.Reports.OrderHistoryService>();
builder.Services.AddScoped<UB.Web.Services.Notify.INotifyService, UB.Web.Services.Notify.NotifyService>();
builder.Services.AddScoped<UB.Web.Services.Approve.IApproveUserService, UB.Web.Services.Approve.ApproveUserService>();
builder.Services.AddScoped<UB.Web.Services.Approve.IApproveTxService, UB.Web.Services.Approve.ApproveTxService>();
builder.Services.AddScoped<UB.Web.Services.Cheque.IChequeStatusService, UB.Web.Services.Cheque.ChequeStatusService>();
builder.Services.AddScoped<UB.Web.Services.Cash.ICashRecordService, UB.Web.Services.Cash.CashRecordService>();
builder.Services.AddScoped<UB.Web.Services.Cash.IBankAccountRecordService, UB.Web.Services.Cash.BankAccountRecordService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IStockInService, UB.Web.Services.Stock.StockInService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IBorrowService, UB.Web.Services.SalesOrder.BorrowService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IInvoiceOnlineService, UB.Web.Services.SalesOrder.InvoiceOnlineService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IInvoiceAbbService, UB.Web.Services.SalesOrder.InvoiceAbbService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IReceiptBuyService, UB.Web.Services.Billing.ReceiptBuyService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IReceiptCutService, UB.Web.Services.Billing.ReceiptCutService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IAssetService, UB.Web.Services.Stock.AssetService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IClaimService, UB.Web.Services.Claims.ClaimService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IExposeService, UB.Web.Services.Claims.ExposeService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IClaimOutService, UB.Web.Services.Claims.ClaimOutService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IClaimResultService, UB.Web.Services.Claims.ClaimResultService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IClaimReturnService, UB.Web.Services.Claims.ClaimReturnService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IAddCreditBuyService, UB.Web.Services.Stock.AddCreditBuyService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IReduceCreditBuyService, UB.Web.Services.Stock.ReduceCreditBuyService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IInvoiceBuyService, UB.Web.Services.Stock.InvoiceBuyService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IShipingBuyService, UB.Web.Services.Stock.ShipingBuyService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IBillService, UB.Web.Services.Billing.BillService>();
builder.Services.AddScoped<UB.Web.Services.Quotation.IReceiptService, UB.Web.Services.Billing.ReceiptService>();
builder.Services.AddScoped<IUserMenuPreferenceService, UserMenuPreferenceService>();

builder.Services.AddScoped<
    IUnitService,
    UnitService>();

builder.Services.AddScoped<
    IDepartmentService,
    DepartmentService>();

builder.Services.AddScoped<
    ICompanySelectionService,
    CompanySelectionService>();

builder.Services.AddScoped<
    ICurrentCompanyContext,
    CurrentCompanyContext>();

builder.Services.AddScoped<
    INoteService,
    NoteService>();

builder.Services.AddScoped<IFileAttachmentService, FileAttachmentService>();
builder.Services.AddScoped<ILocationService, LocationService>();

builder.Services.AddScoped<ICurrencyService, CurrencyService>();
builder.Services.AddScoped<IBankService, BankService>();
builder.Services.AddScoped<IBankAccountService, BankAccountService>();
builder.Services.AddScoped<IVatTypeService, VatTypeService>();
builder.Services.AddScoped<IPrivilegeService, PrivilegeService>();
builder.Services.AddScoped<IAdminUserService, AdminUserService>();
builder.Services.AddScoped<IActivityService, ActivityService>();
builder.Services.AddScoped<UB.Web.Services.Customer.ICustomerService, UB.Web.Services.Customer.CustomerService>();

builder.Services.AddScoped<UB.Web.Services.Reports.ITaxReportService, UB.Web.Services.Reports.TaxReportService>();
builder.Services.AddScoped<UB.Web.Services.ProductStock.ISerialNumberService, UB.Web.Services.ProductStock.SerialNumberService>();
builder.Services.AddScoped<UB.Web.Services.ProductStock.IUpdateStockService, UB.Web.Services.ProductStock.UpdateStockService>();
builder.Services.AddScoped<
    UB.Web.Services.ProductStock.IProductStockService,
    UB.Web.Services.ProductStock.ProductStockService>();

builder.Services.AddScoped<IBasicMasterService, BasicMasterService>();

// ============================================================
// Build
// ============================================================

var app = builder.Build();

// ============================================================
// HTTP Request Pipeline
// ============================================================

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(
        "/Error",
        createScopeForErrors: true);

    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute(
    "/not-found",
    createScopeForStatusCodePages: true);

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapPost(
    "/account/login",
    async (
        HttpContext httpContext,
        [FromForm] AccountLoginRequest request,
        IAuthenticationService authenticationService,
        AuthenticationCookieService cookieService,
        ICompanySelectionService companySelectionService) =>
    {
        var user =
            await authenticationService.ValidateLoginAsync(
                request.Username,
                request.Password);

        if (user is null)
        {
            return Results.Redirect(
                "/login?error=invalid");
        }

        await cookieService.SignInAsync(
            httpContext,
            user,
            request.RememberMe);

        var companies = await companySelectionService
            .GetSelectableCompaniesAsync(user.TenantId);

        if (companies.Count == 1)
        {
            await cookieService.SignInAsync(
                httpContext,
                user,
                request.RememberMe,
                companies[0]);

            return Results.Redirect("/main");
        }

        if (companies.Count > 1)
        {
            return Results.Redirect("/select-company");
        }

        return Results.Redirect(
            "/select-company?error=no-company");
    });

// Member sign-up: creates the tenant (trial plan), its company, admin employee / user and privilege group, then signs the new user in.
app.MapPost(
    "/account/signup",
    async (
        HttpContext httpContext,
        [FromForm] SignupRequest request,
        IConfiguration configuration,
        UB.Web.Services.Subscription.ISignupService signupService,
        AuthenticationCookieService cookieService) =>
    {
        if (!configuration.GetValue<bool>("Subscription:AllowSignup") || !UB.Web.Services.Tenancy.TenantSql.Enabled)
            return Results.Redirect("/signup");

        try
        {
            var (user, company) = await signupService.SignupAsync(request);
            await cookieService.SignInAsync(httpContext, user, false, company);
            return Results.Redirect("/subscription");
        }
        catch (InvalidOperationException ex)
        {
            return Results.Redirect("/signup?error=" + Uri.EscapeDataString(ex.Message));
        }
    });

app.MapPost(
    "/account/select-company",
    async (
        HttpContext httpContext,
        [FromForm] long companyId,
        [FromForm] bool rememberMe,
        ICompanySelectionService companySelectionService,
        AuthenticationCookieService cookieService) =>
    {
        if (!(httpContext.User.Identity?.IsAuthenticated ?? false))
        {
            return Results.Redirect("/login");
        }

        var company =
            await companySelectionService.GetByIdAsync(
                companyId,
                int.TryParse(httpContext.User.FindFirst("TenantId")?.Value, out var tid) ? tid : 1);

        if (company is null)
        {
            return Results.Redirect(
                "/select-company?error=invalid-company");
        }

        var user = BuildLoginUserFromClaims(
            httpContext.User);

        if (user is null)
        {
            return Results.Redirect("/login");
        }

        await cookieService.SignInAsync(
            httpContext,
            user,
            rememberMe,
            company);

        return Results.Redirect("/main");
    });

app.MapPost(
    "/account/logout",
    async (
        HttpContext httpContext,
        AuthenticationCookieService cookieService) =>
    {
        await cookieService.SignOutAsync(
            httpContext);

        return Results.Redirect("/login");
    });

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
app.MapGet("/api/files/{fileId:long}", async (
       long fileId,
       IFileAttachmentService service,
       CancellationToken cancellationToken) =>
{
    var file = await service.GetFileAsync(fileId, cancellationToken);

    if (file?.FileData is null || file.FileData.Length == 0)
        return Results.NotFound();

    var extension = file.FileType?.ToLowerInvariant();
    var contentType = extension switch
    {
        "jpg" or "jpeg" => "image/jpeg",
        "png" => "image/png",
        "gif" => "image/gif",
        "bmp" => "image/bmp",
        "pdf" => "application/pdf",
        "txt" => "text/plain",
        "doc" => "application/msword",
        "docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        _ => "application/octet-stream"
    };

    var downloadName = string.IsNullOrWhiteSpace(file.FileName)
        ? $"file.{extension}"
        : $"{file.FileName}.{extension}";

    return Results.File(
        file.FileData,
        contentType,
        downloadName);
});


static LoginUser? BuildLoginUserFromClaims(
    ClaimsPrincipal principal)
{
    if (principal.Identity?.IsAuthenticated != true)
        return null;

    var userId = GetLongClaim(
        principal, "UserId", ClaimTypes.NameIdentifier);

    var username = GetClaim(
        principal, "Username", ClaimTypes.Name);

    var employeeId = GetLongClaim(
        principal, "EmployeeId");

    var employeeName = GetClaim(
        principal, "EmployeeName");

    var privilegeId = GetLongClaim(
        principal, "PrivilegeId");

    var privilegeCode = GetClaim(
        principal, "PrivilegeCode");

    var viewLevel = GetIntClaim(
        principal, "ViewLevel", 3);

    var territoryId = GetNullableLongClaim(
        principal, "TerritoryId");

    if (userId <= 0 || privilegeId <= 0)
        return null;

    return new LoginUser
    {
        UserId = userId,
        Username = username,
        EmployeeId = employeeId,
        EmployeeName = employeeName,
        PrivilegeId = privilegeId,
        PrivilegeCode = privilegeCode,
        TerritoryId = territoryId,
        ViewLevel = viewLevel,
        TenantId = GetIntClaim(principal, "TenantId", 1),
        IsAuthenticated = true
    };
}

static string GetClaim(
    ClaimsPrincipal principal,
    string primary,
    string? secondary = null)
{
    return principal.FindFirst(primary)?.Value
        ?? (secondary is null
            ? string.Empty
            : principal.FindFirst(secondary)?.Value)
        ?? string.Empty;
}

static long GetLongClaim(
    ClaimsPrincipal principal,
    string primary,
    string? secondary = null)
{
    return long.TryParse(
        GetClaim(principal, primary, secondary),
        out var value)
        ? value
        : 0;
}

static long? GetNullableLongClaim(
    ClaimsPrincipal principal,
    string primary)
{
    return long.TryParse(
        GetClaim(principal, primary),
        out var value)
        ? value
        : null;
}

static int GetIntClaim(
    ClaimsPrincipal principal,
    string primary,
    int defaultValue)
{
    return int.TryParse(
        GetClaim(principal, primary),
        out var value)
        ? value
        : defaultValue;
}


app.Run();