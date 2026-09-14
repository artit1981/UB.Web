using ProvinceEntity = UB.Web.Data.Entities.Province;

namespace UB.Web.Services.ProvinceMaster;

public interface IProvinceService
{
    Task<(IReadOnlyList<ProvinceEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProvinceEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<ProvinceEntity?> GetByIdAsync(
        int provinceId,
        CancellationToken cancellationToken = default);

    Task<int> SaveAsync(
        ProvinceEntity province,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        int provinceId,
        CancellationToken cancellationToken = default);
}
