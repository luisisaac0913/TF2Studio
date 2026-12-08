using System.Globalization;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;

namespace TF2Studio.HUD.Layout;

public enum HudHorizontalAnchor
{
    Left = 0,
    Center = 1,
    Right = 2
}

public enum HudVerticalAnchor
{
    Top = 0,
    Center = 1,
    Bottom = 2
}

public enum HudOutOfBoundsKind
{
    Inside = 0,
    PartiallyOutOfBounds = 1,
    CompletelyOutOfBounds = 2
}

public readonly record struct HudOutOfBoundsResult(
    HudOutOfBoundsKind Kind,
    string? BadgeText,
    string? InspectorNotice);

/// <summary>
/// Lógica pura de anclajes relativos VGUI (`Izquierda/Centro c-/Derecha r`, `f0`, zona automática
/// y detección de recorte entre proporciones `16:9`, `16:10` y `4:3`).
/// </summary>
public static class HudAnchorCalculator
{
    public static HudHorizontalAnchor ParseHorizontalAnchor(string? raw)
    {
        var token = raw?.Trim() ?? string.Empty;
        if (token.StartsWith("c", StringComparison.OrdinalIgnoreCase))
        {
            return HudHorizontalAnchor.Center;
        }

        if (token.StartsWith("r", StringComparison.OrdinalIgnoreCase))
        {
            return HudHorizontalAnchor.Right;
        }

        return HudHorizontalAnchor.Left;
    }

    public static HudVerticalAnchor ParseVerticalAnchor(string? raw)
    {
        var token = raw?.Trim() ?? string.Empty;
        if (token.StartsWith("c", StringComparison.OrdinalIgnoreCase))
        {
            return HudVerticalAnchor.Center;
        }

        if (token.StartsWith("r", StringComparison.OrdinalIgnoreCase))
        {
            return HudVerticalAnchor.Bottom;
        }

        return HudVerticalAnchor.Top;
    }

    public static bool UsesRelativeVguiToken(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var token = raw.Trim();
        return token.StartsWith("c", StringComparison.OrdinalIgnoreCase) ||
               token.StartsWith("r", StringComparison.OrdinalIgnoreCase) ||
               token.StartsWith("p", StringComparison.OrdinalIgnoreCase) ||
               token.StartsWith("f", StringComparison.OrdinalIgnoreCase);
    }

    public static bool CanChildUseRelativeAnchors(
        HudVisualElement? element,
        double canvasWidth,
        double canvasHeight)
    {
        if (element is null || string.IsNullOrWhiteSpace(element.ParentContainerId))
        {
            return true;
        }

        if (element.ProportionalToParent)
        {
            return true;
        }

        var parentW = element.ParentContainerWidth ?? canvasWidth;
        var parentH = element.ParentContainerHeight ?? canvasHeight;
        return Math.Abs(element.ParentOffsetX) < 1.0 &&
               Math.Abs(element.ParentOffsetY) < 1.0 &&
               parentW >= canvasWidth - 1.0 &&
               parentH >= canvasHeight - 1.0;
    }

    public static bool IsUnanchoredFixedCoordinate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        var token = raw.Trim();
        return !token.StartsWith("c", StringComparison.OrdinalIgnoreCase) &&
               !token.StartsWith("r", StringComparison.OrdinalIgnoreCase) &&
               !token.StartsWith("p", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsFullFillSize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var token = raw.Trim();
        return string.Equals(token, "f0", StringComparison.OrdinalIgnoreCase) ||
               (token.StartsWith("f", StringComparison.OrdinalIgnoreCase) &&
                double.TryParse(token[1..], NumberStyles.Float, CultureInfo.InvariantCulture, out var offset) &&
                Math.Abs(offset) < 0.01);
    }

    public static double ExtractCoordinateOffset(string? raw, double localCoord, double containerSize)
    {
        var token = raw?.Trim() ?? string.Empty;
        if (token.StartsWith("c", StringComparison.OrdinalIgnoreCase) &&
            !token.StartsWith("cs", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(token[1..], NumberStyles.Float, CultureInfo.InvariantCulture, out var centerOffset))
        {
            return Math.Round(centerOffset);
        }

        if (token.StartsWith("r", StringComparison.OrdinalIgnoreCase) &&
            !token.StartsWith("rs", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(token[1..], NumberStyles.Float, CultureInfo.InvariantCulture, out var rightOffset))
        {
            return Math.Round(rightOffset);
        }

        if (token.StartsWith("cs", StringComparison.OrdinalIgnoreCase))
        {
            return Math.Round(localCoord - (containerSize / 2.0));
        }

        if (token.StartsWith("rs", StringComparison.OrdinalIgnoreCase))
        {
            return Math.Round(containerSize - localCoord);
        }

        if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var plain))
        {
            return Math.Round(plain);
        }

        return Math.Round(localCoord);
    }

    public static double ComputeOffsetForAnchor(double localCoord, double containerSize, HudHorizontalAnchor anchor) =>
        anchor switch
        {
            HudHorizontalAnchor.Center => Math.Round(localCoord - (containerSize / 2.0)),
            HudHorizontalAnchor.Right => Math.Round(containerSize - localCoord),
            _ => Math.Round(localCoord)
        };

