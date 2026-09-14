using ProductTypeEntity = UB.Web.Data.Entities.ProductType;

namespace UB.Web.Services.ProductTypeMaster;

public interface IProductTypeService
{
    Task<(IReadOnlyList<ProductTypeEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductTypeEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<ProductTypeEntity?> GetByIdAsync(
        long productTypeId,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        ProductTypeEntity productType,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long productTypeId,
        CancellationToken cancellationToken = default);
}
