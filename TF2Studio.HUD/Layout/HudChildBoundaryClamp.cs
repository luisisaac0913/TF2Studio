using TF2Studio.HUD.Models;

namespace TF2Studio.HUD.Layout;

/// <summary>
/// Mantiene las coordenadas y dimensiones de elementos hijos estrictamente dentro de los límites
/// de su contenedor padre mientras el padre no sea agrandado previamente.
/// </summary>
public static class HudChildBoundaryClamp
{
    public const double DefaultMinChildSize = 10.0;

    public static bool TryGetParentBounds(HudVisualElement element, out ResolvedRect parentBounds)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (!element.IsNestedChild || element.ParentContainerElement is not { } parent)
        {
            parentBounds = default;
            return false;
        }

        var parentW = element.ParentContainerWidth is > 0
            ? element.ParentContainerWidth.Value
            : parent.CanvasWidth;
        var parentH = element.ParentContainerHeight is > 0
            ? element.ParentContainerHeight.Value
            : parent.CanvasHeight;

        if (parentW <= 0 || parentH <= 0)
        {
            parentBounds = default;
            return false;
        }

        parentBounds = new ResolvedRect(
            Math.Round(element.ParentOffsetX, 1),
            Math.Round(element.ParentOffsetY, 1),
            Math.Round(parentW, 1),
            Math.Round(parentH, 1));
        return true;
    }

    public static ResolvedRect ClampLocalMove(
        double localX,
        double localY,
        double width,
        double height,
        double parentWidth,
        double parentHeight,
        double minSize = DefaultMinChildSize)
    {
        var safeParentW = Math.Max(1.0, parentWidth);
        var safeParentH = Math.Max(1.0, parentHeight);
        var effectiveMinW = Math.Min(minSize, safeParentW);
        var effectiveMinH = Math.Min(minSize, safeParentH);

        var clampedW = Math.Clamp(width, effectiveMinW, safeParentW);
        var clampedH = Math.Clamp(height, effectiveMinH, safeParentH);
        var clampedX = Math.Clamp(localX, 0.0, Math.Max(0.0, safeParentW - clampedW));
        var clampedY = Math.Clamp(localY, 0.0, Math.Max(0.0, safeParentH - clampedH));

        return new ResolvedRect(
            Math.Round(clampedX, 1),
            Math.Round(clampedY, 1),
            Math.Round(clampedW, 1),
            Math.Round(clampedH, 1));
    }

    public static ResolvedRect ClampLocalResize(
        double localX,
        double localY,
        double width,
        double height,
        double parentWidth,
        double parentHeight,
        bool anchorRight = false,
        bool anchorBottom = false,
        double minSize = DefaultMinChildSize)
    {
        var safeParentW = Math.Max(1.0, parentWidth);
        var safeParentH = Math.Max(1.0, parentHeight);
        var effectiveMinW = Math.Min(minSize, safeParentW);
        var effectiveMinH = Math.Min(minSize, safeParentH);

        double clampedX;
        double clampedW;
        if (anchorRight)
        {
            var fixedRight = Math.Clamp(localX + width, effectiveMinW, safeParentW);
            clampedX = Math.Clamp(localX, 0.0, fixedRight - effectiveMinW);
            clampedW = fixedRight - clampedX;
        }
        else
        {
            clampedX = Math.Clamp(localX, 0.0, Math.Max(0.0, safeParentW - effectiveMinW));
            clampedW = Math.Clamp(width, effectiveMinW, Math.Max(effectiveMinW, safeParentW - clampedX));
        }

        double clampedY;
        double clampedH;
        if (anchorBottom)
        {
            var fixedBottom = Math.Clamp(localY + height, effectiveMinH, safeParentH);
            clampedY = Math.Clamp(localY, 0.0, fixedBottom - effectiveMinH);
            clampedH = fixedBottom - clampedY;
        }
        else
        {
            clampedY = Math.Clamp(localY, 0.0, Math.Max(0.0, safeParentH - effectiveMinH));
            clampedH = Math.Clamp(height, effectiveMinH, Math.Max(effectiveMinH, safeParentH - clampedY));
        }

        return new ResolvedRect(
            Math.Round(clampedX, 1),
            Math.Round(clampedY, 1),
            Math.Round(clampedW, 1),
            Math.Round(clampedH, 1));
    }

    public static ResolvedRect ClampCanvasMove(
        HudVisualElement element,
        double candidateCanvasX,
        double candidateCanvasY,
        double width,
        double height,
        double canvasWidth,
        double canvasHeight,
        double minSize = DefaultMinChildSize)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (TryGetParentBounds(element, out var parentRect))
        {
            var local = ClampLocalMove(
                candidateCanvasX - parentRect.X,
                candidateCanvasY - parentRect.Y,
                width,
                height,
                parentRect.Width,
                parentRect.Height,
                minSize);
            return new ResolvedRect(
                Math.Round(parentRect.X + local.X, 1),
                Math.Round(parentRect.Y + local.Y, 1),
                local.Width,
                local.Height);
        }

        return VguiLayoutResolver.ClampBoundsToCanvas(
            candidateCanvasX,
            candidateCanvasY,
            width,
            height,
            canvasWidth,
            canvasHeight);
    }

    public static ResolvedRect ClampCanvasResize(
        HudVisualElement element,
        double candidateCanvasX,
        double candidateCanvasY,
        double candidateWidth,
        double candidateHeight,
        double canvasWidth,
        double canvasHeight,
        bool anchorRight = false,
        bool anchorBottom = false,
        double minSize = DefaultMinChildSize)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (TryGetParentBounds(element, out var parentRect))
        {
            var local = ClampLocalResize(
                candidateCanvasX - parentRect.X,
                candidateCanvasY - parentRect.Y,
                candidateWidth,
                candidateHeight,
                parentRect.Width,
                parentRect.Height,
                anchorRight,
                anchorBottom,
                minSize);
            return new ResolvedRect(
                Math.Round(parentRect.X + local.X, 1),
                Math.Round(parentRect.Y + local.Y, 1),
                local.Width,
                local.Height);
        }

        return VguiLayoutResolver.ClampBoundsToCanvas(
            candidateCanvasX,
            candidateCanvasY,
            candidateWidth,
            candidateHeight,
            canvasWidth,
            canvasHeight);
    }
}

