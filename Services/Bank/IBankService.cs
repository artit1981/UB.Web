using BankEntity = UB.Web.Data.Entities.Bank;

namespace UB.Web.Services.Bank;

public interface IBankService
{
    Task<(IReadOnlyList<BankEntity> Items, int TotalCount)> GetPageAsync(string? searchText, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<BankEntity?> GetByIdAsync(long bankId, CancellationToken cancellationToken = default);
    Task<long> SaveAsync(BankEntity bank, CancellationToken cancellationToken = default);
    Task DeleteAsync(long bankId, CancellationToken cancellationToken = default);
}
