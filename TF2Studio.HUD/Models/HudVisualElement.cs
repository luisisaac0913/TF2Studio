using System.Globalization;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Models;

public enum HudElementKind
{
    Control = 0,
    Text = 1,
    Rectangle = 2,
    Circle = 3,
    Image = 4,
    Gif = 5
}

public readonly record struct HudColor(byte R, byte G, byte B, byte A = 255)
{
    public string ToRgbaString() => $"{R} {G} {B} {A}";
    public string ToHexString() => $"#{A:X2}{R:X2}{G:X2}{B:X2}";

    public static bool TryParseRgba(string? raw, out HudColor color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var parts = raw.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || parts.Length > 4)
        {
            return false;
        }

        if (!byte.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var r) ||
            !byte.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var g) ||
            !byte.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var b))
        {
            return false;
        }

        byte a = 255;
        if (parts.Length == 4 &&
            !byte.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out a))
        {
            return false;
        }

        color = new HudColor(r, g, b, a);
        return true;
    }

    public static bool TryParseHex(string? hex, out HudColor color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(hex))
        {
            return false;
        }

        var clean = hex.Trim().TrimStart('#');
        if (clean.Length == 6 &&
            byte.TryParse(clean[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r6) &&
            byte.TryParse(clean[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g6) &&
            byte.TryParse(clean[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b6))
        {
            color = new HudColor(r6, g6, b6, 255);
            return true;
        }

        if (clean.Length == 8 &&
            byte.TryParse(clean[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var a8) &&
            byte.TryParse(clean[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r8) &&
            byte.TryParse(clean[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g8) &&
            byte.TryParse(clean[6..8], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b8))
        {
            color = new HudColor(r8, g8, b8, a8);
            return true;
        }

        return false;
    }
}

/// <summary>
/// Subelemento visual dentro de un control compuesto de TF2 (ej. SubImage en un botón).
/// </summary>
public sealed class HudSubElementPreview
{
    public string Id { get; set; } = string.Empty;
    public string ControlName { get; set; } = string.Empty;
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public int ZPos { get; set; }
    public bool Visible { get; set; } = true;
    public string? Font { get; set; }
    public string? LabelText { get; set; }
    public string? TextAlignmentRaw { get; set; }
    public string? Image { get; set; }
    public bool ScaleImage { get; set; }
    public string? ImageDrawColorRaw { get; set; }
    public string? BorderName { get; set; }
    public string? FgColorRaw { get; set; }
    public string? BgColorRaw { get; set; }
}

/// <summary>
/// Representa un elemento visual editable extraído de un archivo .res de TF2.
/// </summary>
public sealed class HudVisualElement
{
    public string Id { get; set; } = string.Empty;
    public string ControlName { get; set; } = string.Empty;
    public string FieldName { get; set; } = string.Empty;
    public string FriendlyName { get; set; } = string.Empty;
    public HudElementKind Kind { get; set; } = HudElementKind.Control;

    public string XPosRaw { get; set; } = "0";
    public string YPosRaw { get; set; } = "0";
    public string WideRaw { get; set; } = "100";
    public string TallRaw { get; set; } = "40";

    public string? XPosMinmodeRaw { get; set; }
    public string? YPosMinmodeRaw { get; set; }
    public string? WideMinmodeRaw { get; set; }
    public string? TallMinmodeRaw { get; set; }
    public string? FontMinmode { get; set; }
    public bool MinmodeBoundsModifiedByUser { get; set; }

    public double CanvasX { get; set; }
    public double CanvasY { get; set; }
    public double CanvasWidth { get; set; } = 100;
    public double CanvasHeight { get; set; } = 40;

    public bool Visible { get; set; } = true;
    public bool Enabled { get; set; } = true;
    public int ZPos { get; set; }

    public string? FgColorRaw { get; set; }
    public string? BgColorRaw { get; set; }
    public string? FillColorRaw { get; set; }
    public string? Font { get; set; }
    public string? LabelText { get; set; }
    public string? TextAlignmentRaw { get; set; }
    public string? Image { get; set; }
    public string? ImageDrawColorRaw { get; set; }
    public bool ScaleImage { get; set; }
    public int Alpha { get; set; } = 255;

    public string? BorderName { get; set; }
    public string? BorderDefaultName { get; set; }
    public string? BorderArmedName { get; set; }
    public bool? PaintBorder { get; set; }

    public string? CustomBorderColorRaw { get; set; }
    public int CustomBorderThickness { get; set; } = 2;
    public bool CustomBorderRounded { get; set; }
    public string? CustomBorderImage { get; set; }

    public string? PinToSibling { get; set; }
    public string? PinToSiblingCorner { get; set; }
    public string? PinCornerToSibling { get; set; }

    public bool IsParentContainer { get; set; }
    public bool IsHudLayoutContainer { get; set; }
    public bool IsRootScreenLocked { get; set; }
    public string? ParentContainerId { get; set; }
    public double ParentOffsetX { get; set; }
    public double ParentOffsetY { get; set; }
    public double? ParentContainerWidth { get; set; }
    public double? ParentContainerHeight { get; set; }

    public bool IsInheritedFromBase { get; set; }
    public bool IsAddedByEditor { get; set; }
    public bool IsHiddenByUser { get; set; }
    public bool BoundsModifiedByUser { get; set; }
    public bool BgColorModifiedByUser { get; set; }
    public bool BorderModifiedByUser { get; set; }
    public bool ImageModifiedByUser { get; set; }

    public List<HudSubElementPreview> SubElements { get; } = [];

    public VdfBlockNode? SourceBlock { get; set; }
}

