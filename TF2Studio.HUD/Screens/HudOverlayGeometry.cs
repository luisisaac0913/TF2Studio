using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;

namespace TF2Studio.HUD.Screens;

public readonly record struct HudOverlayRect(double X, double Y, double Width, double Height);

public sealed record HudMainMenuGhostOutline(
    string Id,
    string Label,
    double X,
    double Y,
    double Width,
    double Height);

public sealed record HudScreenGuideOutline(
    string Label,
    double X,
    double Y,
    double Width,
    double Height,
    string? RoleHint = null);

public readonly record struct HudSelectionOverlayState(
    bool HasSelection,
    HudOverlayRect SelectionBounds,
    string Label,
    double LabelX,
    double LabelY,
    bool HasParentOutline,
    HudOverlayRect ParentBounds)
{
    public static HudSelectionOverlayState Empty { get; } = new(
        false,
        new HudOverlayRect(0, 0, 0, 0),
        string.Empty,
        0,
        0,
        false,
        new HudOverlayRect(0, 0, 0, 0));
}

public readonly record struct HudHoverOverlayState(
    bool HasHover,
    HudOverlayRect HoverBounds,
    string Label,
    double LabelX,
    double LabelY)
{
    public static HudHoverOverlayState Empty { get; } = new(
        false,
        new HudOverlayRect(0, 0, 0, 0),
        string.Empty,
        0,
        0);
}

/// <summary>
/// Resuelve cotas absolutas acumuladas en lienzo para elementos raíz e hijos anidados,
/// junto con la posición óptima de sus etiquetas flotantes.
/// </summary>
public static class HudOverlayGeometry
{
    private const double MinOverlayExtent = 2.0;
    private const double FloatingTagHeight = 18.0;

    public static HudOverlayRect ResolveAbsoluteBounds(
        HudVisualElement element,
        Func<HudVisualElement, HudOverlayRect?>? liveRectLookup = null)
    {
        ArgumentNullException.ThrowIfNull(element);

        var elementRect = GetDirectRect(element, liveRectLookup);
        var width = Math.Max(MinOverlayExtent, elementRect.Width);
        var height = Math.Max(MinOverlayExtent, elementRect.Height);

        if (!element.IsNestedChild || element.ParentContainerElement is null)
        {
            return new HudOverlayRect(
                Math.Round(elementRect.X, 1),
                Math.Round(elementRect.Y, 1),
                Math.Round(width, 1),
                Math.Round(height, 1));
        }

        // Acumular cadena de ancestros desde el primer ancestro no anidado hasta el hijo actual,
        // respetando desplazamientos en vivo del padre si aún no se resincronizó el subárbol.
        var chain = new List<HudVisualElement>();
        var visited = new HashSet<HudVisualElement>(ReferenceEqualityComparer.Instance);
        HudVisualElement? cursor = element;
        while (cursor is not null && visited.Add(cursor))
        {
            chain.Add(cursor);
            if (!cursor.IsNestedChild)
            {
                break;
            }

            cursor = cursor.ParentContainerElement;
        }

        chain.Reverse();

        var root = chain[0];
        var rootRect = GetDirectRect(root, liveRectLookup);
        var accX = rootRect.X;
        var accY = rootRect.Y;

        for (var i = root.IsNestedChild ? 0 : 1; i < chain.Count; i++)
        {
            var node = chain[i];
            var nodeRect = GetDirectRect(node, liveRectLookup);
            if (i == 0)
            {
                accX = nodeRect.X;
                accY = nodeRect.Y;
                continue;
            }

            var localX = nodeRect.X - node.ParentOffsetX;
            var localY = nodeRect.Y - node.ParentOffsetY;
            accX += localX;
            accY += localY;
        }

        return new HudOverlayRect(
            Math.Round(accX, 1),
            Math.Round(accY, 1),
            Math.Round(width, 1),
            Math.Round(height, 1));
    }

    public static HudOverlayRect? ResolveParentBounds(
        HudVisualElement element,
        Func<HudVisualElement, HudOverlayRect?>? liveRectLookup = null,
        Func<string, HudOverlayRect?>? containerIdLookup = null)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (element.ParentContainerElement is { } parentElement)
        {
            return ResolveAbsoluteBounds(parentElement, liveRectLookup);
        }

        if (!string.IsNullOrWhiteSpace(element.ParentContainerId) && containerIdLookup is not null)
        {
            return containerIdLookup(element.ParentContainerId);
        }

