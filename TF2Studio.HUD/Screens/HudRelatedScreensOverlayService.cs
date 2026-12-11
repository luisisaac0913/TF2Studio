using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Services;

namespace TF2Studio.HUD.Screens;

/// <summary>
/// Contorno fantasma no interactivo proveniente de otra pantalla relacionada del HUD de TF2.
/// </summary>
public sealed record HudRelatedScreenGhostOutline(
    string ScreenId,
    string ScreenDisplayName,
    string RelativePath,
    string ElementId,
    string Label,
    double X,
    double Y,
    double Width,
    double Height)
{
    public string DisplayTag => $"{ScreenDisplayName}: {Label}";
}

/// <summary>
/// Mapa bidireccional y generador de contornos fantasma entre pantallas que comparten vista en TF2
/// (Menú, En partida usando coordenadas de hudlayout.res, e Inventario/Equipamiento/Estadísticas).
/// </summary>
public sealed class HudRelatedScreensOverlayService
{
    private static readonly string[] MenuGroupPaths =
    [
        "resource/ui/mainmenuoverride.res",
        "resource/ui/matchmakingdashboard.res"
    ];

    private static readonly string[] InGameGroupPaths =
    [
        "resource/ui/hudplayerhealth.res",
        "resource/ui/hudammoweapons.res",
        "resource/ui/hudplayerclass.res",
        "resource/ui/hudmediccharge.res",
        "resource/ui/targetid.res"
    ];

    private static readonly string[] InventorySubpanelPaths =
    [
        "resource/ui/charinfoloadoutsubpanel.res",
        "resource/ui/classloadoutpanel.res",
        "resource/ui/statsummary_embedded.res"
    ];

    private const string CharInfoFramePath = "resource/ui/charinfopanel.res";

    private static readonly HashSet<string> InGamePathSet = new(InGameGroupPaths, StringComparer.OrdinalIgnoreCase);

    public static string NormalizeRelativePath(string? relativePath) =>
        string.IsNullOrWhiteSpace(relativePath)
            ? string.Empty
            : relativePath.Trim().Replace('\\', '/').TrimStart('/').ToLowerInvariant();

    public static bool HasRelatedScreens(string? activeRelativePath) =>
        GetRelatedScreenDefinitions(activeRelativePath).Count > 0;

