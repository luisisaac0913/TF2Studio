using System.IO.Compression;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.Core.Results;
using TF2Studio.Models.Entities;

namespace TF2Studio.Models.Services;

/// <summary>
/// Servicio principal de importación, validación, empaquetado .zip e instalación en tf/custom para modelos 3D.
/// </summary>
public sealed class ModelWorkspaceService : IModelWorkspaceService
{
    private static readonly string[] CompanionMdlExtensions =
    [
        ".mdl",
        ".dx90.vtx",
        ".dx80.vtx",
        ".sw.vtx",
        ".vtx",
        ".vvd",
        ".phy",
        ".ani"
    ];

    public async Task<Result<ModelImportResult>> ImportModelFileAsync(
        StudioProject project,
        string sourceFilePath,
        ModelCategory category,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
            {
                return Result<ModelImportResult>.Failure("Model.FileNotFound", "No se encontró el archivo seleccionado.");
            }

            Directory.CreateDirectory(project.RootDirectory);
            var ext = Path.GetExtension(sourceFilePath).ToLowerInvariant();
            if (ext == ".zip")
            {
                return await ImportFromZipAsync(project, sourceFilePath, category, cancellationToken);
            }

            var categoryFolder = category == ModelCategory.Character ? "player" : "weapons";
            string? primaryLocalPath = null;
            var copied = 0;

            if (ext == ".mdl")
            {
                var sourceDir = Path.GetDirectoryName(sourceFilePath)!;
                var baseName = Path.GetFileNameWithoutExtension(sourceFilePath);
                var relativeBaseDir = ExtractRelativeUnderRoot(sourceDir, "models")
                    ?? Path.Combine("models", "custom", categoryFolder);

                var targetDir = Path.Combine(project.RootDirectory, relativeBaseDir);
                Directory.CreateDirectory(targetDir);

                foreach (var companionExt in CompanionMdlExtensions)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var candidate = Path.Combine(sourceDir, baseName + companionExt);
                    if (File.Exists(candidate))
                    {
                        var dest = Path.Combine(targetDir, baseName + companionExt);
                        await CopyFileAsync(candidate, dest, cancellationToken);
                        copied++;
                        if (companionExt == ".mdl")
                        {
                            primaryLocalPath = dest;
                        }
                    }
                }

                // Copiar carpeta materials/ hermana si el .mdl proviene de una estructura de mod Source
                var materialsRoot = TryLocateSiblingMaterialsDirectory(sourceDir);
                if (materialsRoot is not null)
                {
                    copied += await CopyDirectoryFilteredAsync(
                        materialsRoot,
                        Path.Combine(project.RootDirectory, "materials"),
                        cancellationToken);
                }
            }
            else
            {
                var targetDir = Path.Combine(project.RootDirectory, "models", "custom", categoryFolder);
                Directory.CreateDirectory(targetDir);

                var fileName = Path.GetFileName(sourceFilePath);
                var dest = Path.Combine(targetDir, fileName);
                await CopyFileAsync(sourceFilePath, dest, cancellationToken);
                primaryLocalPath = dest;
                copied++;

                // Para .obj, copiar .mtl o texturas acompañantes si existen en la misma carpeta
                var sourceDir = Path.GetDirectoryName(sourceFilePath)!;
                var baseName = Path.GetFileNameWithoutExtension(sourceFilePath);
                var mtlSource = Path.Combine(sourceDir, $"{baseName}.mtl");
                if (File.Exists(mtlSource))
                {
                    await CopyFileAsync(mtlSource, Path.Combine(targetDir, $"{baseName}.mtl"), cancellationToken);
                    copied++;
                }
            }

            var validation = Tf2ModelValidator.ValidateProjectDirectory(project.RootDirectory);
            var primaryRel = primaryLocalPath is not null
                ? Path.GetRelativePath(project.RootDirectory, primaryLocalPath).Replace('\\', '/')
                : string.Empty;

