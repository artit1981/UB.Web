using RunningFormatSNEntity = UB.Web.Data.Entities.RunningFormatSN;

namespace UB.Web.Services.RunningFormatSN;

public interface IRunningFormatSNService
{
    Task<RunningFormatSNEntity?> GetAsync(CancellationToken cancellationToken = default);
    Task<string> PreviewAsync(RunningFormatSNEntity format, CancellationToken cancellationToken = default);
    Task SaveAsync(RunningFormatSNEntity format, bool isReset, CancellationToken cancellationToken = default);
}
