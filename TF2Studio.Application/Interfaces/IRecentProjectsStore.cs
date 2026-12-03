using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;

namespace TF2Studio.Application.Interfaces;

public interface IRecentProjectsStore
{
    Task<Result<IReadOnlyList<RecentProjectEntry>>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Result> UpsertAsync(RecentProjectEntry entry, CancellationToken cancellationToken = default);
    Task<Result> RemoveAsync(string projectFilePath, CancellationToken cancellationToken = default);
}

