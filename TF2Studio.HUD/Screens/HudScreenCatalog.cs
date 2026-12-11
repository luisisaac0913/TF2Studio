namespace TF2Studio.HUD.Screens;

public sealed record HudScreenDefinition(
    string Id,
    string Category,
    string DisplayName,
    string RelativePath,
    string? TargetBlockName = null);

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
        new("inventory_menu", MenuCategory, "Menú de Inventario", "resource/ui/charinfoloadoutsubpanel.res"),
        new("charinfo_frame", MenuCategory, "Marco Inventario y Estadísticas", "resource/ui/charinfopanel.res"),
        new("store", MenuCategory, "Tienda", "resource/ui/econ/store/v2/storepanel.res"),
        new("mode_selector", MenuCategory, "Selector de modo", "resource/ui/matchmakingdashboard.res"),
        new("class_select", MenuCategory, "Clase", "resource/ui/classselection.res"),
        new("team_menu", MenuCategory, "Selector de equipo", "resource/ui/teammenu.res"),
        new("loadout", MenuCategory, "Equipamiento", "resource/ui/classloadoutpanel.res"),
        new("main_menu", MenuCategory, "Menú principal", "resource/ui/mainmenuoverride.res"),
        new("loading_stats", MenuCategory, "Pantalla de carga y estadísticas", "resource/ui/statsummary.res"),
        new("stats_menu", MenuCategory, "Estadísticas (Perfil)", "resource/ui/statsummary_embedded.res"),
        new("loading_dialog", MenuCategory, "Barra de carga", "resource/loadingdialog.res"),

        // En partida
        new("health", InGameCategory, "Salud", "resource/ui/hudplayerhealth.res"),
        new("player_class", InGameCategory, "Retrato de clase", "resource/ui/hudplayerclass.res"),
        new("ammo", InGameCategory, "Munición", "resource/ui/hudammoweapons.res"),
        new("player_class", InGameCategory, "Retrato de clase", "resource/ui/hudplayerclass.res"),
        new("scoreboard", InGameCategory, "Marcador", "resource/ui/scoreboard.res"),
        new("match_timer", InGameCategory, "Tiempo de partida", "resource/ui/hudobjectivetimepanel.res"),
        new("medic_charge", InGameCategory, "Carga Medic", "resource/ui/hudmediccharge.res"),
        new("damage_numbers", InGameCategory, "Números de daño", "resource/ui/huddamageaccount.res"),
        new("item_effect_meter", InGameCategory, "Medidor de ítem / clase", "resource/ui/huditemeffectmeter.res"),
        new("engy_build", InGameCategory, "Construir (Engineer)", "resource/ui/build_menu/hudmenuengybuild.res"),
        new("engy_destroy", InGameCategory, "Destruir (Engineer)", "resource/ui/destroy_menu/hudmenuengydestroy.res"),
        new("spy_disguise", InGameCategory, "Disfraz (Spy)", "resource/ui/disguise_menu/hudmenuspydisguise.res"),
        new("koth_timer", InGameCategory, "Cronómetro KOTH", "resource/ui/hudobjectivekothtimepanel.res"),
        new("payload_cart", InGameCategory, "Carreta (Payload)", "resource/ui/objectivestatusescort.res"),
        new("mvm_status", InGameCategory, "Mann vs. Machine (MvM)", "resource/ui/hudmannvsmachinestatus.res"),
        new("target_id", InGameCategory, "Target ID (Al apuntar)", "resource/ui/targetid.res"),
        new("killfeed", InGameCategory, "Killfeed (Registro de bajas)", "scripts/hudlayout.res", TargetBlockName: "HudDeathNotice"),
        new("in_game_chat", InGameCategory, "Chat en partida", "resource/ui/basechat.res"),
        new("freeze_panel", InGameCategory, "Panel de muerte", "resource/ui/freezepanel_basic.res"),
        new("spectator", InGameCategory, "Vista de espectador", "resource/ui/spectator.res"),
        new("spectator_health", InGameCategory, "Salud de espectador", "resource/ui/spectatorguihealth.res")
    ];

    public static HudScreenDefinition? FindById(string id) =>
        All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
}

