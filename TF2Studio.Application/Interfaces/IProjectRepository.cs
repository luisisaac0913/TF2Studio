using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;

namespace TF2Studio.Application.Interfaces;

public interface IProjectRepository
{
    Task<Result> SaveAsync(StudioProject project, CancellationToken cancellationToken = default);
    Task<Result<StudioProject>> LoadAsync(string projectFilePath, CancellationToken cancellationToken = default);
}

