using TF2Studio.Application.Interfaces;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.Core.Results;

namespace TF2Studio.Application.UseCases;

/// <summary>
/// Duplica un proyecto existente en disco con un nuevo identificador, nombre y entrada en recientes.
/// </summary>
public sealed class DuplicateProjectUseCase
{
    private readonly IProjectRepository _projectRepository;
    private readonly IRecentProjectsStore _recentProjectsStore;

    public DuplicateProjectUseCase(
        IProjectRepository projectRepository,
        IRecentProjectsStore recentProjectsStore)
    {
        _projectRepository = projectRepository;
        _recentProjectsStore = recentProjectsStore;
    }

    public async Task<Result<StudioProject>> ExecuteAsync(
        string sourceProjectFilePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceProjectFilePath))
        {
            return Result<StudioProject>.Failure("Project.EmptyPath", "La ruta del proyecto origen es obligatoria.");
        }

        var fullSourcePath = Path.GetFullPath(sourceProjectFilePath);
        StudioProject sourceProject;
        if (Path.GetFileName(fullSourcePath).Equals("info.vdf", StringComparison.OrdinalIgnoreCase))
        {
            var srcDir = Path.GetDirectoryName(fullSourcePath)!;
            sourceProject = new StudioProject
            {
                Id = Guid.NewGuid(),
                Name = Path.GetFileName(srcDir),
                Type = ProjectType.Hud,
                RootDirectory = srcDir,
                ProjectFilePath = fullSourcePath
            };
        }
        else
        {
            var loadResult = await _projectRepository.LoadAsync(fullSourcePath, cancellationToken);
            if (loadResult.IsFailure)
            {
                return Result<StudioProject>.Failure(loadResult.ErrorCode!, loadResult.ErrorMessage!);
            }

            sourceProject = loadResult.Value!;
        }

        var sourceRoot = string.IsNullOrWhiteSpace(sourceProject.RootDirectory)
            ? Path.GetDirectoryName(fullSourcePath)!
            : Path.GetFullPath(sourceProject.RootDirectory);
        if (!Directory.Exists(sourceRoot))
        {
            return Result<StudioProject>.Failure("Project.NotFound", $"No se encontró la carpeta '{sourceRoot}'.");
        }

        var parentDir = Directory.GetParent(sourceRoot)?.FullName ?? sourceRoot;
        var baseName = string.IsNullOrWhiteSpace(sourceProject.Name) ? "Proyecto" : sourceProject.Name.Trim();
        var duplicateName = $"{baseName}_Copia";
        var duplicateDir = Path.Combine(parentDir, duplicateName);
        var suffix = 2;
        while (Directory.Exists(duplicateDir))
        {
            duplicateName = $"{baseName}_Copia_{suffix}";
            duplicateDir = Path.Combine(parentDir, duplicateName);
            suffix++;
        }

        try
        {
            CopyDirectoryExcludingMetadata(sourceRoot, duplicateDir, cancellationToken);

            var now = DateTimeOffset.UtcNow;
            var duplicated = new StudioProject
            {
                Id = Guid.NewGuid(),
                Name = duplicateName,
                Type = sourceProject.Type,
                SchemaVersion = StudioProject.CurrentSchemaVersion,
                RootDirectory = duplicateDir,
                ProjectFilePath = Path.Combine(duplicateDir, $"{duplicateName}.tf2studio.json"),
                CopiedFromDefaultTemplate = sourceProject.CopiedFromDefaultTemplate,
                SelectedModelCategory = sourceProject.SelectedModelCategory,
                Extras = sourceProject.Extras?.Clone(),
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            var saveResult = await _projectRepository.SaveAsync(duplicated, cancellationToken);
            if (saveResult.IsFailure)
            {
                return Result<StudioProject>.Failure(saveResult.ErrorCode!, saveResult.ErrorMessage!);
            }

            await _recentProjectsStore.UpsertAsync(RecentEntryMapper.ToRecentEntry(duplicated, now), cancellationToken);
            return Result<StudioProject>.Success(duplicated);
        }
        catch (Exception ex)
        {
            return Result<StudioProject>.Failure("Project.DuplicateFailed", $"No se pudo duplicar el proyecto: {ex.Message}");
        }
    }

    private static void CopyDirectoryExcludingMetadata(
        string sourceRoot,
        string destinationRoot,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(destinationRoot);
        foreach (var filePath in Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rel = Path.GetRelativePath(sourceRoot, filePath);
            if (rel.StartsWith("Backups" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                rel.StartsWith("Backups/", StringComparison.OrdinalIgnoreCase) ||
                filePath.EndsWith(".tf2studio.json", StringComparison.OrdinalIgnoreCase) ||
                filePath.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) ||
                filePath.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var targetFile = Path.Combine(destinationRoot, rel);
            var targetDir = Path.GetDirectoryName(targetFile);
            if (!string.IsNullOrEmpty(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            File.Copy(filePath, targetFile, overwrite: true);
        }
    }
}

