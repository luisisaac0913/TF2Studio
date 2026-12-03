using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TF2Studio.Application.Interfaces;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Results;

namespace TF2Studio.Infrastructure.Templates;

/// <summary>
/// Localiza Templates/DefaultTF2/ junto al ejecutable o subiendo hacia la raíz de la solución
/// y prepara la estructura base de un proyecto HUD de TF2.
/// </summary>
public sealed class DefaultHudTemplateProvider : IProjectTemplateProvider
{
    private const int MaxParentSearchDepth = 10;
    private readonly ILogger<DefaultHudTemplateProvider> _logger;
    private readonly IReadOnlyList<string> _searchStartDirectories;

    [ActivatorUtilitiesConstructor]
    public DefaultHudTemplateProvider(ILogger<DefaultHudTemplateProvider> logger)
        : this(logger, [AppContext.BaseDirectory, Directory.GetCurrentDirectory()])
    {
    }

    public DefaultHudTemplateProvider(
        ILogger<DefaultHudTemplateProvider> logger,
        IEnumerable<string> searchStartDirectories)
    {
        _logger = logger;
        var normalized = searchStartDirectories
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        _searchStartDirectories = normalized.Length > 0
            ? normalized
            : [AppContext.BaseDirectory, Directory.GetCurrentDirectory()];
    }

    public async Task<Result<TemplatePopulationResult>> PopulateHudTemplateAsync(
        string projectRootDirectory,
        string projectName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(projectRootDirectory))
        {
            return Result<TemplatePopulationResult>.Failure(
                "Template.EmptyDestination",
                "La carpeta destino del HUD es obligatoria.");
        }

        try
        {
            var destinationRoot = Path.GetFullPath(projectRootDirectory);
            Directory.CreateDirectory(destinationRoot);

            var templatePath = ResolveTemplateDirectory();
            if (templatePath is not null && Directory.EnumerateFileSystemEntries(templatePath).Any())
            {
                var copiedCount = await CopyDirectoryAsync(templatePath, destinationRoot, cancellationToken);
                _logger.LogInformation(
                    "Plantilla base TF2 copiada desde {TemplatePath} hacia {Destination} ({Count} archivos).",
                    templatePath,
                    destinationRoot,
                    copiedCount);

                return Result<TemplatePopulationResult>.Success(
                    new TemplatePopulationResult(true, templatePath, copiedCount));
            }

            var createdCount = await InitializeBaseSkeletonAsync(destinationRoot, projectName, cancellationToken);
            _logger.LogInformation(
                "No se encontró Templates/DefaultTF2 con archivos; inicializada estructura base TF2 en {Destination}.",
                destinationRoot);

            return Result<TemplatePopulationResult>.Success(
                new TemplatePopulationResult(false, null, createdCount));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al preparar plantilla HUD en {Destination}", projectRootDirectory);
            return Result<TemplatePopulationResult>.Failure(
                "Template.PopulateFailed",
                $"No se pudo preparar la plantilla base del HUD: {ex.Message}");
        }
    }

    public string? ResolveTemplateDirectory()
    {
        string? firstExisting = null;

        foreach (var startDir in _searchStartDirectories)
        {
            var current = new DirectoryInfo(startDir);
            for (var depth = 0; current is not null && depth <= MaxParentSearchDepth; depth++)
            {
                var candidate = Path.Combine(current.FullName, "Templates", "DefaultTF2");
                if (Directory.Exists(candidate))
                {
                    firstExisting ??= candidate;
                    if (Directory.EnumerateFileSystemEntries(candidate).Any())
                    {
                        return candidate;
                    }
                }

                current = current.Parent;
            }
        }

        return firstExisting;
    }

    private static async Task<int> CopyDirectoryAsync(
        string sourceDirectory,
        string destinationDirectory,
        CancellationToken cancellationToken)
    {
        var filesCopied = 0;

        foreach (var dirPath in Directory.EnumerateDirectories(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relative = Path.GetRelativePath(sourceDirectory, dirPath);
            Directory.CreateDirectory(Path.Combine(destinationDirectory, relative));
        }

        foreach (var filePath in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relative = Path.GetRelativePath(sourceDirectory, filePath);
            var targetPath = Path.Combine(destinationDirectory, relative);
            var targetDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            await using var sourceStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            await using var targetStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None);
            await sourceStream.CopyToAsync(targetStream, cancellationToken);
            filesCopied++;
        }

        return filesCopied;
    }

    private static async Task<int> InitializeBaseSkeletonAsync(
        string destinationRoot,
        string projectName,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.Combine(destinationRoot, "resource", "ui"));
        Directory.CreateDirectory(Path.Combine(destinationRoot, "materials"));
        Directory.CreateDirectory(Path.Combine(destinationRoot, "scripts"));

        var safeName = projectName.Replace("\"", string.Empty, StringComparison.Ordinal).Trim();
        if (string.IsNullOrEmpty(safeName))
        {
            safeName = "TF2StudioHUD";
        }

        var infoVdfPath = Path.Combine(destinationRoot, "info.vdf");
        var infoVdfContent = $"\"{safeName}\"\n{{\n\t\"ui_version\"\t\"3\"\n}}\n";
        await File.WriteAllTextAsync(
            infoVdfPath,
            infoVdfContent,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            cancellationToken);

        return 1;
    }
}