        return null;
    }

    public static HudSelectionOverlayState BuildSelectionState(
        HudVisualElement? selected,
        double canvasWidth,
        double canvasHeight,
        Func<HudVisualElement, HudOverlayRect?>? liveRectLookup = null,
        Func<string, HudOverlayRect?>? containerIdLookup = null)
    {
        if (selected is null)
        {
            return HudSelectionOverlayState.Empty;
        }

        var bounds = ResolveAbsoluteBounds(selected, liveRectLookup);
        var label = ResolveCompactLabel(selected);
        var (labelX, labelY) = ComputeFloatingLabelPosition(bounds, canvasWidth, canvasHeight, label);

        HudOverlayRect? parentBounds = null;
        if (selected.IsNestedChild || !string.IsNullOrWhiteSpace(selected.ParentContainerId))
        {
            parentBounds = ResolveParentBounds(selected, liveRectLookup, containerIdLookup);
        }

        var hasParentOutline = parentBounds is { Width: > 0, Height: > 0 };
        return new HudSelectionOverlayState(
            HasSelection: true,
            SelectionBounds: bounds,
            Label: label,
            LabelX: labelX,
            LabelY: labelY,
            HasParentOutline: hasParentOutline,
            ParentBounds: parentBounds ?? new HudOverlayRect(0, 0, 0, 0));
    }

    public static HudHoverOverlayState BuildHoverState(
        HudVisualElement? hovered,
        HudVisualElement? selected,
        double canvasWidth,
        double canvasHeight,
        Func<HudVisualElement, HudOverlayRect?>? liveRectLookup = null)
    {
        if (hovered is null || ReferenceEquals(hovered, selected))
        {
            return HudHoverOverlayState.Empty;
        }

        var bounds = ResolveAbsoluteBounds(hovered, liveRectLookup);
        var label = ResolveCompactLabel(hovered);
        var (labelX, labelY) = ComputeFloatingLabelPosition(bounds, canvasWidth, canvasHeight, label);
        return new HudHoverOverlayState(true, bounds, label, labelX, labelY);
    }

    public static string ResolveCompactLabel(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (!string.IsNullOrWhiteSpace(element.FriendlyName))
        {
            return element.FriendlyName.Trim();
        }

        return HudControlDisplayNames.GetFriendlyName(
            element.Id,
            element.FieldName,
            element.ControlName,
            element.LabelText,
            element.Image,
            element.CommandRaw,
            element.Kind);
    }

    public static (double LabelX, double LabelY) ComputeFloatingLabelPosition(
        HudOverlayRect targetBounds,
        double canvasWidth,
        double canvasHeight,
        string label)
    {
        var safeCanvasW = Math.Max(120.0, canvasWidth);
        var safeCanvasH = Math.Max(80.0, canvasHeight);
        var estimatedWidth = Math.Clamp((label?.Length ?? 0) * 6.4 + 14.0, 44.0, Math.Max(60.0, safeCanvasW - 4.0));

        var labelX = Math.Clamp(targetBounds.X, 2.0, Math.Max(2.0, safeCanvasW - estimatedWidth - 2.0));

        double labelY;
        if (targetBounds.Y >= FloatingTagHeight + 4.0)
        {
            labelY = targetBounds.Y - FloatingTagHeight - 2.0;
        }
        else if (targetBounds.Y + targetBounds.Height + FloatingTagHeight + 4.0 <= safeCanvasH)
        {
            labelY = targetBounds.Y + targetBounds.Height + 2.0;
        }
        else
        {
            labelY = Math.Clamp(targetBounds.Y + 4.0, 2.0, Math.Max(2.0, safeCanvasH - FloatingTagHeight - 2.0));
        }

        return (Math.Round(labelX, 1), Math.Round(labelY, 1));
    }

    private static HudOverlayRect GetDirectRect(
        HudVisualElement element,
        Func<HudVisualElement, HudOverlayRect?>? liveRectLookup)
    {
        if (liveRectLookup?.Invoke(element) is { } liveRect)
        {
            return liveRect;
        }

        return new HudOverlayRect(
            element.CanvasX,
            element.CanvasY,
            element.CanvasWidth,
            element.CanvasHeight);
    }

    public static bool IsGhostOutlineCandidate(
        HudVisualElement element,
        IReadOnlyCollection<HudVisualElement> screenElements,
        double canvasWidth,
        double canvasHeight,
        bool includeAutoPreview = false)
    {
        if (element.IsRootScreenLocked ||
            element.Alpha <= 0 ||
            element.IsHiddenByUser ||
            string.Equals(element.Id, "Background", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(element.Id, "MainMenuOverride", StringComparison.OrdinalIgnoreCase) ||
            HudPreviewVisibilityPolicy.IsContextualOverlay(element) ||
            HudPreviewVisibilityPolicy.IsFullscreenTransparentWrapper(element) ||
            HudPreviewVisibilityPolicy.IsBackgroundUtilityOverlay(element) ||
            HudPreviewVisibilityPolicy.ShouldSuppressOverlapPreview(screenElements, element))
        {
            return false;
        }

        if (!element.Visible && (!includeAutoPreview || !HudPreviewVisibilityPolicy.ShouldAutoPreview(screenElements, element)))
        {
            return false;
        }

        if (element.CanvasWidth < 8.0 || element.CanvasHeight < 8.0)
        {
            return false;
        }

        // Omitir fondos a pantalla completa que taparían la guía de los botones reales
        if (element.CanvasWidth >= canvasWidth - 4.0 && element.CanvasHeight >= canvasHeight - 4.0)
        {
            return false;
        }

        return element.CanvasX + element.CanvasWidth > 0.0 &&
               element.CanvasY + element.CanvasHeight > 0.0 &&
               element.CanvasX < canvasWidth &&
               element.CanvasY < canvasHeight;
    }

    public static IReadOnlyList<HudMainMenuGhostOutline> BuildMainMenuGhostOutlines(
        HudScreenDocument? mainMenuDoc,
        double canvasWidth,
        double canvasHeight)
    {
        if (mainMenuDoc is null)
        {
            return [];
        }

        var safeW = Math.Max(120.0, canvasWidth);
        var safeH = Math.Max(80.0, canvasHeight);
        var outlines = new List<HudMainMenuGhostOutline>();

        foreach (var element in mainMenuDoc.Elements)
        {
            if (!IsGhostOutlineCandidate(element, mainMenuDoc.Elements, safeW, safeH))
            {
                continue;
            }

            outlines.Add(new HudMainMenuGhostOutline(
                element.Id,
                ResolveCompactLabel(element),
                Math.Round(element.CanvasX, 1),
                Math.Round(element.CanvasY, 1),
                Math.Round(element.CanvasWidth, 1),
                Math.Round(element.CanvasHeight, 1)));
        }

        return outlines;
    }

    public static IReadOnlyList<HudScreenGuideOutline> BuildScreenContextualGuides(
        HudScreenDocument? screenDoc,
        VguiLayoutResolver? layoutResolver = null,
        double canvasWidth = 854.0,
        double canvasHeight = 480.0,
        HudScreenDocument? charInfoDoc = null)
    {
        if (screenDoc is null)
        {
            return [];
        }

        var rel = screenDoc.RelativePath.Replace('\\', '/').ToLowerInvariant();
        var guides = new List<HudScreenGuideOutline>();
        var resolver = layoutResolver ?? new VguiLayoutResolver();
        var centerX = Math.Round(Math.Max(100.0, canvasWidth) / 2.0, 1);

        if (rel.EndsWith("classloadoutpanel.res", StringComparison.Ordinal))
        {
            var root = screenDoc.RootBlock?.FindBlock("class_loadout_panel") ?? screenDoc.RootBlock;
            var offsetA = ParseDoubleOrDefault(root?.GetPropertyValue("item_xpos_offcenter_a"), -310.0);
            var offsetB = ParseDoubleOrDefault(root?.GetPropertyValue("item_xpos_offcenter_b"), 165.0);
            var itemYStart = ParseDoubleOrDefault(root?.GetPropertyValue("item_ypos"), 60.0);
            var itemYDelta = ParseDoubleOrDefault(root?.GetPropertyValue("item_ydelta"), 75.0);
            var slotKv = root?.FindBlock("modelpanels_kv");
            var slotW = ParseDoubleOrDefault(slotKv?.GetPropertyValue("wide"), 140.0);
            var slotH = ParseDoubleOrDefault(slotKv?.GetPropertyValue("tall"), 70.0);

            var leftX = Math.Round(centerX + offsetA, 1);
            var rightX = Math.Round(centerX + offsetB, 1);

            guides.Add(new HudScreenGuideOutline("Arma 1", leftX, itemYStart, slotW, slotH, "Ranura"));
            guides.Add(new HudScreenGuideOutline("Arma 2", leftX, itemYStart + itemYDelta, slotW, slotH, "Ranura"));
            guides.Add(new HudScreenGuideOutline("Arma 3", leftX, itemYStart + itemYDelta * 2, slotW, slotH, "Ranura"));
            guides.Add(new HudScreenGuideOutline("Equipamiento extra", leftX, itemYStart + itemYDelta * 3, slotW, slotH, "Ranura"));

            guides.Add(new HudScreenGuideOutline("Cosmético 1", rightX, itemYStart, slotW, slotH, "Ranura"));
            guides.Add(new HudScreenGuideOutline("Cosmético 2", rightX, itemYStart + itemYDelta, slotW, slotH, "Ranura"));
            guides.Add(new HudScreenGuideOutline("Cosmético 3", rightX, itemYStart + itemYDelta * 2, slotW, slotH, "Ranura"));

            AddCharInfoFrameGuides(guides, resolver, canvasWidth, charInfoDoc);
        }
        else if (rel.EndsWith("charinfoloadoutsubpanel.res", StringComparison.Ordinal) ||
                 rel.EndsWith("statsummary_embedded.res", StringComparison.Ordinal))
        {
            AddCharInfoFrameGuides(guides, resolver, canvasWidth, charInfoDoc);
        }
        else if (rel.EndsWith("charinfopanel.res", StringComparison.Ordinal))
        {
            var sheet = screenDoc.RootBlock?.FindBlock("Sheet");
            var tabIndent = ParseDoubleOrDefault(sheet?.GetPropertyValue("tabxindent"), 80.0);
            var tabDelta = ParseDoubleOrDefault(sheet?.GetPropertyValue("tabxdelta"), 10.0);
            var tabWidth = ParseDoubleOrDefault(sheet?.GetPropertyValue("tabwidth"), 240.0);
            var tabHeight = ParseDoubleOrDefault(sheet?.GetPropertyValue("tabheight"), 20.0);
            var yOffset = ParseDoubleOrDefault(sheet?.GetPropertyValue("yoffset"), 14.0);

            guides.Add(new HudScreenGuideOutline("Pestaña Equipamiento", tabIndent, yOffset, tabWidth, tabHeight, "Pestaña"));
            guides.Add(new HudScreenGuideOutline("Pestaña Estadísticas", tabIndent + tabWidth + tabDelta, yOffset, tabWidth, tabHeight, "Pestaña"));
        }

        return guides;
    }

    private static void AddCharInfoFrameGuides(
        List<HudScreenGuideOutline> guides,
        VguiLayoutResolver resolver,
        double canvasWidth,
        HudScreenDocument? charInfoDoc)
    {
        var sheet = charInfoDoc?.RootBlock?.FindBlock("Sheet");
        var tabIndent = ParseDoubleOrDefault(sheet?.GetPropertyValue("tabxindent"), 80.0);
        var tabDelta = ParseDoubleOrDefault(sheet?.GetPropertyValue("tabxdelta"), 10.0);
        var tabWidth = ParseDoubleOrDefault(sheet?.GetPropertyValue("tabwidth"), 240.0);
        var tabHeight = ParseDoubleOrDefault(sheet?.GetPropertyValue("tabheight"), 20.0);
        var yOffset = ParseDoubleOrDefault(sheet?.GetPropertyValue("yoffset"), 14.0);

        guides.Add(new HudScreenGuideOutline("Pestaña Equipamiento", tabIndent, yOffset, tabWidth, tabHeight, "Marco"));
        guides.Add(new HudScreenGuideOutline("Pestaña Estadísticas", tabIndent + tabWidth + tabDelta, yOffset, tabWidth, tabHeight, "Marco"));

        var backBlock = charInfoDoc?.RootBlock?.FindBlock("BackButton");
        var backRect = backBlock is not null
            ? resolver.ResolveElement(
                backBlock.GetPropertyValue("xpos") ?? "c-295",
                backBlock.GetPropertyValue("ypos") ?? "437",
                backBlock.GetPropertyValue("wide") ?? "100",
                backBlock.GetPropertyValue("tall") ?? "25")
            : new Layout.ResolvedRect(resolver.ResolveCoordinate("c-295", canvasWidth, 100.0), 437.0, 100.0, 25.0);
        guides.Add(new HudScreenGuideOutline("Atrás", Math.Round(backRect.X, 1), Math.Round(backRect.Y, 1), Math.Round(backRect.Width, 1), Math.Round(backRect.Height, 1), "Marco"));
    }

    private static double ParseDoubleOrDefault(string? raw, double fallback)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        return double.TryParse(raw.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : fallback;
    }
}