    public static double ComputeOffsetForAnchor(double localCoord, double containerSize, HudVerticalAnchor anchor) =>
        anchor switch
        {
            HudVerticalAnchor.Center => Math.Round(localCoord - (containerSize / 2.0)),
            HudVerticalAnchor.Bottom => Math.Round(containerSize - localCoord),
            _ => Math.Round(localCoord)
        };

    public static string FormatCoordinate(HudHorizontalAnchor anchor, double offset)
    {
        var rounded = (int)Math.Round(offset);
        return anchor switch
        {
            HudHorizontalAnchor.Center => $"c{rounded.ToString(CultureInfo.InvariantCulture)}",
            HudHorizontalAnchor.Right => $"r{rounded.ToString(CultureInfo.InvariantCulture)}",
            _ => rounded.ToString(CultureInfo.InvariantCulture)
        };
    }

    public static string FormatCoordinate(HudVerticalAnchor anchor, double offset)
    {
        var rounded = (int)Math.Round(offset);
        return anchor switch
        {
            HudVerticalAnchor.Center => $"c{rounded.ToString(CultureInfo.InvariantCulture)}",
            HudVerticalAnchor.Bottom => $"r{rounded.ToString(CultureInfo.InvariantCulture)}",
            _ => rounded.ToString(CultureInfo.InvariantCulture)
        };
    }

    public static string ConvertCoordinateToAnchor(double localCoord, double containerSize, HudHorizontalAnchor anchor) =>
        FormatCoordinate(anchor, ComputeOffsetForAnchor(localCoord, containerSize, anchor));

    public static string ConvertCoordinateToAnchor(double localCoord, double containerSize, HudVerticalAnchor anchor) =>
        FormatCoordinate(anchor, ComputeOffsetForAnchor(localCoord, containerSize, anchor));

    public static string FormatSize(bool isFullFill, double canvasSize) =>
        isFullFill
            ? "f0"
            : ((int)Math.Round(Math.Max(4.0, canvasSize))).ToString(CultureInfo.InvariantCulture);

    public static HudHorizontalAnchor SuggestAutoAnchorHorizontal(double localX, double elementWidth, double containerWidth)
    {
        if (containerWidth <= 0)
        {
            return HudHorizontalAnchor.Left;
        }

        var center = localX + (elementWidth / 2.0);
        if (center >= containerWidth / 3.0 && center <= (containerWidth * 2.0) / 3.0)
        {
            return HudHorizontalAnchor.Center;
        }

        var rightEdgeDistance = containerWidth - (localX + elementWidth);
        if (localX >= containerWidth * 0.55 && rightEdgeDistance <= Math.Max(90.0, containerWidth * 0.16))
        {
            return HudHorizontalAnchor.Right;
        }

        return HudHorizontalAnchor.Left;
    }

    public static HudVerticalAnchor SuggestAutoAnchorVertical(double localY, double elementHeight, double containerHeight)
    {
        if (containerHeight <= 0)
        {
            return HudVerticalAnchor.Top;
        }

        var center = localY + (elementHeight / 2.0);
        if (center >= containerHeight / 3.0 && center <= (containerHeight * 2.0) / 3.0)
        {
            return HudVerticalAnchor.Center;
        }

        var bottomEdgeDistance = containerHeight - (localY + elementHeight);
        if (localY >= containerHeight * 0.55 && bottomEdgeDistance <= Math.Max(70.0, containerHeight * 0.18))
        {
            return HudVerticalAnchor.Bottom;
        }

        return HudVerticalAnchor.Top;
    }

    public static string FormatAspectShortLabel(HudAspectRatio ratio) => ratio switch
    {
        HudAspectRatio.Ratio16x10 => "16:10",
        HudAspectRatio.Ratio4x3 => "4:3",
        _ => "16:9"
    };

    public static HudOutOfBoundsResult EvaluateOutOfBounds(
        HudOverlayRect bounds,
        double canvasWidth,
        double canvasHeight,
        bool isVisible,
        bool isFullScreenBackdrop,
        string aspectShortLabel)
    {
        if (!isVisible || isFullScreenBackdrop || bounds.Width <= 0 || bounds.Height <= 0)
        {
            return new HudOutOfBoundsResult(HudOutOfBoundsKind.Inside, null, null);
        }

        const double tolerance = 0.5;
        if (bounds.X + bounds.Width <= tolerance ||
            bounds.X >= canvasWidth - tolerance ||
            bounds.Y + bounds.Height <= tolerance ||
            bounds.Y >= canvasHeight - tolerance)
        {
            return new HudOutOfBoundsResult(
                HudOutOfBoundsKind.CompletelyOutOfBounds,
                $"fuera {aspectShortLabel}",
                $"Fuera del área visible en {aspectShortLabel} ({(int)canvasWidth}×{(int)canvasHeight}). Usa anclaje 'c-' o 'r' para adaptarlo.");
        }

        if (bounds.X < -tolerance ||
            bounds.Y < -tolerance ||
            bounds.X + bounds.Width > canvasWidth + tolerance ||
            bounds.Y + bounds.Height > canvasHeight + tolerance)
        {
            return new HudOutOfBoundsResult(
                HudOutOfBoundsKind.PartiallyOutOfBounds,
                $"recortado {aspectShortLabel}",
                $"Parcialmente recortado en {aspectShortLabel} ({(int)canvasWidth}×{(int)canvasHeight}). Ajusta su posición o anclaje.");
        }

        return new HudOutOfBoundsResult(HudOutOfBoundsKind.Inside, null, null);
    }
}

