using OpportunityStageEntity = UB.Web.Data.Entities.OpportunityStage;

namespace UB.Web.Services.OpportunityStageMaster;

public interface IOpportunityStageService
{
    Task<(IReadOnlyList<OpportunityStageEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OpportunityStageEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<OpportunityStageEntity?> GetByIdAsync(
        long opportunityStageId,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        OpportunityStageEntity opportunityStage,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long opportunityStageId,
        CancellationToken cancellationToken = default);
}