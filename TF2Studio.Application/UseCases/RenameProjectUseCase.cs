using TF2Studio.Application.Interfaces;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;
using TF2Studio.Core.Validation;

namespace TF2Studio.Application.UseCases;

/// <summary>
/// Cambia el nombre de un proyecto en su archivo .tf2studio.json y actualiza recientes.
/// </summary>
public sealed class RenameProjectUseCase
{
    private readonly IProjectRepository _projectRepository;
    private readonly IRecentProjectsStore _recentProjectsStore;

    public RenameProjectUseCase(
        IProjectRepository projectRepository,
        IRecentProjectsStore recentProjectsStore)
    {
        _projectRepository = projectRepository;
        _recentProjectsStore = recentProjectsStore;
    }

    public async Task<Result<StudioProject>> ExecuteAsync(
        RenameProjectRequest request,
        CancellationToken cancellationToken = default)
    {
        var nameResult = ProjectValidator.ValidateProjectName(request.NewName);
        if (nameResult.IsFailure)
        {
            return Result<StudioProject>.Failure(nameResult.ErrorCode!, nameResult.ErrorMessage!);
        }

        var loadResult = await _projectRepository.LoadAsync(request.ProjectFilePath, cancellationToken);
        if (loadResult.IsFailure)
        {
            return Result<StudioProject>.Failure(loadResult.ErrorCode!, loadResult.ErrorMessage!);
        }

        var project = loadResult.Value!;
        var oldFilePath = Path.GetFullPath(request.ProjectFilePath);
        var rootDirectory = Path.GetDirectoryName(oldFilePath) ?? project.RootDirectory;
        var newName = nameResult.Value!;
        var newFilePath = ProjectValidator.BuildProjectFilePath(rootDirectory, newName);

        if (!string.Equals(oldFilePath, newFilePath, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(newFilePath))
        {
            return Result<StudioProject>.Failure(
                "Project.RenameConflict",
                $"Ya existe un archivo de proyecto llamado '{Path.GetFileName(newFilePath)}'.");
        }

        project.Name = newName;
        project.RootDirectory = rootDirectory;
        project.ProjectFilePath = newFilePath;
        project.UpdatedAtUtc = DateTimeOffset.UtcNow;

        var saveResult = await _projectRepository.SaveAsync(project, cancellationToken);
        if (saveResult.IsFailure)
        {
            return Result<StudioProject>.Failure(saveResult.ErrorCode!, saveResult.ErrorMessage!);
        }

        if (!string.Equals(oldFilePath, newFilePath, StringComparison.OrdinalIgnoreCase))
        {
            if (File.Exists(oldFilePath))
            {
                File.Delete(oldFilePath);
            }

            await _recentProjectsStore.RemoveAsync(oldFilePath, cancellationToken);
        }

        await _recentProjectsStore.UpsertAsync(
            RecentEntryMapper.ToRecentEntry(project, project.UpdatedAtUtc),
            cancellationToken);

        return Result<StudioProject>.Success(project);
    }
}

