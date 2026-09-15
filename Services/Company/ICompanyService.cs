using UB.Web.Data.Entities;

using CompanyEntity = UB.Web.Data.Entities.Company;

namespace UB.Web.Services.Company;

public interface ICompanyService
{
    Task<IReadOnlyList<CompanyEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<CompanyEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CompanyEntity?> GetByIdAsync(
        long companyId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Province>> GetProvincesAsync(
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        CompanyEntity company,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long companyId,
        long? modifiedBy,
        CancellationToken cancellationToken = default);
}