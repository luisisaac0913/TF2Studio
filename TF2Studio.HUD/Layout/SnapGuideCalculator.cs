namespace TF2Studio.HUD.Layout;

public enum SnapGuideOrientation
{
    Vertical = 0,
    Horizontal = 1
}

public readonly record struct SnapBoundsRect(
    double X,
    double Y,
    double Width,
    double Height,
    bool IsVisible = true,
    bool IsExcludedParent = false);

public sealed record SnapGuideLine(
    double X1,
    double Y1,
    double X2,
    double Y2,
    SnapGuideOrientation Orientation,
    bool IsCenterCanvas = false);

public sealed record SnapGuideResult(
    double X,
    double Y,
    bool SnappedX,
    bool SnappedY,
    IReadOnlyList<SnapGuideLine> Guides);

/// <summary>
/// Calcula guías magnéticas y ajuste de coordenadas (umbral 4 px por defecto)
/// hacia el centro del lienzo (854x480), sus bordes y otros elementos visibles.
/// </summary>
public static class SnapGuideCalculator
{
    public const double DefaultSnapThreshold = 4.0;

    public static SnapGuideResult ComputeSnap(
        SnapBoundsRect activeBounds,
        IEnumerable<SnapBoundsRect> otherBounds,
        double canvasWidth = VguiLayoutResolver.DefaultCanvasWidth,
        double canvasHeight = VguiLayoutResolver.DefaultCanvasHeight,
        double threshold = DefaultSnapThreshold)
    {
        ArgumentNullException.ThrowIfNull(otherBounds);

        var maxX = Math.Max(0.0, canvasWidth - activeBounds.Width);
        var maxY = Math.Max(0.0, canvasHeight - activeBounds.Height);
        var baseX = Math.Clamp(activeBounds.X, 0.0, maxX);
        var baseY = Math.Clamp(activeBounds.Y, 0.0, maxY);

        var targets = otherBounds
            .Where(t => t.IsVisible && !t.IsExcludedParent && t.Width > 0 && t.Height > 0)
            .ToList();

        var xAnchorLeft = baseX;
        var xAnchorCenter = baseX + activeBounds.Width / 2.0;
        var xAnchorRight = baseX + activeBounds.Width;

        double? bestDeltaX = null;
        double bestTargetX = 0;
        var bestXIsCanvasCenter = false;
        var bestXSpanStart = 0.0;
        var bestXSpanEnd = canvasHeight;

        void ConsiderX(double activeAnchor, double targetCoord, bool isCanvasCenter, double spanStart, double spanEnd)
        {
            var delta = targetCoord - activeAnchor;
            if (Math.Abs(delta) > threshold)
            {
                return;
            }

            var candidateX = baseX + delta;
            if (candidateX < -0.01 || candidateX > maxX + 0.01)
            {
                return;
            }

            if (bestDeltaX is null ||
                Math.Abs(delta) < Math.Abs(bestDeltaX.Value) - 0.001 ||
                (Math.Abs(Math.Abs(delta) - Math.Abs(bestDeltaX.Value)) <= 0.001 && isCanvasCenter && !bestXIsCanvasCenter))
            {
                bestDeltaX = delta;
                bestTargetX = targetCoord;
                bestXIsCanvasCenter = isCanvasCenter;
                bestXSpanStart = Math.Max(0.0, spanStart);
                bestXSpanEnd = Math.Min(canvasHeight, spanEnd);
            }
        }

        // Centro y bordes del lienzo en X
        ConsiderX(xAnchorCenter, canvasWidth / 2.0, true, 0, canvasHeight);
        ConsiderX(xAnchorLeft, 0.0, false, 0, canvasHeight);
        ConsiderX(xAnchorRight, canvasWidth, false, 0, canvasHeight);

        // Otros elementos visibles en X
        foreach (var target in targets)
        {
            var spanTop = Math.Min(baseY, target.Y) - 8.0;
            var spanBottom = Math.Max(baseY + activeBounds.Height, target.Y + target.Height) + 8.0;
            ConsiderX(xAnchorLeft, target.X, false, spanTop, spanBottom);
            ConsiderX(xAnchorLeft, target.X + target.Width, false, spanTop, spanBottom);
            ConsiderX(xAnchorCenter, target.X + target.Width / 2.0, false, spanTop, spanBottom);
            ConsiderX(xAnchorRight, target.X, false, spanTop, spanBottom);
            ConsiderX(xAnchorRight, target.X + target.Width, false, spanTop, spanBottom);
        }

        var yAnchorTop = baseY;
        var yAnchorCenter = baseY + activeBounds.Height / 2.0;
        var yAnchorBottom = baseY + activeBounds.Height;

        double? bestDeltaY = null;
        double bestTargetY = 0;
        var bestYIsCanvasCenter = false;
        var bestYSpanStart = 0.0;
        var bestYSpanEnd = canvasWidth;

        void ConsiderY(double activeAnchor, double targetCoord, bool isCanvasCenter, double spanStart, double spanEnd)
        {
            var delta = targetCoord - activeAnchor;
            if (Math.Abs(delta) > threshold)
            {
                return;
            }

            var candidateY = baseY + delta;
            if (candidateY < -0.01 || candidateY > maxY + 0.01)
            {
                return;
            }

            if (bestDeltaY is null ||
                Math.Abs(delta) < Math.Abs(bestDeltaY.Value) - 0.001 ||
                (Math.Abs(Math.Abs(delta) - Math.Abs(bestDeltaY.Value)) <= 0.001 && isCanvasCenter && !bestYIsCanvasCenter))
            {
                bestDeltaY = delta;
                bestTargetY = targetCoord;
                bestYIsCanvasCenter = isCanvasCenter;
                bestYSpanStart = Math.Max(0.0, spanStart);
                bestYSpanEnd = Math.Min(canvasWidth, spanEnd);
            }
        }

        // Centro y bordes del lienzo en Y
        ConsiderY(yAnchorCenter, canvasHeight / 2.0, true, 0, canvasWidth);
        ConsiderY(yAnchorTop, 0.0, false, 0, canvasWidth);
        ConsiderY(yAnchorBottom, canvasHeight, false, 0, canvasWidth);

        // Otros elementos visibles en Y
        foreach (var target in targets)
        {
            var spanLeft = Math.Min(baseX, target.X) - 8.0;
            var spanRight = Math.Max(baseX + activeBounds.Width, target.X + target.Width) + 8.0;
            ConsiderY(yAnchorTop, target.Y, false, spanLeft, spanRight);
            ConsiderY(yAnchorTop, target.Y + target.Height, false, spanLeft, spanRight);
            ConsiderY(yAnchorCenter, target.Y + target.Height / 2.0, false, spanLeft, spanRight);
            ConsiderY(yAnchorBottom, target.Y, false, spanLeft, spanRight);
            ConsiderY(yAnchorBottom, target.Y + target.Height, false, spanLeft, spanRight);
        }

        var snappedX = bestDeltaX is not null;
        var snappedY = bestDeltaY is not null;
        var finalX = Math.Clamp(snappedX ? baseX + bestDeltaX!.Value : baseX, 0.0, maxX);
        var finalY = Math.Clamp(snappedY ? baseY + bestDeltaY!.Value : baseY, 0.0, maxY);

        var guides = new List<SnapGuideLine>(2);
        if (snappedX)
        {
            guides.Add(new SnapGuideLine(
                bestTargetX,
                bestXSpanStart,
                bestTargetX,
                bestXSpanEnd,
                SnapGuideOrientation.Vertical,
                bestXIsCanvasCenter));
        }

        if (snappedY)
        {
            guides.Add(new SnapGuideLine(
                bestYSpanStart,
                bestTargetY,
                bestYSpanEnd,
                bestTargetY,
                SnapGuideOrientation.Horizontal,
                bestYIsCanvasCenter));
        }

        return new SnapGuideResult(
            Math.Round(finalX, 1),
            Math.Round(finalY, 1),
            snappedX,
            snappedY,
            guides);
    }
}

