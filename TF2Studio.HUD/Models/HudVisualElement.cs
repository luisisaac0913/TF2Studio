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
    Gif = 5,
    ActionButton = 6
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

    public (double Hue, double Saturation, double Value) ToHsv()
    {
        var r = R / 255.0;
        var g = G / 255.0;
        var b = B / 255.0;

        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;

        double hue = 0;
        if (delta > 1e-6)
        {
            if (Math.Abs(max - r) < 1e-9)
            {
                hue = 60.0 * (((g - b) / delta) % 6.0);
            }
            else if (Math.Abs(max - g) < 1e-9)
            {
                hue = 60.0 * (((b - r) / delta) + 2.0);
            }
            else
            {
                hue = 60.0 * (((r - g) / delta) + 4.0);
            }

            if (hue < 0)
            {
                hue += 360.0;
            }
        }

        var saturation = max > 1e-6 ? delta / max : 0.0;
        return (hue, saturation, max);
    }

    public static HudColor FromHsv(double hue, double saturation, double value, byte alpha = 255)
    {
        var h = ((hue % 360.0) + 360.0) % 360.0;
        var s = Math.Clamp(saturation, 0.0, 1.0);
        var v = Math.Clamp(value, 0.0, 1.0);

        var c = v * s;
        var x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
        var m = v - c;

        var (rp, gp, bp) = h switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x)
        };

        return new HudColor(
            (byte)Math.Clamp((int)Math.Round((rp + m) * 255.0), 0, 255),
            (byte)Math.Clamp((int)Math.Round((gp + m) * 255.0), 0, 255),
            (byte)Math.Clamp((int)Math.Round((bp + m) * 255.0), 0, 255),
            alpha);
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
    public string? CommandRaw { get; set; }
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
    public string? DefaultBgColorRaw { get; set; }
    public string? ArmedBgColorRaw { get; set; }
    public string? DepressedBgColorRaw { get; set; }
    public string? DefaultFgColorRaw { get; set; }
    public string? ArmedFgColorRaw { get; set; }
    public string? DepressedFgColorRaw { get; set; }
    public string? Font { get; set; }
    public string? LabelText { get; set; }
    public string? CommandRaw { get; set; }
    public string? TextAlignmentRaw { get; set; }
    public string? Image { get; set; }
    public string? ImageDrawColorRaw { get; set; }
    public string? ImageArmedColorRaw { get; set; }
    public bool ScaleImage { get; set; }
    public int Alpha { get; set; } = 255;

    public string? BorderName { get; set; }
    public string? BorderDefaultName { get; set; }
    public string? BorderArmedName { get; set; }
    public bool? PaintBorder { get; set; }
    public bool? PaintBackground { get; set; }
    public string? PaintBackgroundTypeRaw { get; set; }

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
    public bool IsPositionLocked { get; set; }
    public bool IsNestedChild { get; set; }
    public bool ProportionalToParent { get; set; }
    public string? ParentContainerId { get; set; }
    public HudVisualElement? ParentContainerElement { get; set; }
    public double ParentOffsetX { get; set; }
    public double ParentOffsetY { get; set; }
    public double? ParentContainerWidth { get; set; }
    public double? ParentContainerHeight { get; set; }

    public bool IsInheritedFromBase { get; set; }
    public bool IsAddedByEditor { get; set; }
    public bool IsMaterializedByEditor { get; set; }
    public bool IsHiddenByUser { get; set; }
    public bool IsPreviewingOffscreenContainer { get; set; }
    public bool IsGameMenuPreviewButton { get; set; }

    public bool IsExplicitlyZeroSized =>
        IsZeroDimensionToken(WideRaw) || IsZeroDimensionToken(TallRaw);

    public bool IsExplicitlyOffscreenCoordinate =>
        IsFarOffscreenToken(XPosRaw) ||
        IsFarOffscreenToken(YPosRaw) ||
        IsFarOffscreenNumber(CanvasX) ||
        IsFarOffscreenNumber(CanvasY);

    private static bool IsZeroDimensionToken(string? raw) =>
        !string.IsNullOrWhiteSpace(raw) &&
        double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
        value <= 0.01;

    private static bool IsFarOffscreenToken(string? raw) =>
        !string.IsNullOrWhiteSpace(raw) &&
        double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
        IsFarOffscreenNumber(value);

    private static bool IsFarOffscreenNumber(double value) =>
        value >= 2000.0 || value <= -2000.0;
    public bool BoundsModifiedByUser { get; set; }
    public bool BgColorModifiedByUser { get; set; }
    public bool ButtonStatesModifiedByUser { get; set; }
    public bool BorderModifiedByUser { get; set; }
    public bool ImageModifiedByUser { get; set; }
    public bool ScaleImageModifiedByUser { get; set; }
    public bool VisibleModifiedByUser { get; set; }
    public bool OpacityModifiedByUser { get; set; }
    public bool PinToSiblingModifiedByUser { get; set; }
    public bool SpecialTextOrFontModifiedByUser { get; set; }
    public bool SpecialPropertiesModifiedByUser { get; set; }

    public bool HasOwnVisualEdits =>
        IsAddedByEditor ||
        BoundsModifiedByUser ||
        MinmodeBoundsModifiedByUser ||
        BgColorModifiedByUser ||
        ButtonStatesModifiedByUser ||
        BorderModifiedByUser ||
        ImageModifiedByUser ||
        ScaleImageModifiedByUser ||
        VisibleModifiedByUser ||
        OpacityModifiedByUser ||
        PinToSiblingModifiedByUser ||
        SpecialTextOrFontModifiedByUser ||
        SpecialPropertiesModifiedByUser;

    public bool HasAnyUserEdits =>
        HasOwnVisualEdits ||
        NestedChildren.Any(c => c.HasAnyUserEdits);

    // Propiedades específicas de Números de daño (CDamageAccountPanel)
    public bool IsDamageAccountPanel => string.Equals(Id, "CDamageAccountPanel", StringComparison.OrdinalIgnoreCase);
    public string? PositiveColorRaw { get; set; }
    public string? NegativeColorRaw { get; set; }
    public string? DeltaLifetimeRaw { get; set; }
    public string? DeltaItemFont { get; set; }
    public string? DeltaItemFontBig { get; set; }
    public string? TextXRaw { get; set; }
    public string? TextYRaw { get; set; }
    public string? DeltaItemEndYRaw { get; set; }

    // Propiedades específicas de Killfeed (HudDeathNotice en scripts/hudlayout.res)
    public bool IsKillfeedPanel => string.Equals(Id, "HudDeathNotice", StringComparison.OrdinalIgnoreCase);
    public int MaxDeathNotices { get; set; } = 4;
    public int LineHeight { get; set; } = 16;
    public int LineSpacing { get; set; } = 4;
    public int CornerGap { get; set; } = 3;
    public bool RightJustify { get; set; } = true;
    public string? IconScaleRaw { get; set; }
    public string? BaseBackgroundColorRaw { get; set; }
    public string? LocalBackgroundColorRaw { get; set; }
    public string? TeamBlueColorRaw { get; set; }
    public string? TeamRedColorRaw { get; set; }
    public string? IconColorRaw { get; set; }
    public string? LocalPlayerColorRaw { get; set; }

    public List<HudSubElementPreview> SubElements { get; } = [];
    public List<HudVisualElement> NestedChildren { get; } = [];

    public bool HasSubImageBlock =>
        SourceBlock?.FindBlock("SubImage") is not null ||
        NestedChildren.Any(c => string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase));

    public bool CanMaterializeSubImage =>
        !HasSubImageBlock &&
        (ControlName.Contains("Button", StringComparison.OrdinalIgnoreCase) ||
         string.Equals(ControlName, "EditablePanel", StringComparison.OrdinalIgnoreCase));

    public HudControlCapabilities GetCapabilities(bool hasScreenChildren = false) =>
        HudControlCapabilityResolver.Resolve(this, hasScreenChildren);

    public VdfBlockNode? SourceBlock { get; set; }

    /// <summary>
    /// Bloque combinado procedente de la cadena #base cuando el archivo hijo sobreescribe parcialmente un elemento.
    /// Permite comparar qué propiedades siguen heredadas para no aplanar la herencia al guardar.
    /// </summary>
    public VdfBlockNode? BaseMergedBlock { get; set; }

    /// <summary>
    /// Bloque combinado opcional de plantilla externa (#base + tarjeta) para previsualizar subelementos
    /// en menús de clase (Engineer/Spy) sin modificar el .res contenedor al guardar.
    /// </summary>
    public VdfBlockNode? PreviewTemplateBlock { get; set; }
}

