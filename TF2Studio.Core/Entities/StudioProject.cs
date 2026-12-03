using TF2Studio.Core.Enums;

namespace TF2Studio.Core.Entities;

/// <summary>
/// Representa un proyecto guardado en formato .tf2studio.json.
/// </summary>
public sealed class StudioProject
{
    public const string CurrentSchemaVersion = "2.0";

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public ProjectType Type { get; set; } = ProjectType.Hud;
    public string SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string RootDirectory { get; set; } = string.Empty;
    public string ProjectFilePath { get; set; } = string.Empty;
    public bool CopiedFromDefaultTemplate { get; set; }
    public ModelCategory? SelectedModelCategory { get; set; }
    public ProjectExtrasConfig? Extras { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

