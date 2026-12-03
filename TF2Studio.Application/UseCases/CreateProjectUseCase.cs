using TF2Studio.Application.Interfaces;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.Core.Results;
using TF2Studio.Core.Validation;

namespace TF2Studio.Application.UseCases;

/// <summary>
/// Crea un proyecto HUD (copiando plantilla base TF2) o Modelo y lo registra en recientes.
/// </summary>
public sealed class CreateProjectUseCase
{
    private readonly IProjectRepository _projectRepository;
    private readonly IRecentProjectsStore _recentProjectsStore;
    private readonly IProjectTemplateProvider _templateProvider;

    public CreateProjectUseCase(
        IProjectRepository projectRepository,
        IRecentProjectsStore recentProjectsStore,
        IProjectTemplateProvider templateProvider)
    {
        _projectRepository = projectRepository;
        _recentProjectsStore = recentProjectsStore;
        _templateProvider = templateProvider;
    }

    public async Task<Result<StudioProject>> ExecuteAsync(
        CreateProjectRequest request,
        CancellationToken cancellationToken = default)
    {
        var nameResult = ProjectValidator.ValidateProjectName(request.Name);
        if (nameResult.IsFailure)
        {
            return Result<StudioProject>.Failure(nameResult.ErrorCode!, nameResult.ErrorMessage!);
        }

        var locationResult = ProjectValidator.ValidateParentDirectory(request.ParentDirectory);
        if (locationResult.IsFailure)
        {
            return Result<StudioProject>.Failure(locationResult.ErrorCode!, locationResult.ErrorMessage!);
        }

        var cleanName = nameResult.Value!;
        var parentDir = locationResult.Value!;
        var projectRoot = Path.Combine(parentDir, cleanName);

        if (Directory.Exists(projectRoot) && Directory.EnumerateFileSystemEntries(projectRoot).Any())
        {
            return Result<StudioProject>.Failure(
                "Project.DirectoryNotEmpty",
                $"La carpeta '{projectRoot}' ya existe y no está vacía.");
        }

        var createdDirectory = !Directory.Exists(projectRoot);
        try
        {
            Directory.CreateDirectory(projectRoot);

            var copiedFromTemplate = false;
            if (request.Type == ProjectType.Hud)
            {
                var templateResult = await _templateProvider.PopulateHudTemplateAsync(
                    projectRoot,
                    cleanName,
                    cancellationToken);

                if (templateResult.IsFailure)
                {
                    CleanupNewDirectory(createdDirectory, projectRoot);
                    return Result<StudioProject>.Failure(templateResult.ErrorCode!, templateResult.ErrorMessage!);
                }

                copiedFromTemplate = templateResult.Value!.UsedBundledTemplate;
            }

            var now = DateTimeOffset.UtcNow;
            var projectFilePath = ProjectValidator.BuildProjectFilePath(projectRoot, cleanName);
            var project = new StudioProject
            {
                Id = Guid.NewGuid(),
                Name = cleanName,
                Type = request.Type,
                SchemaVersion = StudioProject.CurrentSchemaVersion,
                RootDirectory = projectRoot,
                ProjectFilePath = projectFilePath,
                CopiedFromDefaultTemplate = copiedFromTemplate,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            var saveResult = await _projectRepository.SaveAsync(project, cancellationToken);
            if (saveResult.IsFailure)
            {
                CleanupNewDirectory(createdDirectory, projectRoot);
                return Result<StudioProject>.Failure(saveResult.ErrorCode!, saveResult.ErrorMessage!);
            }

            await _recentProjectsStore.UpsertAsync(RecentEntryMapper.ToRecentEntry(project, now), cancellationToken);
            return Result<StudioProject>.Success(project);
        }
        catch (Exception ex)
        {
            CleanupNewDirectory(createdDirectory, projectRoot);
            return Result<StudioProject>.Failure(
                "Project.CreateFailed",
                $"No se pudo crear el proyecto: {ex.Message}");
        }
    }

    private static void CleanupNewDirectory(bool createdDirectory, string projectRoot)
    {
        if (!createdDirectory || !Directory.Exists(projectRoot))
        {
            return;
        }

        try
        {
            Directory.Delete(projectRoot, recursive: true);
        }
        catch
        {
            // No ocultar el error original si la limpieza falla.
        }
    }
}

