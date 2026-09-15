using ProductEntity = UB.Web.Data.Entities.Product;
using UB.Web.Models.Product;

namespace UB.Web.Services.Product;

public interface IProductService
{
    Task<IReadOnlyList<ProductEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<ProductEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<string?> GetNextCodeAsync(
        CancellationToken cancellationToken = default);

    Task<ProductEntity?> GetByIdAsync(
        long productId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductLocationItem>> GetProductLocationsAsync(
        long productId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UB.Web.Data.Entities.Location>> GetLocationsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UB.Web.Data.Entities.LocationDetail>> GetLocationDetailsAsync(
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        ProductEntity product,
        bool useRunningFormat = false,
        CancellationToken cancellationToken = default,
        IReadOnlyList<ProductLocationItem>? productLocations = null);

    Task DeleteAsync(
        long productId,
        CancellationToken cancellationToken = default);
}