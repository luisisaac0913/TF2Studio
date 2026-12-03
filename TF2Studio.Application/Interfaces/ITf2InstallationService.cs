using TF2Studio.Core.DTOs;
using TF2Studio.Core.Results;

namespace TF2Studio.Application.Interfaces;

/// <summary>
/// Detecta, valida y persiste la carpeta de Team Fortress 2 (tf/ y tf/custom/).
/// </summary>
public interface ITf2InstallationService
{
    Task<Tf2InstallationInfo> DetectAsync(CancellationToken cancellationToken = default);
    Result<Tf2InstallationInfo> ResolveFromSelectedPath(string? selectedPath);
    Task<Result<Tf2InstallationInfo>> SaveManualDirectoryAsync(string selectedPath, CancellationToken cancellationToken = default);
}

