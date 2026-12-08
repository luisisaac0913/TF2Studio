using System.Globalization;

namespace TF2Studio.HUD.Layout;

public enum HudAspectRatio
{
    Ratio16x9 = 0,
    Ratio16x10 = 1,
    Ratio4x3 = 2
}

public readonly record struct ResolvedRect(double X, double Y, double Width, double Height);

/// <summary>
/// Traduce coordenadas y tamaños VGUI de Team Fortress 2 (120, c-100, cs-0.5, r50, f0, pin_to_sibling)
/// hacia un lienzo lógico parametrizable (854x480 en 16:9, 768x480 en 16:10, 640x480 en 4:3) y viceversa.
/// </summary>
public sealed class VguiLayoutResolver
{
    public const double CanvasWidth16x9 = 854.0;
    public const double CanvasWidth16x10 = 768.0;
    public const double CanvasWidth4x3 = 640.0;
    public const double DefaultCanvasWidth = CanvasWidth16x9;
    public const double DefaultCanvasHeight = 480.0;

    public VguiLayoutResolver(double canvasWidth = DefaultCanvasWidth, double canvasHeight = DefaultCanvasHeight)
    {
        CanvasWidth = canvasWidth;
        CanvasHeight = canvasHeight;
    }

    public double CanvasWidth { get; set; }
    public double CanvasHeight { get; set; }

    public static double GetCanvasWidth(HudAspectRatio ratio) => ratio switch
    {
        HudAspectRatio.Ratio16x10 => CanvasWidth16x10,
        HudAspectRatio.Ratio4x3 => CanvasWidth4x3,
        _ => CanvasWidth16x9
    };

    public void SetAspectRatio(HudAspectRatio ratio)
    {
        CanvasWidth = GetCanvasWidth(ratio);
        CanvasHeight = DefaultCanvasHeight;
    }

