using Microsoft.Extensions.Logging;
using TF2Studio.Application.Interfaces;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Results;

namespace TF2Studio.Infrastructure.Services;

public sealed class LocalUpdateCheckService : IUpdateCheckService
{
    private readonly IAppVersionProvider _versionProvider;
    private readonly ILogger<LocalUpdateCheckService> _logger;

    public LocalUpdateCheckService(
        IAppVersionProvider versionProvider,
        ILogger<LocalUpdateCheckService> logger)
    {
        _versionProvider = versionProvider;
        _logger = logger;
    }

    public Task<Result<UpdateCheckResult>> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Comprobación de actualizaciones ejecutada sobre {Version}.", _versionProvider.VersionLabel);
        var result = new UpdateCheckResult(
            IsUpdateAvailable: false,
            CurrentVersion: _versionProvider.VersionLabel,
            Message: $"Ya tienes la versión más reciente ({_versionProvider.VersionLabel}).");

        return Task.FromResult(Result<UpdateCheckResult>.Success(result));
    }
}

