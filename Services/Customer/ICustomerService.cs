using UB.Web.Data.Entities;
using CustomerEntity = UB.Web.Data.Entities.Customer;
using UB.Web.Models.Customer;

namespace UB.Web.Services.Customer;

public interface ICustomerService
{
    Task<(IReadOnlyList<CustomerEntity> Items, int TotalCount)> GetPageAsync(string? searchText, int page, int pageSize, string customerType = "Accounts", CancellationToken cancellationToken = default);
    Task<CustomerEntity?> GetByIdAsync(long customerId, string customerType = "Accounts", CancellationToken cancellationToken = default);
    Task<string?> GetNextCodeAsync(string customerType = "Accounts", CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetAgencyOptionsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetCustomerOptionsAsync(bool contactsOnly = false, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetContactOptionsAsync(CancellationToken cancellationToken = default);
    /// <summary>Companies only (CustomerType Accounts), for the "belongs to company" choice of a person.</summary>
    Task<IReadOnlyList<CustomerLookupOption>> GetCompanyOptionsAsync(CancellationToken cancellationToken = default);
    /// <summary>People (CustomerType Contacts) that belong to a company (CompanyRelateId = the company).</summary>
    Task<IReadOnlyList<CustomerEntity>> GetPeopleOfAsync(long companyId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Province>> GetProvincesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetGenericOptionsAsync(string tableName, CancellationToken cancellationToken = default);
    Task<long> SaveAsync(CustomerEntity customer, CancellationToken cancellationToken = default);
    Task DeleteAsync(long customerId, string customerType = "Accounts", CancellationToken cancellationToken = default);
}
