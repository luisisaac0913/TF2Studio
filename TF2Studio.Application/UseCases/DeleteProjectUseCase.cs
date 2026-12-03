using TF2Studio.Application.Interfaces;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Results;

namespace TF2Studio.Application.UseCases;

/// <summary>
/// Elimina un proyecto de la lista de recientes y, opcionalmente, su carpeta del disco.
/// </summary>
public sealed class DeleteProjectUseCase
{
    private readonly IRecentProjectsStore _recentProjectsStore;

    public DeleteProjectUseCase(IRecentProjectsStore recentProjectsStore)
    {
        _recentProjectsStore = recentProjectsStore;
    }

    public async Task<Result> ExecuteAsync(
        DeleteProjectRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ProjectFilePath))
        {
            return Result.Failure("Project.EmptyPath", "La ruta del proyecto es obligatoria.");
        }

        var fullProjectPath = Path.GetFullPath(request.ProjectFilePath);
        if (request.DeleteFromDisk)
        {
            var projectDir = Path.GetDirectoryName(fullProjectPath);
            if (!string.IsNullOrEmpty(projectDir) && Directory.Exists(projectDir))
            {
                try
                {
                    Directory.Delete(projectDir, recursive: true);
                }
                catch (Exception ex)
                {
                    return Result.Failure(
                        "Project.DeleteFailed",
                        $"No se pudo borrar la carpeta del proyecto: {ex.Message}");
                }
            }
        }

        return await _recentProjectsStore.RemoveAsync(fullProjectPath, cancellationToken);
    }
}