    public double ResolveSize(string? raw, double containerSize, double defaultSize = 64.0)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return defaultSize;
        }

        var token = raw.Trim();
        if (token.StartsWith("f", StringComparison.OrdinalIgnoreCase))
        {
            var offset = ParseDoubleOrZero(token[1..]);
            return Math.Max(1.0, containerSize - offset);
        }

        if (token.StartsWith("p", StringComparison.OrdinalIgnoreCase))
        {
            var factor = ParseDoubleOrZero(token[1..]);
            return Math.Max(1.0, containerSize * factor);
        }

        return TryParseDouble(token, out var value)
            ? Math.Max(1.0, value)
            : defaultSize;
    }

    public double ResolveCoordinate(
        string? raw,
        double containerSize,
        double elementSize,
        double defaultValue = 0.0)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return defaultValue;
        }

        var token = raw.Trim();

        if (token.StartsWith("cs", StringComparison.OrdinalIgnoreCase))
        {
            var (factor, extraOffset) = ParseScaleAndOffset(token[2..]);
            return (containerSize / 2.0) + (factor * elementSize) + extraOffset;
        }

        if (token.StartsWith("c", StringComparison.OrdinalIgnoreCase))
        {
            var offset = ParseDoubleOrZero(token[1..]);
            return (containerSize / 2.0) + offset;
        }

        if (token.StartsWith("rs", StringComparison.OrdinalIgnoreCase))
        {
            var (factor, extraOffset) = ParseScaleAndOffset(token[2..]);
            return containerSize - (factor * elementSize) + extraOffset;
        }

        if (token.StartsWith("r", StringComparison.OrdinalIgnoreCase))
        {
            var offset = ParseDoubleOrZero(token[1..]);
            return containerSize - offset;
        }

        if (token.StartsWith("p", StringComparison.OrdinalIgnoreCase))
        {
            var factor = ParseDoubleOrZero(token[1..]);
            return containerSize * factor;
        }

        return TryParseDouble(token, out var value) ? value : defaultValue;
    }

    public ResolvedRect ResolveElement(
        string? xposRaw,
        string? yposRaw,
        string? wideRaw,
        string? tallRaw,
        double? parentWidth = null,
        double? parentHeight = null)
    {
        var containerW = parentWidth ?? CanvasWidth;
        var containerH = parentHeight ?? CanvasHeight;

        var widthIsOrtho = IsOrthoSizeToken(wideRaw, out var widthOrthoFactor);
        var heightIsOrtho = IsOrthoSizeToken(tallRaw, out var heightOrthoFactor);

        var width = widthIsOrtho
            ? (heightIsOrtho ? 80.0 : ResolveSize(tallRaw, containerH, 32.0) * widthOrthoFactor)
            : ResolveSize(wideRaw, containerW, 80.0);
        var height = heightIsOrtho
            ? (widthIsOrtho ? 32.0 : width * heightOrthoFactor)
            : ResolveSize(tallRaw, containerH, 32.0);
        width = Math.Max(1.0, width);
        height = Math.Max(1.0, height);

        var x = ResolveCoordinate(xposRaw, containerW, width, 0.0);
        var y = ResolveCoordinate(yposRaw, containerH, height, 0.0);

        return new ResolvedRect(x, y, width, height);
    }

    public ResolvedRect ResolveElement(
        string? xposRaw,
        string? yposRaw,
        string? wideRaw,
        string? tallRaw,
        string? xposMinmodeRaw,
        string? yposMinmodeRaw,
        string? wideMinmodeRaw,
        string? tallMinmodeRaw,
        bool useMinmode,
        double? parentWidth = null,
        double? parentHeight = null)
    {
        var effX = useMinmode && !string.IsNullOrWhiteSpace(xposMinmodeRaw) ? xposMinmodeRaw : xposRaw;
        var effY = useMinmode && !string.IsNullOrWhiteSpace(yposMinmodeRaw) ? yposMinmodeRaw : yposRaw;
        var effW = useMinmode && !string.IsNullOrWhiteSpace(wideMinmodeRaw) ? wideMinmodeRaw : wideRaw;
        var effH = useMinmode && !string.IsNullOrWhiteSpace(tallMinmodeRaw) ? tallMinmodeRaw : tallRaw;
        return ResolveElement(effX, effY, effW, effH, parentWidth, parentHeight);
    }

    public ResolvedRect ResolvePinnedElement(
        string? xposRaw,
        string? yposRaw,
        string? wideRaw,
        string? tallRaw,
        ResolvedRect siblingRect,
        string? pinToSiblingCornerRaw,
        string? pinCornerToSiblingRaw = null,
        double? parentWidth = null,
        double? parentHeight = null)
    {
        var containerW = parentWidth ?? CanvasWidth;
        var containerH = parentHeight ?? CanvasHeight;

        var widthIsOrtho = IsOrthoSizeToken(wideRaw, out var widthOrthoFactor);
        var heightIsOrtho = IsOrthoSizeToken(tallRaw, out var heightOrthoFactor);

        var width = widthIsOrtho
            ? (heightIsOrtho ? 80.0 : ResolveSize(tallRaw, containerH, 32.0) * widthOrthoFactor)
            : ResolveSize(wideRaw, containerW, 80.0);
        var height = heightIsOrtho
            ? (widthIsOrtho ? 32.0 : width * heightOrthoFactor)
            : ResolveSize(tallRaw, containerH, 32.0);
        width = Math.Max(1.0, width);
        height = Math.Max(1.0, height);

        var (siblingX, siblingY) = GetCornerPoint(siblingRect, pinToSiblingCornerRaw);
        var (selfOffsetX, selfOffsetY) = GetCornerOffset(width, height, pinCornerToSiblingRaw);

        var offsetX = TryParseDouble(xposRaw, out var dx) ? dx : 0.0;
        var offsetY = TryParseDouble(yposRaw, out var dy) ? dy : 0.0;

        // En Source VGUI, pin_to_sibling alinea el borde correspondiente usando xpos/ypos como desplazamiento.
        return new ResolvedRect(
            siblingX - selfOffsetX + offsetX,
            siblingY - selfOffsetY + offsetY,
            width,
            height);
    }

    public string ToVguiCoordinate(
        double canvasCoordinate,
        double containerSize,
        double elementSize,
        string? previousRaw = null)
    {
        var trimmed = previousRaw?.Trim() ?? string.Empty;

        if (trimmed.StartsWith("c", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("cs", StringComparison.OrdinalIgnoreCase))
        {
            var delta = Math.Round(canvasCoordinate - (containerSize / 2.0));
            return $"c{(int)delta}";
        }

        if (trimmed.StartsWith("r", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("rs", StringComparison.OrdinalIgnoreCase))
        {
            var offset = Math.Round(containerSize - canvasCoordinate);
            return $"r{(int)offset}";
        }

        return ((int)Math.Round(canvasCoordinate)).ToString(CultureInfo.InvariantCulture);
    }

    public string ToVguiCoordinate(
        double canvasCoordinate,
        double containerSize,
        double elementSize,
        string? previousRaw,
        bool autoAnchorByZone,
        bool isHorizontal,
        bool allowRelativeTokens = true)
    {
        if (!allowRelativeTokens)
        {
            return ((int)Math.Round(canvasCoordinate)).ToString(CultureInfo.InvariantCulture);
        }

        if (!autoAnchorByZone || !HudAnchorCalculator.IsUnanchoredFixedCoordinate(previousRaw))
        {
            return ToVguiCoordinate(canvasCoordinate, containerSize, elementSize, previousRaw);
        }

        if (isHorizontal)
        {
            var anchor = HudAnchorCalculator.SuggestAutoAnchorHorizontal(canvasCoordinate, elementSize, containerSize);
            return HudAnchorCalculator.ConvertCoordinateToAnchor(canvasCoordinate, containerSize, anchor);
        }
        else
        {
            var anchor = HudAnchorCalculator.SuggestAutoAnchorVertical(canvasCoordinate, elementSize, containerSize);
            return HudAnchorCalculator.ConvertCoordinateToAnchor(canvasCoordinate, containerSize, anchor);
        }
    }

    public string ToVguiSize(
        double canvasSize,
        double containerSize,
        string? previousRaw = null)
    {
        var clamped = Math.Max(4.0, canvasSize);
        var trimmed = previousRaw?.Trim() ?? string.Empty;

        if (trimmed.StartsWith("f", StringComparison.OrdinalIgnoreCase))
        {
            var offset = Math.Round(containerSize - clamped);
            return $"f{(int)offset}";
        }

        return ((int)Math.Round(clamped)).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Acota coordenadas/tamaño editados en el editor al lienzo lógico (por defecto 854x480).
    /// Debe invocarse únicamente al confirmar cambios de edición, nunca al cargar archivos de solo lectura.
    /// </summary>
    public static ResolvedRect ClampBoundsToCanvas(
        double x,
        double y,
        double width,
        double height,
        double minSize = 4.0) =>
        ClampBoundsToCanvas(x, y, width, height, DefaultCanvasWidth, DefaultCanvasHeight, minSize);

    public static ResolvedRect ClampBoundsToCanvas(
        double x,
        double y,
        double width,
        double height,
        double canvasWidth,
        double canvasHeight,
        double minSize = 4.0)
    {
        var safeW = Math.Round(Math.Clamp(width, minSize, canvasWidth), 1);
        var safeH = Math.Round(Math.Clamp(height, minSize, canvasHeight), 1);
        var safeX = Math.Round(Math.Clamp(x, 0.0, Math.Max(0.0, canvasWidth - safeW)), 1);
        var safeY = Math.Round(Math.Clamp(y, 0.0, Math.Max(0.0, canvasHeight - safeH)), 1);
        return new ResolvedRect(safeX, safeY, safeW, safeH);
    }

    private static (double X, double Y) GetCornerPoint(ResolvedRect rect, string? cornerRaw)
    {
        var (ox, oy) = GetCornerOffset(rect.Width, rect.Height, cornerRaw);
        return (rect.X + ox, rect.Y + oy);
    }

    private static (double OffsetX, double OffsetY) GetCornerOffset(double width, double height, string? cornerRaw)
    {
        var corner = NormalizeCorner(cornerRaw);
        return corner switch
        {
            1 => (width, 0),
            2 => (0, height),
            3 => (width, height),
            4 => (width / 2.0, 0),
            5 => (width, height / 2.0),
            6 => (width / 2.0, height),
            7 => (0, height / 2.0),
            8 => (width / 2.0, height / 2.0),
            _ => (0, 0)
        };
    }

    private static int NormalizeCorner(string? cornerRaw)
    {
        if (string.IsNullOrWhiteSpace(cornerRaw))
        {
            return 0;
        }

        var trimmed = cornerRaw.Trim();
        if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num))
        {
            return num;
        }

        return trimmed.ToUpperInvariant() switch
        {
            "PIN_TOPLEFT" or "TOP_LEFT" or "TOPLEFT" => 0,
            "PIN_TOPRIGHT" or "TOP_RIGHT" or "TOPRIGHT" => 1,
            "PIN_BOTTOMLEFT" or "BOTTOM_LEFT" or "BOTTOMLEFT" => 2,
            "PIN_BOTTOMRIGHT" or "BOTTOM_RIGHT" or "BOTTOMRIGHT" => 3,
            "PIN_CENTER_TOP" or "CENTER_TOP" or "CENTERTOP" => 4,
            "PIN_CENTER_RIGHT" or "CENTER_RIGHT" or "CENTERRIGHT" => 5,
            "PIN_CENTER_BOTTOM" or "CENTER_BOTTOM" or "CENTERBOTTOM" => 6,
            "PIN_CENTER_LEFT" or "CENTER_LEFT" or "CENTERLEFT" => 7,
            "PIN_CENTER" or "CENTER" => 8,
            _ => 0
        };
    }

    private static bool IsOrthoSizeToken(string? raw, out double factor)
    {
        factor = 1.0;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var token = raw.Trim();
        if (!token.StartsWith("o", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        factor = ParseDoubleOrZero(token[1..]);
        if (factor <= 0)
        {
            factor = 1.0;
        }

        return true;
    }

    private static (double Scale, double Offset) ParseScaleAndOffset(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (0.0, 0.0);
        }

        var span = text.Trim();
        var index = 0;
        if (span[index] == '+' || span[index] == '-')
        {
            index++;
        }

        var numStart = index;
        while (index < span.Length && (char.IsDigit(span[index]) || span[index] == '.'))
        {
            index++;
        }

        if (index == numStart || !double.TryParse(span[..index], NumberStyles.Float, CultureInfo.InvariantCulture, out var scale))
        {
            return (ParseDoubleOrZero(span), 0.0);
        }

        var offset = index < span.Length ? ParseDoubleOrZero(span[index..]) : 0.0;
        return (scale, offset);
    }

    private static double ParseDoubleOrZero(string text) =>
        TryParseDouble(text, out var value) ? value : 0.0;

    private static bool TryParseDouble(string? text, out double value)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            value = 0;
            return false;
        }

        var span = text.Trim();
        if (double.TryParse(span, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        // Soporta expresiones simples de Source VGUI como "c-208+273" (parte "-208+273")
        var total = 0.0;
        var index = 0;
        var foundAny = false;
        while (index < span.Length)
        {
            var sign = 1.0;
            if (span[index] == '+')
            {
                index++;
            }
            else if (span[index] == '-')
            {
                sign = -1.0;
                index++;
            }

            var start = index;
            while (index < span.Length && (char.IsDigit(span[index]) || span[index] == '.'))
            {
                index++;
            }

            if (index == start)
            {
                value = 0;
                return false;
            }

            if (!double.TryParse(span[start..index], NumberStyles.Float, CultureInfo.InvariantCulture, out var term))
            {
                value = 0;
                return false;
            }

            total += sign * term;
            foundAny = true;

            while (index < span.Length && char.IsWhiteSpace(span[index]))
            {
                index++;
            }
        }

        value = total;
        return foundAny;
    }
}

