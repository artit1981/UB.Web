using ProductBrandEntity = UB.Web.Data.Entities.ProductBrand;

namespace UB.Web.Services.ProductBrandMaster;

public interface IProductBrandService
{
    Task<(IReadOnlyList<ProductBrandEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductBrandEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<ProductBrandEntity?> GetByIdAsync(
        long productBrandId,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        ProductBrandEntity productBrand,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long productBrandId,
        CancellationToken cancellationToken = default);
}
