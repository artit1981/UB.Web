using BankAccountEntity = UB.Web.Data.Entities.BankAccount;
using BankEntity = UB.Web.Data.Entities.Bank;
using CustomerLookupEntity = UB.Web.Data.Entities.CustomerLookup;
using NoteEntity = UB.Web.Data.Entities.Note;

namespace UB.Web.Services.BankAccount;

public interface IBankAccountService
{
    Task<(IReadOnlyList<BankAccountEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<BankAccountEntity?> GetByIdAsync(
        long bankAccountId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BankEntity>> GetBanksAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CustomerLookupEntity>> GetCustomersAsync(
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        BankAccountEntity bankAccount, CancellationToken cancellationToken = default);

    Task<long> SaveWithNotesAsync(
        BankAccountEntity bankAccount,
        IReadOnlyList<NoteEntity> notes,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long bankAccountId, CancellationToken cancellationToken = default);
}
