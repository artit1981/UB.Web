using UB.Web.Models.ProductStock;

namespace UB.Web.Services.ProductStock;

public interface IProductStockService
{
    Task<IReadOnlyList<ProductStockLookupItem>> GetCategoriesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductStockLookupItem>> GetTypesAsync(long categoryId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductStockLookupItem>> GetGroupsAsync(long categoryId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductStockLookupItem>> GetBrandsAsync(long categoryId, CancellationToken cancellationToken = default);
    Task<ProductStockResult> GetStockAsync(long categoryId, long typeId, long groupId, long brandId, string? search = null, CancellationToken cancellationToken = default);
}