    public static IReadOnlyList<HudScreenDefinition> GetRelatedScreenDefinitions(string? activeRelativePath)
    {
        var normalized = NormalizeRelativePath(activeRelativePath);
        if (string.IsNullOrEmpty(normalized))
        {
            return [];
        }

        var targetPaths = new List<string>();

        if (MenuGroupPaths.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            targetPaths.AddRange(MenuGroupPaths.Where(p => !string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase)));
        }
        else if (InGamePathSet.Contains(normalized))
        {
            targetPaths.AddRange(InGameGroupPaths.Where(p => !string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase)));
        }
        else if (string.Equals(normalized, CharInfoFramePath, StringComparison.OrdinalIgnoreCase))
        {
            targetPaths.AddRange(InventorySubpanelPaths);
        }
        else if (InventorySubpanelPaths.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            targetPaths.Add(CharInfoFramePath);
        }

        if (targetPaths.Count == 0)
        {
            return [];
        }

        var definitions = new List<HudScreenDefinition>(targetPaths.Count);
        foreach (var path in targetPaths)
        {
            var found = HudScreenCatalog.All.FirstOrDefault(s =>
                string.Equals(NormalizeRelativePath(s.RelativePath), path, StringComparison.OrdinalIgnoreCase));
            if (found is not null)
            {
                definitions.Add(found);
            }
        }

        return definitions;
    }

    public static string BuildTooltipDescription(string? activeRelativePath)
    {
        var related = GetRelatedScreenDefinitions(activeRelativePath);
        if (related.Count == 0)
        {
            return "Muestra contornos no interactivos de pantallas relacionadas al alinear elementos.";
        }

        var names = string.Join(", ", related.Select(r => r.DisplayName));
        return $"Muestra contornos fantasma de pantallas relacionadas ({names}) mientras mueves elementos o al mantener esta opción activa.";
    }

    public static async Task<IReadOnlyList<HudRelatedScreenGhostOutline>> BuildRelatedOutlinesAsync(
        StudioProject project,
        IHudScreenService screenService,
        string? activeRelativePath,
        double canvasWidth,
        double canvasHeight,
        bool useMinmode = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(screenService);

        var relatedDefs = GetRelatedScreenDefinitions(activeRelativePath);
        if (relatedDefs.Count == 0)
        {
            return [];
        }

        var outlines = new List<HudRelatedScreenGhostOutline>();
        foreach (var def in relatedDefs)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var loadResult = await screenService.LoadScreenAsync(project, def, cancellationToken);
            if (loadResult.IsFailure || loadResult.Value is null)
            {
                continue;
            }

            var doc = loadResult.Value;
            screenService.ResolveLayoutForMode(doc, useMinmode);
            outlines.AddRange(BuildOutlinesForDocument(def, doc, canvasWidth, canvasHeight));
        }

        return outlines;
    }

    public static IReadOnlyList<HudRelatedScreenGhostOutline> BuildOutlinesForDocument(
        HudScreenDefinition screenDefinition,
        HudScreenDocument? doc,
        double canvasWidth,
        double canvasHeight)
    {
        ArgumentNullException.ThrowIfNull(screenDefinition);
        if (doc is null)
        {
            return [];
        }

        var safeW = Math.Max(120.0, canvasWidth);
        var safeH = Math.Max(80.0, canvasHeight);
        var normalizedPath = NormalizeRelativePath(screenDefinition.RelativePath);
        var outlines = new List<HudRelatedScreenGhostOutline>();

        // 1. Pantallas En partida basadas en scripts/hudlayout.res (Salud, Munición, Carga Medic, Target ID, Retrato)
        if (InGamePathSet.Contains(normalizedPath))
        {
            if (doc.HudLayoutContainer is { } layoutContainer &&
                !layoutContainer.IsHiddenByUser &&
                IsVisibleInsideViewport(layoutContainer, safeW, safeH))
            {
                outlines.Add(CreateOutline(screenDefinition, layoutContainer, screenDefinition.DisplayName));
                return outlines;
            }

            // En hudplayerhealth.res el contenedor hermano es HudPlayerHealth (IsParentContainer)
            var siblingContainer = doc.Elements.FirstOrDefault(e =>
                e.IsParentContainer &&
                !e.IsHiddenByUser &&
                !HudPreviewVisibilityPolicy.IsFullscreenTransparentWrapper(e) &&
                IsVisibleInsideViewport(e, safeW, safeH));
            if (siblingContainer is not null)
            {
                outlines.Add(CreateOutline(screenDefinition, siblingContainer, screenDefinition.DisplayName));
                return outlines;
            }
        }

        // 2. Marco de Inventario y Estadísticas (charinfopanel.res): incluir sus guías de pestañas además de sus botones
        if (string.Equals(normalizedPath, CharInfoFramePath, StringComparison.OrdinalIgnoreCase))
        {
            var tabGuides = HudOverlayGeometry.BuildScreenContextualGuides(doc, new VguiLayoutResolver(), safeW, safeH, doc);
            foreach (var guide in tabGuides)
            {
                if (guide.Width >= 8.0 && guide.Height >= 8.0)
                {
                    outlines.Add(new HudRelatedScreenGhostOutline(
                        screenDefinition.Id,
                        screenDefinition.DisplayName,
                        screenDefinition.RelativePath,
                        guide.Label,
                        guide.Label,
                        guide.X,
                        guide.Y,
                        guide.Width,
                        guide.Height));
                }
            }
        }

        var includeAutoPreview = string.Equals(normalizedPath, "resource/ui/mainmenuoverride.res", StringComparison.OrdinalIgnoreCase);

        // 3. Elementos principales del documento (Menú / Dashboard / Inventario / Retrato de clase)
        foreach (var element in doc.Elements)
        {
            if (!HudOverlayGeometry.IsGhostOutlineCandidate(element, doc.Elements, safeW, safeH, includeAutoPreview: includeAutoPreview))
            {
                continue;
            }

            outlines.Add(CreateOutline(screenDefinition, element, HudOverlayGeometry.ResolveCompactLabel(element)));
        }

        return outlines;
    }

    private static bool IsVisibleInsideViewport(HudVisualElement element, double safeW, double safeH)
    {
        if (element.Alpha <= 0 || element.CanvasWidth < 8.0 || element.CanvasHeight < 8.0)
        {
            return false;
        }

        if (element.CanvasWidth >= safeW - 4.0 && element.CanvasHeight >= safeH - 4.0)
        {
            return false;
        }

        return element.CanvasX + element.CanvasWidth > 0.0 &&
               element.CanvasY + element.CanvasHeight > 0.0 &&
               element.CanvasX < safeW &&
               element.CanvasY < safeH;
    }

    private static HudRelatedScreenGhostOutline CreateOutline(
        HudScreenDefinition screenDefinition,
        HudVisualElement element,
        string label) =>
        new(
            screenDefinition.Id,
            screenDefinition.DisplayName,
            screenDefinition.RelativePath,
            element.Id,
            label,
            Math.Round(element.CanvasX, 1),
            Math.Round(element.CanvasY, 1),
            Math.Round(element.CanvasWidth, 1),
            Math.Round(element.CanvasHeight, 1));
}
