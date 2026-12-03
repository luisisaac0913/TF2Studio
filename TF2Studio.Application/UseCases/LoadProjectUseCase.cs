using TF2Studio.Application.Interfaces;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.Core.Results;
using TF2Studio.Core.Validation;

namespace TF2Studio.Application.UseCases;

/// <summary>
/// Abre un proyecto .tf2studio.json existente o importa una carpeta HUD válida de TF2.
/// </summary>
public sealed class LoadProjectUseCase
{
    private readonly IProjectRepository _projectRepository;
    private readonly IRecentProjectsStore _recentProjectsStore;

    public LoadProjectUseCase(
        IProjectRepository projectRepository,
        IRecentProjectsStore recentProjectsStore)
    {
        _projectRepository = projectRepository;
        _recentProjectsStore = recentProjectsStore;
    }

    public async Task<Result<LoadedProject>> ExecuteAsync(
        string fileOrDirectoryPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(fileOrDirectoryPath))
        {
            return Result<LoadedProject>.Failure("Project.EmptyPath", "Selecciona un archivo o carpeta de proyecto.");
        }

        var trimmed = fileOrDirectoryPath.Trim();

        if (Directory.Exists(trimmed))
        {
            return await LoadFromDirectoryAsync(trimmed, cancellationToken);
        }

        if (!File.Exists(trimmed))
        {
            return Result<LoadedProject>.Failure(
                "Project.NotFound",
                $"No se encontró el proyecto en '{trimmed}'.");
        }

        if (string.Equals(Path.GetFileName(trimmed), "info.vdf", StringComparison.OrdinalIgnoreCase))
        {
            var parent = Path.GetDirectoryName(trimmed);
            return string.IsNullOrEmpty(parent)
                ? Result<LoadedProject>.Failure("Project.InvalidHudFolder", "No se pudo determinar la carpeta del HUD.")
                : await LoadFromDirectoryAsync(parent, cancellationToken);
        }

        return await LoadProjectFileAsync(trimmed, cancellationToken);
    }

    private async Task<Result<LoadedProject>> LoadProjectFileAsync(
        string projectFilePath,
        CancellationToken cancellationToken)
    {
        var loadResult = await _projectRepository.LoadAsync(projectFilePath, cancellationToken);
        if (loadResult.IsFailure)
        {
            return Result<LoadedProject>.Failure(loadResult.ErrorCode!, loadResult.ErrorMessage!);
        }

        var project = loadResult.Value!;
        project.ProjectFilePath = Path.GetFullPath(projectFilePath);
        project.RootDirectory = Path.GetDirectoryName(project.ProjectFilePath) ?? project.RootDirectory;

        await _recentProjectsStore.UpsertAsync(RecentEntryMapper.ToRecentEntry(project), cancellationToken);
        return Result<LoadedProject>.Success(new LoadedProject(project, WasImportedFromHudFolder: false));
    }

    private async Task<Result<LoadedProject>> LoadFromDirectoryAsync(
        string directoryPath,
        CancellationToken cancellationToken)
    {
        var fullDirectory = Path.GetFullPath(directoryPath);
        var existingProjectFile = Directory
            .EnumerateFiles(fullDirectory, "*.tf2studio.json", SearchOption.TopDirectoryOnly)
            .FirstOrDefault();

        if (existingProjectFile is not null)
        {
            return await LoadProjectFileAsync(existingProjectFile, cancellationToken);
        }

        var hasInfoVdf = File.Exists(Path.Combine(fullDirectory, "info.vdf"));
        var hasResourceUi = Directory.Exists(Path.Combine(fullDirectory, "resource", "ui"));
        if (!hasInfoVdf && !hasResourceUi)
        {
            return Result<LoadedProject>.Failure(
                "Project.InvalidHudFolder",
                "La carpeta seleccionada no contiene un archivo .tf2studio.json ni una estructura válida de HUD de TF2 (info.vdf o resource/ui).");
        }

        var folderName = new DirectoryInfo(fullDirectory).Name;
        var validNameResult = ProjectValidator.ValidateProjectName(folderName);
        var projectName = validNameResult.IsSuccess ? validNameResult.Value! : "HUD_Importado";

        var now = DateTimeOffset.UtcNow;
        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = projectName,
            Type = ProjectType.Hud,
            SchemaVersion = StudioProject.CurrentSchemaVersion,
            RootDirectory = fullDirectory,
            ProjectFilePath = ProjectValidator.BuildProjectFilePath(fullDirectory, projectName),
            CopiedFromDefaultTemplate = false,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        var saveResult = await _projectRepository.SaveAsync(project, cancellationToken);
        if (saveResult.IsFailure)
        {
            return Result<LoadedProject>.Failure(saveResult.ErrorCode!, saveResult.ErrorMessage!);
        }

        await _recentProjectsStore.UpsertAsync(RecentEntryMapper.ToRecentEntry(project, now), cancellationToken);
        return Result<LoadedProject>.Success(new LoadedProject(project, WasImportedFromHudFolder: true));
    }
}

