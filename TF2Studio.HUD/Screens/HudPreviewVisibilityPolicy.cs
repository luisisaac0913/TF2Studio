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
        "ChargeMeter4",
        "SpectatorGUIHealth",
        "KillStreakIcon",
        "RankPanel"
    };

    public static bool ShouldShowHiddenElement(
        HudVisualElement element,
        bool showStockHiddenElements,
        bool showUserHiddenElements)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (element.Visible)
        {
            return true;
        }

        return element.IsHiddenByUser
            ? showUserHiddenElements
            : showStockHiddenElements;
    }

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

        if (element.IsHudLayoutContainer)
        {
            return true;
        }

        if (IsInventoryInternalPlaceholder(element))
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

        if (string.Equals(element.Id, "LocalPlayerDuelStatsPanel", StringComparison.OrdinalIgnoreCase))
        {
            return screenElements.Any(e =>
                !ReferenceEquals(e, element) &&
                e.Visible &&
                string.Equals(e.Id, "LocalPlayerStatsPanel", StringComparison.OrdinalIgnoreCase));
        }

        // Si existe RankPanel en el menú principal, simular el rango en línea en lugar de mostrar el aviso "Sin conexión GC"
        if (string.Equals(element.Id, "NoGCMessage", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(element.Id, "NoGCImage", StringComparison.OrdinalIgnoreCase))
        {
            return screenElements.Any(e =>
                !ReferenceEquals(e, element) &&
                !e.IsHiddenByUser &&
                string.Equals(e.Id, "RankPanel", StringComparison.OrdinalIgnoreCase));
        }

        // El botón de ajustes del rango se integra dentro de la vista previa de Panel de rango para evitar hitboxes encimados
        if (string.Equals(element.Id, "CycleRankTypeButton", StringComparison.OrdinalIgnoreCase))
        {
            return screenElements.Any(e =>
                !ReferenceEquals(e, element) &&
                !e.IsHiddenByUser &&
                string.Equals(e.Id, "RankPanel", StringComparison.OrdinalIgnoreCase) &&
                e.NestedChildren.Any(c => string.Equals(c.Id, "CycleRankTypeButton", StringComparison.OrdinalIgnoreCase)));
        }

        return false;
    }

        return false;
    }

    private static readonly HashSet<string> ContextualOverlayExactIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "MvMScoreboard",
        "mouseOverItemPanel",
        "ClassHighlightPanel",
        "NotificationsPresentPanel",
        "armory_panel",
        "ArmoryPanel",
        "BackpackPanel",
        "ClassLoadoutPanel",
        "InspectionPanel",
        "TooltipPanel",
        "RankTooltipPanel",
        "ScreenshotPanel",
        "itempanel",
        "TargetIDBG_Spec_Blue",
        "TargetIDBG_Spec_Red",
        "MOTD_Panel",
        "Notifications_Panel",
        "SafeMode",
        "StreamListPanel",
        "icon_generator",
        "CompetitiveAccessInfoPanel",
        "RankModelPanel"
    };

    private static readonly string[] ContextualOverlayPrefixes =
    [
        "Explanation",
        "MVMUpgrade"
    ];

    private static readonly HashSet<string> InventoryInternalPlaceholderIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "armory_panel",
        "ArmoryPanel",
        "backpack_panel",
        "BackpackPanel",
        "class_loadout_panel",
        "ClassLoadoutPanel",
        "InspectionPanel",
        "CharInfoLoadoutSubPanel"
    };

    /// <summary>
    /// Identifica contenedores internos ocultos o placeholders vacíos de <c>charinfoloadoutsubpanel.res</c>
    /// que no deben renderizarse ni mostrar texto en el lienzo cuando <c>Mostrar ocultos</c> está desactivado.
    /// </summary>
    public static bool IsInventoryInternalPlaceholder(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        var idMatch = InventoryInternalPlaceholderIds.Contains(element.Id) ||
                      (!string.IsNullOrWhiteSpace(element.FieldName) && InventoryInternalPlaceholderIds.Contains(element.FieldName));
        if (idMatch)
        {
            return true;
        }

        if (!element.Visible &&
            (string.Equals(element.Id, "ItemsLabel", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(element.Id, "ClassLabel", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(element.Id, "NoSteamLabel", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(element.Id, "NoGCLabel", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return false;
    }

    public static bool IsContextualOverlay(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (MatchesContextualOverlayKey(element.Id) || MatchesContextualOverlayKey(element.FieldName))
        {
            return true;
        }

        return false;
    }

    public static bool ShouldShowContextualOverlay(
        HudVisualElement element,
        bool showContextualOverlays,
        bool isSelected)
    {
        ArgumentNullException.ThrowIfNull(element);
        return !IsContextualOverlay(element) || showContextualOverlays || isSelected;
    }

    private static bool MatchesContextualOverlayKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        var trimmed = key.Trim();
        if (ContextualOverlayExactIds.Contains(trimmed))
        {
            return true;
        }

        foreach (var prefix in ContextualOverlayPrefixes)
        {
            if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static readonly HashSet<string> ProtectedBackgroundIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "BackgroundHeader",
        "BackgroundFooter",
        "MainBackground",
        "BGPanel",
        "Gradient",
        "HeaderLine",
        "FooterLine",
        "TopLine",
        "MainBG",
        "AveragesBG",
        "RecordsBG",
        "RecordsSubBG1",
        "ShadedBar",
        "ClassMenuBG"
    };

    private static readonly HashSet<string> FullscreenTransparentWrapperIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "StatData",
        "NonInteractiveHeaders",
        "InteractiveHeaders",
        "MapInfo",
        "Sheet"
    };

    public static bool IsProtectedBackground(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (ProtectedBackgroundIds.Contains(element.Id) ||
            (!string.IsNullOrWhiteSpace(element.FieldName) && ProtectedBackgroundIds.Contains(element.FieldName)))
        {
            return true;
        }

    private static readonly HashSet<string> MenuVisualBackdropIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "Background",
        "TFCharacterImage",
        "BackgroundFooter",
        "FooterLine",
        "RankBorder"
    };

    /// <summary>
    /// Identifica fondos y elementos puramente visuales del menú principal (Fondo, Personaje de menú, Barra inferior, RankBorder)
    /// para que no roben clics ni tapen botones superpuestos al editar.
    /// </summary>
    private static readonly HashSet<string> ClassSelectionSceneBackdropIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "TFPlayerModel",
        "MenuBG",
        "ClassMenuBG"
    };

    /// <summary>
    /// Identifica fondos de escena o el modelo 3D de selección de clase que no deben cubrir
    /// ni robar clics a los botones de clase en el lienzo, pero siguen siendo seleccionables y ocultables.
    /// </summary>
    public static bool IsClassSelectionSceneBackdrop(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (element.IsNestedChild)
        {
            return false;
        }

    private static readonly HashSet<string> MenuVisualBackdropIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "Background",
        "TFCharacterImage",
        "BackgroundFooter",
        "FooterLine",
        "RankBorder"
    };

    /// <summary>
    /// Identifica fondos y elementos puramente visuales del menú principal (Fondo, Personaje de menú, Barra inferior, RankBorder)
    /// para que no roben clics ni tapen botones superpuestos al editar.
    /// </summary>
    private static readonly HashSet<string> ClassSelectionSceneBackdropIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "TFPlayerModel",
        "MenuBG",
        "ClassMenuBG"
    };

    /// <summary>
    /// Identifica fondos de escena o el modelo 3D de selección de clase que no deben cubrir
    /// ni robar clics a los botones de clase en el lienzo, pero siguen siendo seleccionables y ocultables.
    /// </summary>
    public static bool IsClassSelectionSceneBackdrop(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (element.IsNestedChild)
        {
            return false;
        }

        return ClassSelectionSceneBackdropIds.Contains(element.Id) ||
               (!string.IsNullOrWhiteSpace(element.FieldName) && ClassSelectionSceneBackdropIds.Contains(element.FieldName));
    }

    public static bool IsMenuVisualBackdrop(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        return MenuVisualBackdropIds.Contains(element.Id) ||
               (!string.IsNullOrWhiteSpace(element.FieldName) && MenuVisualBackdropIds.Contains(element.FieldName));
    }

    public static bool IsFullscreenTransparentWrapper(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        return FullscreenTransparentWrapperIds.Contains(element.Id) ||
               (!string.IsNullOrWhiteSpace(element.FieldName) && FullscreenTransparentWrapperIds.Contains(element.FieldName));
    }

    public static bool IsProtectedStructuralContainer(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        return element.IsRootScreenLocked ||
               element.IsHudLayoutContainer ||
               element.IsParentContainer ||
               IsFullscreenTransparentWrapper(element);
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

        if (IsFullscreenTransparentWrapper(element))
        {
            return -950;
        }

        if (IsBackgroundUtilityOverlay(element))
        {
            return -900;
        }

        if (IsProtectedBackground(element) ||
            IsMenuVisualBackdrop(element) ||
            IsClassSelectionSceneBackdrop(element) ||
            IsInventoryInternalPlaceholder(element))
        {
            return Math.Min(currentZPos, -10);
        }

        return currentZPos;
    }

    /// <summary>
    /// Evita que la lista de capas (<c>ListBox.ItemsSource</c>) limpie la selección activa a <see langword="null"/>
    /// mientras se reconstruye o cuando un subelemento hijo está seleccionado con su contenedor padre colapsado o filtrado.
    /// </summary>
    public static T? ResolveLayerSelectionUpdate<T>(
        T? currentSelection,
        T? incomingSelection,
        bool isRefreshingList) where T : class
    {
        if (isRefreshingList || incomingSelection is null)
        {
            return currentSelection;
        }

        return incomingSelection;
    }

    /// <summary>
    /// Oculta las etiquetas flotantes interiores de los elementos cuando existe una selección activa o un arrastre en curso,
    /// manteniendo visibles únicamente las siluetas/contornos de guía para evitar que textos como "M..." o "Armería" tapen íconos o alineaciones.
    /// </summary>
    public static bool ShouldShowInnerCanvasLabel(
        bool isSelected,
        bool hasAnySelection,
        bool isDragging,
        bool isAnnotatedMenuScreen,
        double canvasWidth,
        double canvasHeight,
        bool isFullscreenTransparentWrapper,
        bool isMenuVisualBackdrop,
        bool isParentContainer,
        int nestedChildrenCount)
    {
        if (isFullscreenTransparentWrapper || isMenuVisualBackdrop || isParentContainer || nestedChildrenCount > 0)
        {
            return false;
        }

        if (isSelected || hasAnySelection || isDragging)
        {
            return false;
        }

        return isAnnotatedMenuScreen && canvasWidth >= 24 && canvasHeight >= 14;
    }
}

