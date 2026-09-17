using VatTypeEntity = UB.Web.Data.Entities.VatType;

namespace UB.Web.Services.VatType;

public interface IVatTypeService
{
    Task<(IReadOnlyList<VatTypeEntity> Items, int TotalCount)> GetPageAsync(string? searchText, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<VatTypeEntity?> GetByIdAsync(long vatTypeId, CancellationToken cancellationToken = default);
    Task<long> SaveAsync(VatTypeEntity vatType, CancellationToken cancellationToken = default);
    Task DeleteAsync(long vatTypeId, CancellationToken cancellationToken = default);
}
