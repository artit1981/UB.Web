using AdminUserEntity = UB.Web.Data.Entities.AdminUser;
using EmployeeEntity = UB.Web.Data.Entities.Employee;
using NoteEntity = UB.Web.Data.Entities.Note;
using UB.Web.Models.AdminUser;

namespace UB.Web.Services.AdminUser;

public interface IAdminUserService
{
    Task<(IReadOnlyList<AdminUserListItem> Items, int TotalCount)> GetPageAsync(string? searchText, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<AdminUserEntity?> GetByIdAsync(long userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EmployeeEntity>> GetEmployeeOptionsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(long Id, string Code, string? Remark)>> GetPrivilegeOptionsAsync(CancellationToken cancellationToken = default);
    Task<long> SaveAsync(AdminUserEntity user, string password, IReadOnlyList<NoteEntity> notes, CancellationToken cancellationToken = default);
    Task DeleteAsync(long userId, CancellationToken cancellationToken = default);
}
