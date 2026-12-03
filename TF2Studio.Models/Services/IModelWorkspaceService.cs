using TF2Studio.Core.DTOs;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.Core.Results;
using TF2Studio.Models.Entities;

namespace TF2Studio.Models.Services;

public interface IModelWorkspaceService
{
    Task<Result<ModelImportResult>> ImportModelFileAsync(
        StudioProject project,
        string sourceFilePath,
        ModelCategory category,
        CancellationToken cancellationToken = default);

    Task<Result<ModelImportResult>> ImportModelFolderAsync(
        StudioProject project,
        string sourceFolderPath,
        ModelCategory category,
        CancellationToken cancellationToken = default);

    Task<ModelValidationResult> ValidateProjectAsync(
        StudioProject project,
        CancellationToken cancellationToken = default);

    Task<Result<ModelZipExportResult>> ExportToZipAsync(
        StudioProject project,
        string destinationZipPath,
        CancellationToken cancellationToken = default);

    Task<Result<ModelInstallResult>> InstallToTf2CustomAsync(
        StudioProject project,
        Tf2InstallationInfo tf2Installation,
        bool overwriteConfirmed,
        CancellationToken cancellationToken = default);
}

