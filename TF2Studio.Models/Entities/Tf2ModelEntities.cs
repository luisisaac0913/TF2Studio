using TF2Studio.Core.Enums;

namespace TF2Studio.Models.Entities;

public enum ModelSilhouetteType
{
    Default = 0,
    Character = 1,
    Rifle = 2,
    Launcher = 3,
    Shotgun = 4,
    Minigun = 5,
    Melee = 6,
    Medigun = 7,
    Pistol = 8
}

public enum ModelValidationSeverity
{
    Ready = 0,
    Warning = 1,
    Incomplete = 2
}

public sealed class Tf2ModelCatalogItem
{
    public required string Id { get; init; }
    public required string DisplayName { get; init; }
    public required ModelCategory Category { get; init; }
    public required string RelativeMdlPath { get; init; }
    public string Description { get; init; } = string.Empty;
    public bool IsImported { get; init; }
    public string? LocalFilePath { get; init; }
    public ModelSilhouetteType Silhouette { get; init; } = ModelSilhouetteType.Default;
    public double ApproxWidth { get; init; } = 1.6;
    public double ApproxHeight { get; init; } = 1.6;
    public double ApproxDepth { get; init; } = 1.6;
}

public sealed record MdlHeaderInfo(
    bool IsValid,
    string Signature,
    int Version,
    string InternalName,
    (float X, float Y, float Z) HullMin,
    (float X, float Y, float Z) HullMax,
    int TextureCount,
    int BodyPartCount);

public sealed record ObjMeshData(
    IReadOnlyList<(float X, float Y, float Z)> Positions,
    IReadOnlyList<(float X, float Y, float Z)> Normals,
    IReadOnlyList<int> Indices,
    (float X, float Y, float Z) BoundsMin,
    (float X, float Y, float Z) BoundsMax)
{
    public int TriangleCount => Indices.Count / 3;
}

public sealed record ModelValidationResult(
    ModelValidationSeverity Severity,
    bool IsTf2Ready,
    string SourceFormat,
    string Headline,
    IReadOnlyList<string> Details,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> MissingRequirements,
    IReadOnlyList<string> FoundFiles,
    MdlHeaderInfo? MdlMetadata = null);

public sealed record ModelImportResult(
    string PrimaryRelativePath,
    string? LocalModelFilePath,
    int FilesImported,
    ModelValidationResult Validation);

public sealed record ModelZipExportResult(
    string OutputZipPath,
    int FilesPackaged,
    ModelValidationResult Validation,
    IReadOnlyList<string> Warnings);

public sealed record ModelInstallResult(
    string InstalledDirectory,
    string? BackupDirectory,
    int FilesCopied,
    ModelValidationResult Validation,
    IReadOnlyList<string> Warnings);

