using TF2Studio.HUD.Models;

namespace TF2Studio.HUD.Screens;

/// <summary>
/// Determina qué elementos con "visible" "0" en TF2 deben mostrarse automáticamente como vista previa
/// atenuada (~60% de opacidad) sin modificar la propiedad Visible del .res.
/// </summary>
public static class HudPreviewVisibilityPolicy
{
    public const double DimmedHiddenPreviewOpacity = 0.60;

    private static readonly HashSet<string> KeyHiddenPreviewIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "AmmoInClip",
        "AmmoInClipShadow",
        "AmmoInReserve",
        "AmmoInReserveShadow",
        "AmmoNoClip",
        "HudWeaponLowAmmoImage",
        "TimePanelValue",
        "WaitingForPlayersLabel",
        "WaitingForPlayersBG",
        "OvertimeLabel",
        "OvertimeBG",
        "SuddenDeathLabel",
        "SuddenDeathBG",
        "ServerTimeLimitLabel",
        "IndividualChargesLabel",
        "ChargeMeter1",
        "ChargeMeter2",
        "ChargeMeter3",
        "ChargeMeter4"
    };

    public static bool ShouldAutoPreview(
        IReadOnlyCollection<HudVisualElement> screenElements,
        HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(screenElements);
        ArgumentNullException.ThrowIfNull(element);

        if (element.Visible)
        {
            return false;
        }

        // Si el usuario ocultó o eliminó explícitamente este control nativo, no reactivarlo como auto-preview
        if (element.IsHiddenByUser)
        {
            return false;
        }

        var contentElements = screenElements.Where(e => !e.IsHudLayoutContainer && !e.IsHiddenByUser).ToList();
        if (contentElements.Count > 0 && contentElements.All(e => !e.Visible))
        {
            return true;
        }

        return KeyHiddenPreviewIds.Contains(element.Id) ||
               (!string.IsNullOrWhiteSpace(element.FieldName) && KeyHiddenPreviewIds.Contains(element.FieldName));
    }

    public static bool ShouldSuppressOverlapPreview(
        IReadOnlyCollection<HudVisualElement> screenElements,
        HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(screenElements);
        ArgumentNullException.ThrowIfNull(element);

        if (!string.Equals(element.Id, "LocalPlayerDuelStatsPanel", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return screenElements.Any(e =>
            !ReferenceEquals(e, element) &&
            e.Visible &&
            string.Equals(e.Id, "LocalPlayerStatsPanel", StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsBackgroundUtilityOverlay(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (string.Equals(element.ControlName, "CEmbeddedItemModelPanel", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(element.Id, "icon_generator", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(element.ControlName, "CCompetitiveAccessInfoPanel", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(element.Id, "CompetitiveAccessInfoPanel", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals(element.Id, "RankModelPanel", StringComparison.OrdinalIgnoreCase) &&
               (element.CanvasWidth >= 800 || element.CanvasHeight >= 800);
    }

    /// <summary>
    /// Determina si un elemento del documento debe cargarse en el lienzo editable del workspace.
    /// Los paneles raíz bloqueados de pantalla completa (<see cref="HudVisualElement.IsRootScreenLocked"/>)
    /// permanecen intactos dentro del VDF, pero no se exponen en el editor.
    /// </summary>
    public static bool ShouldIncludeInEditorCanvas(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return !element.IsRootScreenLocked;
    }

    public static int ResolveCanvasZPos(HudVisualElement element, int currentZPos)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (element.IsRootScreenLocked)
        {
            return -1000;
        }

        return IsBackgroundUtilityOverlay(element) ? -900 : currentZPos;
    }
}

