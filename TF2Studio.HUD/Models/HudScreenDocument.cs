using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Models;

/// <summary>
/// Documento de pantalla HUD (.res) cargado en memoria junto con sus elementos y AST VDF.
/// </summary>
public sealed class HudScreenDocument
{
    public required string ScreenId { get; init; }
    public required string DisplayName { get; init; }
    public required string RelativePath { get; init; }
    public required string FilePath { get; init; }
    public string? HudRootDirectory { get; init; }
    public required VdfDocument VdfDocument { get; init; }
    public VdfBlockNode? RootBlock { get; init; }
    public string? TargetBlockName { get; init; }
    public bool IsVirtualHudLayoutScreen => !string.IsNullOrWhiteSpace(TargetBlockName);
    public VdfDocument? HudLayoutDocument { get; set; }
    public string? HudLayoutFilePath { get; set; }
    public HudVisualElement? HudLayoutContainer { get; set; }
    public VdfDocument? PvpRankDocument { get; set; }
    public string? PvpRankFilePath { get; set; }
    public bool IsMinmodeLayoutActive { get; set; }
    public List<HudVisualElement> Elements { get; } = [];
    public List<string> Warnings { get; } = [];
}

