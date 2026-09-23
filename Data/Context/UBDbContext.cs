using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Entities;
using UB.Web.Models.Employee;

namespace UB.Web.Data.Context;

public sealed class UBDbContext : DbContext
{
    public UBDbContext(DbContextOptions<UBDbContext> options)
        : base(options)
    {
    }

    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Menu> Menus => Set<Menu>();
    public DbSet<Privilege> Privileges => Set<Privilege>();

    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Position> Positions => Set<Position>();
    public DbSet<Territory> Territories => Set<Territory>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<LocationDetail> LocationDetails => Set<LocationDetail>();
    public DbSet<Province> Provinces => Set<Province>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<ProductType> ProductTypes => Set<ProductType>();
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<Bank> Banks => Set<Bank>();
    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();
    public DbSet<CustomerLookup> CustomerLookups => Set<CustomerLookup>();
public DbSet<VatType> VatTypes => Set<VatType>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<RunningFormat> RunningFormats => Set<RunningFormat>();
    public DbSet<RunningFormatSN> RunningFormatsSN => Set<RunningFormatSN>();
    public DbSet<OpportunityStage> OpportunityStages => Set<OpportunityStage>();
    public DbSet<EmployeeLookupOption> EmployeeLookupOptions => Set<EmployeeLookupOption>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<FileAttachment> FileAttachments => Set<FileAttachment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Do not use MySQL-only HasCharSet/UseCollation here.
        // The same model must work with SQL Server and MySQL.
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(UBDbContext).Assembly);
    }
}