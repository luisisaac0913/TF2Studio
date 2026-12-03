using TF2Studio.Core.DTOs;
using TF2Studio.Core.Results;

namespace TF2Studio.Application.Interfaces;

public interface IUpdateCheckService
{
    Task<Result<UpdateCheckResult>> CheckForUpdatesAsync(CancellationToken cancellationToken = default);
}

