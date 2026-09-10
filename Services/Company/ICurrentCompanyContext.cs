using UB.Web.Models.Company;

namespace UB.Web.Services.Company;

public interface ICurrentCompanyContext
{
    bool IsSelected { get; }

    long CompanyId { get; }

    CurrentCompany? Company { get; }

    Task InitializeAsync(
        CancellationToken cancellationToken = default);

    Task RefreshAsync(
        CancellationToken cancellationToken = default);
}
