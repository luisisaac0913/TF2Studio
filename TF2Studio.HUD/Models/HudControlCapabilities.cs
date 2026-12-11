using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;

namespace TF2Studio.HUD.Models;

/// <summary>
/// Categoría real del control VGUI según su ControlName y propiedades.
/// </summary>
public enum HudControlCategory
{
    CompositeContainer = 0,
    TextButton = 1,
    ImageButton = 2,
    Label = 3,
    Image = 4,
    ProgressBar = 5,
    Other = 6
}

/// <summary>
/// Capacidades reales soportadas por un control VGUI en el inspector y editor en detalle.
/// </summary>
public sealed record HudControlCapabilities(
    HudControlCategory Category,
    string CategoryDisplayName,
    bool SupportsText,
    bool SupportsFont,
    bool SupportsTextAlignment,
    bool SupportsImage,
    bool SupportsButtonStates,
    bool SupportsButtonImageColors,
    bool SupportsSubImage,
    bool SupportsBackgroundColor,
    bool SupportsForegroundColor,
    bool SupportsBorder,
    bool SupportsPaintBackgroundType,
    bool HasChildElements);

public static class HudControlCapabilityResolver
{
    public static HudControlCategory ResolveCategory(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (element.Kind == HudElementKind.Text)
        {
            return HudControlCategory.Label;
        }

        if (element.Kind is HudElementKind.Image or HudElementKind.Gif)
        {
            return HudControlCategory.Image;
        }

        if (element.Kind == HudElementKind.Circle)
        {
            return HudControlCategory.Other;
        }

        if (element.Kind == HudElementKind.Rectangle)
        {
            return HudControlCategory.CompositeContainer;
        }

        if (element.Kind == HudElementKind.ActionButton)
        {
            return HudControlCategory.TextButton;
        }

        var control = (element.ControlName ?? string.Empty).Trim();

        if (string.Equals(control, "CExImageButton", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "ImageButton", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "CTFImageButton", StringComparison.OrdinalIgnoreCase))
        {
            return HudControlCategory.ImageButton;
        }

        if (string.Equals(control, "CExButton", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "Button", StringComparison.OrdinalIgnoreCase) ||
            control.EndsWith("Button", StringComparison.OrdinalIgnoreCase))
        {
            return HudControlCategory.TextButton;
        }

        if (string.Equals(control, "CExLabel", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "Label", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "CTFLabel", StringComparison.OrdinalIgnoreCase) ||
            control.EndsWith("Label", StringComparison.OrdinalIgnoreCase))
        {
            return HudControlCategory.Label;
        }

        if (string.Equals(control, "ImagePanel", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "CTFImagePanel", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "ScalableImagePanel", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "CIconPanel", StringComparison.OrdinalIgnoreCase) ||
            control.Contains("ImagePanel", StringComparison.OrdinalIgnoreCase))
        {
            return HudControlCategory.Image;
        }

        if (control.Contains("ProgressBar", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "CTFContinuousProgressBar", StringComparison.OrdinalIgnoreCase))
        {
            return HudControlCategory.ProgressBar;
        }

        if (element.IsParentContainer ||
            string.Equals(control, "EditablePanel", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "Panel", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "Frame", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "CPvPRankPanel", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "CTFClientScoreBoardDialog", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(control, "CTFMatchmakingDashboard", StringComparison.OrdinalIgnoreCase) ||
            control.EndsWith("Panel", StringComparison.OrdinalIgnoreCase) &&
            !control.Contains("ListPanel", StringComparison.OrdinalIgnoreCase) &&
            !control.Contains("ModelPanel", StringComparison.OrdinalIgnoreCase))
        {
            return HudControlCategory.CompositeContainer;
        }

        return HudControlCategory.Other;
    }

    public static HudControlCapabilities Resolve(HudVisualElement element, bool hasScreenChildren = false)
    {
        ArgumentNullException.ThrowIfNull(element);

        var hasChildren = hasScreenChildren || element.NestedChildren.Count > 0 || element.SubElements.Count > 0;
        var category = ResolveCategory(element);

        if (element.IsDamageAccountPanel)
        {
            return new HudControlCapabilities(
                HudControlCategory.Other,
                "Números de daño",
                SupportsText: false,
                SupportsFont: true,
                SupportsTextAlignment: false,
                SupportsImage: false,
                SupportsButtonStates: false,
                SupportsButtonImageColors: false,
                SupportsSubImage: false,
                SupportsBackgroundColor: false,
                SupportsForegroundColor: true,
                SupportsBorder: false,
                SupportsPaintBackgroundType: false,
                HasChildElements: false);
        }

        if (element.IsKillfeedPanel)
        {
            return new HudControlCapabilities(
                HudControlCategory.CompositeContainer,
                "Contenedor compuesto",
                SupportsText: false,
                SupportsFont: true,
                SupportsTextAlignment: false,
                SupportsImage: false,
                SupportsButtonStates: false,
                SupportsButtonImageColors: false,
                SupportsSubImage: false,
                SupportsBackgroundColor: true,
                SupportsForegroundColor: false,
                SupportsBorder: false,
                SupportsPaintBackgroundType: false,
                HasChildElements: hasChildren);
        }

        if (element.Kind == HudElementKind.Rectangle)
        {
            return new HudControlCapabilities(
                HudControlCategory.CompositeContainer,
                "Panel / Rectángulo",
                SupportsText: false,
                SupportsFont: false,
                SupportsTextAlignment: false,
                SupportsImage: false,
                SupportsButtonStates: false,
                SupportsButtonImageColors: false,
                SupportsSubImage: false,
                SupportsBackgroundColor: true,
                SupportsForegroundColor: false,
                SupportsBorder: true,
                SupportsPaintBackgroundType: true,
                HasChildElements: hasChildren);
        }

        if (element.Kind == HudElementKind.Circle)
        {
            return new HudControlCapabilities(
                HudControlCategory.Other,
                "Círculo decorativo",
                SupportsText: false,
                SupportsFont: false,
                SupportsTextAlignment: false,
                SupportsImage: false,
                SupportsButtonStates: false,
                SupportsButtonImageColors: false,
                SupportsSubImage: false,
                SupportsBackgroundColor: true,
                SupportsForegroundColor: false,
                SupportsBorder: false,
                SupportsPaintBackgroundType: false,
                HasChildElements: false);
        }

        return category switch
        {
            HudControlCategory.CompositeContainer => new HudControlCapabilities(
                HudControlCategory.CompositeContainer,
                "Contenedor compuesto",
                SupportsText: false,
                SupportsFont: false,
                SupportsTextAlignment: false,
                SupportsImage: false,
                SupportsButtonStates: false,
                SupportsButtonImageColors: false,
                SupportsSubImage: false,
                SupportsBackgroundColor: true,
                SupportsForegroundColor: false,
                SupportsBorder: true,
                SupportsPaintBackgroundType: true,
                HasChildElements: hasChildren),

            HudControlCategory.TextButton => ResolveTextButtonCapabilities(element, hasChildren),

            HudControlCategory.ImageButton => ResolveImageButtonCapabilities(element, hasChildren),

            HudControlCategory.Label => new HudControlCapabilities(
                HudControlCategory.Label,
                "Etiqueta de texto",
                SupportsText: true,
                SupportsFont: true,
                SupportsTextAlignment: true,
                SupportsImage: false,
                SupportsButtonStates: false,
                SupportsButtonImageColors: false,
                SupportsSubImage: false,
                SupportsBackgroundColor: true,
                SupportsForegroundColor: true,
                SupportsBorder: true,
                SupportsPaintBackgroundType: true,
                HasChildElements: hasChildren),

            HudControlCategory.Image => new HudControlCapabilities(
                HudControlCategory.Image,
                "Imagen / Ícono",
                SupportsText: false,
                SupportsFont: false,
                SupportsTextAlignment: false,
                SupportsImage: true,
                SupportsButtonStates: false,
                SupportsButtonImageColors: false,
                SupportsSubImage: false,
                SupportsBackgroundColor: string.IsNullOrWhiteSpace(element.Image) || !string.IsNullOrWhiteSpace(element.FillColorRaw),
                SupportsForegroundColor: false,
                SupportsBorder: true,
                SupportsPaintBackgroundType: false,
                HasChildElements: hasChildren),

            HudControlCategory.ProgressBar => new HudControlCapabilities(
                HudControlCategory.ProgressBar,
                "Barra / Medidor",
                SupportsText: false,
                SupportsFont: false,
                SupportsTextAlignment: false,
                SupportsImage: false,
                SupportsButtonStates: false,
                SupportsButtonImageColors: false,
                SupportsSubImage: false,
                SupportsBackgroundColor: true,
                SupportsForegroundColor: true,
                SupportsBorder: true,
                SupportsPaintBackgroundType: false,
                HasChildElements: hasChildren),

            _ => ResolveOtherCapabilities(element, hasChildren)
        };
    }

    private static HudControlCapabilities ResolveTextButtonCapabilities(HudVisualElement element, bool hasChildren)
    {
        var supportsButtonImage = HudImageFitCalculator.IsImageCapableButton(element);
        return new HudControlCapabilities(
            HudControlCategory.TextButton,
            element.Kind == HudElementKind.ActionButton ? "Botón de acción TF2" : "Botón de texto",
            SupportsText: true,
            SupportsFont: true,
            SupportsTextAlignment: true,
            SupportsImage: supportsButtonImage,
            SupportsButtonStates: true,
            SupportsButtonImageColors: supportsButtonImage || element.ImageDrawColorRaw is not null || element.ImageArmedColorRaw is not null,
            SupportsSubImage: element.HasSubImageBlock,
            SupportsBackgroundColor: false,
            SupportsForegroundColor: false,
            SupportsBorder: true,
            SupportsPaintBackgroundType: true,
            HasChildElements: hasChildren);
    }

    private static HudControlCapabilities ResolveImageButtonCapabilities(HudVisualElement element, bool hasChildren)
    {
        var hasText = element.Kind == HudElementKind.ActionButton ||
                      !string.IsNullOrWhiteSpace(element.LabelText) ||
                      string.Equals(element.Id, "SubButton", StringComparison.OrdinalIgnoreCase) ||
                      (!element.HasSubImageBlock && !string.IsNullOrWhiteSpace(element.Font));
        var hasButtonImage = element.Kind == HudElementKind.ActionButton ||
                             element.HasSubImageBlock ||
                             !string.IsNullOrWhiteSpace(element.Image) ||
                             element.SourceBlock?.FindProperty("image_default") is not null ||
                             element.SourceBlock?.FindProperty("image_armed") is not null;

        return new HudControlCapabilities(
            HudControlCategory.ImageButton,
            "Botón con imagen",
            SupportsText: hasText,
            SupportsFont: hasText,
            SupportsTextAlignment: hasText,
            SupportsImage: hasButtonImage,
            SupportsButtonStates: true,
            SupportsButtonImageColors: true,
            SupportsSubImage: true,
            SupportsBackgroundColor: false,
            SupportsForegroundColor: false,
            SupportsBorder: true,
            SupportsPaintBackgroundType: true,
            HasChildElements: hasChildren);
    }

    private static HudControlCapabilities ResolveOtherCapabilities(HudVisualElement element, bool hasChildren)
    {
        var control = element.ControlName ?? string.Empty;
        var isListPanel = control.Contains("ListPanel", StringComparison.OrdinalIgnoreCase);
        var isModelPanel = control.Contains("ModelPanel", StringComparison.OrdinalIgnoreCase);
        var isTextCapable = !isModelPanel &&
                            (control.Contains("TextEntry", StringComparison.OrdinalIgnoreCase) ||
                             (!isListPanel && !string.IsNullOrWhiteSpace(element.LabelText)) ||
                             (!isListPanel && !string.IsNullOrWhiteSpace(element.Font)));
        var supportsFontOrColor = isTextCapable || isListPanel;
        var isImageCapable = !string.IsNullOrWhiteSpace(element.Image);

        return new HudControlCapabilities(
            HudControlCategory.Other,
            isModelPanel ? "Modelo / Escena" : isListPanel ? "Lista de jugadores" : "Control",
            SupportsText: isTextCapable,
            SupportsFont: supportsFontOrColor,
            SupportsTextAlignment: isTextCapable,
            SupportsImage: isImageCapable,
            SupportsButtonStates: false,
            SupportsButtonImageColors: false,
            SupportsSubImage: false,
            SupportsBackgroundColor: true,
            SupportsForegroundColor: supportsFontOrColor,
            SupportsBorder: true,
            SupportsPaintBackgroundType: false,
            HasChildElements: hasChildren);
    }
}

