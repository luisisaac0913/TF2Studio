using TF2Studio.HUD.Models;

namespace TF2Studio.HUD.Screens;

public readonly record struct HudOverlayRect(double X, double Y, double Width, double Height);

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

        if (!string.IsNullOrWhiteSpace(element.FriendlyName) &&
            !string.Equals(element.FriendlyName, element.Id, StringComparison.OrdinalIgnoreCase))
        {
            return element.FriendlyName.Trim();
        }

        return !string.IsNullOrWhiteSpace(element.Id)
            ? element.Id.Trim()
            : element.FriendlyName.Trim();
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
}

