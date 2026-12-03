using TF2Studio.Core.Enums;

namespace TF2Studio.Core.Entities;

/// <summary>
/// Entrada almacenada en la lista local de proyectos recientes/guardados.
/// </summary>
public sealed class RecentProjectEntry
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ProjectType Type { get; set; }
    public string ProjectFilePath { get; set; } = string.Empty;
    public string RootDirectory { get; set; } = string.Empty;
    public DateTimeOffset LastOpenedAtUtc { get; set; }
    public bool ExistsOnDisk { get; set; } = true;
}

