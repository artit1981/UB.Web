using ProductEntity = UB.Web.Data.Entities.Product;

namespace UB.Web.Services.Product;

public interface IProductService
{
    Task<IReadOnlyList<ProductEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<ProductEntity?> GetByIdAsync(
        long productId,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        ProductEntity product,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long productId,
        CancellationToken cancellationToken = default);
}