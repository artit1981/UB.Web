using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UB.Web.Components;
using UB.Web.Configuration;
using UB.Web.Data.Context;
using UB.Web.Models.Authentication;
using UB.Web.Services.Authentication;
using UB.Web.Services.Common;
using UB.Web.Services.Company;
using UB.Web.Services.FileAttachment;
using UB.Web.Services.Note;
using UB.Web.Services.Permission;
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
            options.UseSqlServer(
                connectionString);
        }
    });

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
    INoteService,
    NoteService>();

builder.Services.AddScoped<IFileAttachmentService, FileAttachmentService>();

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
        AuthenticationCookieService cookieService) =>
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

app.Run();