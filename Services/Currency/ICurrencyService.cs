using CurrencyEntity = UB.Web.Data.Entities.Currency;

namespace UB.Web.Services.Currency;

public interface ICurrencyService
{
    Task<(IReadOnlyList<CurrencyEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CurrencyEntity?> GetByIdAsync(
        long currencyId,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        CurrencyEntity currency,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long currencyId,
        CancellationToken cancellationToken = default);
}
