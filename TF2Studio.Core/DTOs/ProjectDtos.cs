using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;

namespace TF2Studio.Core.DTOs;

public sealed record CreateProjectRequest(
    string Name,
    string ParentDirectory,
    ProjectType Type);

public sealed record TemplatePopulationResult(
    bool UsedBundledTemplate,
    string? SourceTemplatePath,
    int FilesCreatedOrCopied);

public sealed record RenameProjectRequest(
    string ProjectFilePath,
    string NewName);

public sealed record DeleteProjectRequest(
    string ProjectFilePath,
    bool DeleteFromDisk);

public sealed record DeleteProjectConfirmation(
    bool Confirmed,
    bool DeleteFromDisk);

public sealed record UpdateCheckResult(
    bool IsUpdateAvailable,
    string CurrentVersion,
    string Message);

public sealed record LoadedProject(
    StudioProject Project,
    bool WasImportedFromHudFolder = false);

public sealed record Tf2InstallationInfo(
    string TfDirectory,
    string CustomDirectory,
    bool IsValid,
    string DetectionSource);

public sealed record HudExportValidationResult(
    bool IsValid,
    string? ErrorMessage,
    IReadOnlyList<string> Warnings);

public sealed record HudInstallResult(
    string InstalledDirectory,
    string? BackupDirectory,
    int FilesCopied,
    IReadOnlyList<string> Warnings,
    int SkippedUnchangedCount = 0);

