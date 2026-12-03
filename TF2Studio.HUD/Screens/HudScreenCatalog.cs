namespace TF2Studio.HUD.Screens;

public sealed record HudScreenDefinition(
    string Id,
    string Category,
    string DisplayName,
    string RelativePath);

/// <summary>
/// Catálogo amigable en español de las pantallas editables del HUD mapeadas a archivos .res reales de TF2.
/// </summary>
public static class HudScreenCatalog
{
    public const string MenuCategory = "Menú";
    public const string InGameCategory = "En partida";

    public static IReadOnlyList<HudScreenDefinition> All { get; } =
    [
        // Menú
        new("inventory", MenuCategory, "Inventario", "resource/ui/econ/backpackpanel.res"),
        new("store", MenuCategory, "Tienda", "resource/ui/econ/store/v2/storepanel.res"),
        new("mode_selector", MenuCategory, "Selector de modo", "resource/ui/matchmakingdashboard.res"),
        new("class_select", MenuCategory, "Clase", "resource/ui/classselection.res"),
        new("loadout", MenuCategory, "Equipamiento", "resource/ui/classloadoutpanel.res"),
        new("main_menu", MenuCategory, "Menú principal", "resource/ui/mainmenuoverride.res"),

        // En partida
        new("health", InGameCategory, "Salud", "resource/ui/hudplayerhealth.res"),
        new("ammo", InGameCategory, "Munición", "resource/ui/hudammoweapons.res"),
        new("scoreboard", InGameCategory, "Marcador", "resource/ui/scoreboard.res"),
        new("match_timer", InGameCategory, "Tiempo de partida", "resource/ui/hudobjectivetimepanel.res"),
        new("medic_charge", InGameCategory, "Carga Medic", "resource/ui/hudmediccharge.res")
    ];

    public static HudScreenDefinition? FindById(string id) =>
        All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
}