            return Result<ModelImportResult>.Success(new ModelImportResult(
                primaryRel,
                primaryLocalPath,
                copied,
                validation));
        }
        catch (Exception ex)
        {
            return Result<ModelImportResult>.Failure("Model.ImportFailed", $"No se pudo importar el modelo: {ex.Message}");
        }
    }

    public async Task<Result<ModelImportResult>> ImportModelFolderAsync(
        StudioProject project,
        string sourceFolderPath,
        ModelCategory category,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(sourceFolderPath) || !Directory.Exists(sourceFolderPath))
            {
                return Result<ModelImportResult>.Failure("Model.FolderNotFound", "La carpeta seleccionada no existe.");
            }

            Directory.CreateDirectory(project.RootDirectory);
            var copied = 0;

            var modelsSrc = Path.Combine(sourceFolderPath, "models");
            var materialsSrc = Path.Combine(sourceFolderPath, "materials");
            var hasStructuredFolders = Directory.Exists(modelsSrc) || Directory.Exists(materialsSrc);

            if (hasStructuredFolders)
            {
                if (Directory.Exists(modelsSrc))
                {
                    copied += await CopyDirectoryFilteredAsync(
                        modelsSrc,
                        Path.Combine(project.RootDirectory, "models"),
                        cancellationToken);
                }

                if (Directory.Exists(materialsSrc))
                {
                    copied += await CopyDirectoryFilteredAsync(
                        materialsSrc,
                        Path.Combine(project.RootDirectory, "materials"),
                        cancellationToken);
                }

                var infoVdf = Path.Combine(sourceFolderPath, "info.vdf");
                if (File.Exists(infoVdf))
                {
                    await CopyFileAsync(infoVdf, Path.Combine(project.RootDirectory, "info.vdf"), cancellationToken);
                    copied++;
                }
            }
            else
            {
                var categoryFolder = category == ModelCategory.Character ? "player" : "weapons";
                foreach (var file in Directory.EnumerateFiles(sourceFolderPath, "*.*", SearchOption.AllDirectories))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var ext = Path.GetExtension(file).ToLowerInvariant();
                    var rel = Path.GetRelativePath(sourceFolderPath, file);
                    var targetRoot = ext is ".vmt" or ".vtf"
                        ? Path.Combine(project.RootDirectory, "materials", "custom", categoryFolder)
                        : Path.Combine(project.RootDirectory, "models", "custom", categoryFolder);

                    var dest = Path.Combine(targetRoot, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    await CopyFileAsync(file, dest, cancellationToken);
                    copied++;
                }
            }

            var validation = Tf2ModelValidator.ValidateProjectDirectory(project.RootDirectory);
            var primaryRel = FindPrimaryModelRelativePath(project.RootDirectory) ?? string.Empty;
            var primaryLocal = string.IsNullOrEmpty(primaryRel)
                ? null
                : Path.Combine(project.RootDirectory, primaryRel.Replace('/', Path.DirectorySeparatorChar));

            return Result<ModelImportResult>.Success(new ModelImportResult(
                primaryRel,
                primaryLocal,
                copied,
                validation));
        }
        catch (Exception ex)
        {
            return Result<ModelImportResult>.Failure("Model.FolderImportFailed", $"No se pudo importar la carpeta: {ex.Message}");
        }
    }

    public Task<ModelValidationResult> ValidateProjectAsync(
        StudioProject project,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Tf2ModelValidator.ValidateProjectDirectory(project.RootDirectory));
    }

    public Task<Result<ModelZipExportResult>> ExportToZipAsync(
        StudioProject project,
        string destinationZipPath,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(destinationZipPath))
            {
                return Task.FromResult(Result<ModelZipExportResult>.Failure("Model.InvalidZipPath", "Debes indicar una ruta destino para el archivo .zip."));
            }

            var validation = Tf2ModelValidator.ValidateProjectDirectory(project.RootDirectory);
            var filesToPackage = CollectPackageableFiles(project.RootDirectory);
            if (filesToPackage.Count == 0)
            {
                return Task.FromResult(Result<ModelZipExportResult>.Failure(
                    "Model.NothingToExport",
                    "No hay archivos en 'models/' ni 'materials/' para empaquetar. Importa primero un modelo."));
            }

            var fullZipPath = Path.GetFullPath(destinationZipPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullZipPath)!);
            var tempZipPath = $"{fullZipPath}.tmp";
            if (File.Exists(tempZipPath))
            {
                File.Delete(tempZipPath);
            }

            using (var archive = ZipFile.Open(tempZipPath, ZipArchiveMode.Create))
            {
                foreach (var (fullPath, entryName) in filesToPackage)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    archive.CreateEntryFromFile(fullPath, entryName, CompressionLevel.Optimal);
                }
            }

            if (File.Exists(fullZipPath))
            {
                File.Delete(fullZipPath);
            }

            File.Move(tempZipPath, fullZipPath);

            var warnings = new List<string>(validation.Warnings);
            if (!validation.IsTf2Ready)
            {
                warnings.Add("El paquete .zip se generó con los archivos actuales, pero aún faltan archivos compilados de Source (.mdl/.dx90.vtx/.vvd o materials/) para cargarlo directamente en TF2.");
            }

            return Task.FromResult(Result<ModelZipExportResult>.Success(new ModelZipExportResult(
                fullZipPath,
                filesToPackage.Count,
                validation,
                warnings)));
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result<ModelZipExportResult>.Failure("Model.ExportZipFailed", $"Error al generar el .zip: {ex.Message}"));
        }
    }

    public async Task<Result<ModelInstallResult>> InstallToTf2CustomAsync(
        StudioProject project,
        Tf2InstallationInfo tf2Installation,
        bool overwriteConfirmed,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!tf2Installation.IsValid || string.IsNullOrWhiteSpace(tf2Installation.CustomDirectory))
            {
                return Result<ModelInstallResult>.Failure(
                    "Model.Tf2NotConfigured",
                    "No se ha configurado una carpeta válida 'tf/' o 'tf/custom/' de Team Fortress 2.");
            }

            var filesToInstall = CollectPackageableFiles(project.RootDirectory);
            if (filesToInstall.Count == 0)
            {
                return Result<ModelInstallResult>.Failure(
                    "Model.NothingToInstall",
                    "No hay archivos de modelo o materiales en el proyecto para incrustar en TF2. Importa primero un modelo.");
            }

            Directory.CreateDirectory(tf2Installation.CustomDirectory);
            var folderName = SanitizeFolderName(project.Name);
            var targetDir = Path.Combine(tf2Installation.CustomDirectory, folderName);

            string? backupDir = null;
            if (Directory.Exists(targetDir))
            {
                if (!overwriteConfirmed)
                {
                    return Result<ModelInstallResult>.Failure(
                        "Model.OverwriteConfirmationRequired",
                        $"Ya existe '{folderName}' en tf/custom/. Confirma para respaldarlo en Backups/ y reemplazarlo.");
                }

                backupDir = Path.Combine(
                    project.RootDirectory,
                    "Backups",
                    $"tf_custom_{folderName}_{DateTimeOffset.Now:yyyyMMdd_HHmmss}");
                await CopyDirectoryFilteredAsync(targetDir, backupDir, cancellationToken);
                Directory.Delete(targetDir, recursive: true);
            }

            Directory.CreateDirectory(targetDir);
            var copied = 0;
            foreach (var (sourceFile, relativePath) in filesToInstall)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var destPath = Path.Combine(targetDir, relativePath.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                await CopyFileAsync(sourceFile, destPath, cancellationToken);
                copied++;
            }

            var validation = Tf2ModelValidator.ValidateProjectDirectory(project.RootDirectory);
            var warnings = new List<string>(validation.Warnings);
            if (!validation.IsTf2Ready)
            {
                warnings.Add("Se crearon las carpetas en tf/custom/, pero recuerda que TF2 requiere archivos compilados (.mdl, .dx90.vtx, .vvd) y materiales (.vmt/.vtf) para renderizar el modelo en el juego.");
            }

            return Result<ModelInstallResult>.Success(new ModelInstallResult(
                targetDir,
                backupDir,
                copied,
                validation,
                warnings));
        }
        catch (Exception ex)
        {
            return Result<ModelInstallResult>.Failure("Model.InstallFailed", $"No se pudo incrustar el modelo en TF2: {ex.Message}");
        }
    }

    private async Task<Result<ModelImportResult>> ImportFromZipAsync(
        StudioProject project,
        string zipFilePath,
        ModelCategory category,
        CancellationToken cancellationToken)
    {
        var categoryFolder = category == ModelCategory.Character ? "player" : "weapons";
        var copied = 0;

        using (var archive = ZipFile.OpenRead(zipFilePath))
        {
            var entries = archive.Entries
                .Where(e => !string.IsNullOrEmpty(e.Name))
                .ToList();

            foreach (var entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var normalized = entry.FullName.Replace('\\', '/').TrimStart('/');
                if (normalized.Contains("..", StringComparison.Ordinal))
                {
                    continue;
                }

                var relativeTarget = NormalizeArchiveEntryRelativePath(normalized, categoryFolder);
                var destPath = Path.GetFullPath(Path.Combine(
                    project.RootDirectory,
                    relativeTarget.Replace('/', Path.DirectorySeparatorChar)));

                if (!destPath.StartsWith(Path.GetFullPath(project.RootDirectory), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                await using var entryStream = entry.Open();
                await using var fileStream = File.Create(destPath);
                await entryStream.CopyToAsync(fileStream, cancellationToken);
                copied++;
            }
        }

        var validation = Tf2ModelValidator.ValidateProjectDirectory(project.RootDirectory);
        var primaryRel = FindPrimaryModelRelativePath(project.RootDirectory) ?? string.Empty;
        var primaryLocal = string.IsNullOrEmpty(primaryRel)
            ? null
            : Path.Combine(project.RootDirectory, primaryRel.Replace('/', Path.DirectorySeparatorChar));

        return Result<ModelImportResult>.Success(new ModelImportResult(
            primaryRel,
            primaryLocal,
            copied,
            validation));
    }

    private static string NormalizeArchiveEntryRelativePath(string normalizedEntry, string categoryFolder)
    {
        var segments = normalizedEntry.Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < segments.Length; i++)
        {
            if (segments[i].Equals("models", StringComparison.OrdinalIgnoreCase) ||
                segments[i].Equals("materials", StringComparison.OrdinalIgnoreCase) ||
                segments[i].Equals("info.vdf", StringComparison.OrdinalIgnoreCase))
            {
                return string.Join('/', segments[i..]);
            }
        }

        var ext = Path.GetExtension(normalizedEntry).ToLowerInvariant();
        if (ext is ".vmt" or ".vtf")
        {
            return $"materials/custom/{categoryFolder}/{Path.GetFileName(normalizedEntry)}";
        }

        return $"models/custom/{categoryFolder}/{Path.GetFileName(normalizedEntry)}";
    }

    private static List<(string FullPath, string EntryName)> CollectPackageableFiles(string projectDirectory)
    {
        var result = new List<(string FullPath, string EntryName)>();
        if (!Directory.Exists(projectDirectory))
        {
            return result;
        }

        foreach (var dirName in new[] { "models", "materials" })
        {
            var dirPath = Path.Combine(projectDirectory, dirName);
            if (!Directory.Exists(dirPath))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(dirPath, "*.*", SearchOption.AllDirectories)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var rel = Path.GetRelativePath(projectDirectory, file).Replace('\\', '/');
                result.Add((file, rel));
            }
        }

        var infoVdf = Path.Combine(projectDirectory, "info.vdf");
        if (File.Exists(infoVdf))
        {
            result.Add((infoVdf, "info.vdf"));
        }

        return result;
    }

    private static string? FindPrimaryModelRelativePath(string projectDirectory)
    {
        if (!Directory.Exists(projectDirectory))
        {
            return null;
        }

        var files = Directory.EnumerateFiles(projectDirectory, "*.*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(projectDirectory, f).Replace('\\', '/'))
            .Where(r => !r.StartsWith("Backups/", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
            .ThenBy(r => r, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return files.FirstOrDefault(r =>
            r.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase) ||
            r.EndsWith(".obj", StringComparison.OrdinalIgnoreCase) ||
            r.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) ||
            r.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) ||
            r.EndsWith(".gltf", StringComparison.OrdinalIgnoreCase));
    }

    private static string? ExtractRelativeUnderRoot(string directoryPath, string anchorFolderName)
    {
        var parts = directoryPath.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        var idx = Array.FindLastIndex(parts, p => p.Equals(anchorFolderName, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
        {
            return null;
        }

        return Path.Combine(parts[idx..]);
    }

    private static string? TryLocateSiblingMaterialsDirectory(string modelDir)
    {
        var current = new DirectoryInfo(modelDir);
        while (current is not null)
        {
            if (current.Name.Equals("models", StringComparison.OrdinalIgnoreCase) && current.Parent is not null)
            {
                var siblingMaterials = Path.Combine(current.Parent.FullName, "materials");
                return Directory.Exists(siblingMaterials) ? siblingMaterials : null;
            }

            current = current.Parent;
        }

        return null;
    }

    private static async Task<int> CopyDirectoryFilteredAsync(
        string sourceDir,
        string destDir,
        CancellationToken cancellationToken)
    {
        var count = 0;
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.EnumerateFiles(sourceDir, "*.*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rel = Path.GetRelativePath(sourceDir, file);
            var target = Path.Combine(destDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await CopyFileAsync(file, target, cancellationToken);
            count++;
        }

        return count;
    }

    private static async Task CopyFileAsync(string source, string destination, CancellationToken cancellationToken)
    {
        await using var srcStream = File.OpenRead(source);
        await using var dstStream = File.Create(destination);
        await srcStream.CopyToAsync(dstStream, cancellationToken);
    }

    private static string SanitizeFolderName(string projectName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(projectName.Trim().Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "tf2studio_model" : cleaned;
    }
}

