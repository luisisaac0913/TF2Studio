namespace TF2Studio.HUD.Screens;

public sealed record Tf2MenuActionOption(string DisplayName, string CommandValue);

/// <summary>
/// Catálogo en español de acciones reales de TF2 soportadas directamente por botones CExButton dentro de MainMenuOverride.res.
/// Verificado contra Templates/DefaultTF2 (mainmenuoverride.res, mainmenuplaylistentry.res, matchmakingplaylist.res)
/// y los binarios x64 de TF2 (client.dll CHudMainMenuOverride::OnCommand y GameUI.dll):
///  - "engine open_charinfo" y "engine open_store": ConCommands reales de client.dll (CharacterSetupButton / GeneralStoreButton).
///  - "OpenServerBrowser" y "OpenOptionsDialog": comandos directos de GameUI.dll.
///  - "engine gamemenucommand OpenCreateMultiplayerGameDialog": ConCommand gamemenucommand de GameUI.dll.
///  - "questlog": manejado en CHudMainMenuOverride::OnCommand (MainMenuOverride.res).
///  - "engine opentf2options", "engine disconnect", "engine quit": ConCommands reales del motor/cliente.
/// Nota: En TF2, "find_game", "play_casual", "play_competitive" y "open_casual" pertenecen únicamente a
/// CTFMatchmakingDashboard / CTFPlaylistPanel (matchmakingdashboard.res), no a MainMenuOverride ni a ConCommands.
/// </summary>
public static class Tf2MenuActionCatalog
{
    public const string InventoryCommand = "engine open_charinfo";
    public const string StoreCommand = "engine open_store";
    public const string ServerBrowserCommand = "OpenServerBrowser";
    public const string CreateServerCommand = "engine gamemenucommand OpenCreateMultiplayerGameDialog";
    public const string ContractsCommand = "questlog";
    public const string OptionsCommand = "OpenOptionsDialog";
    public const string AdvancedOptionsCommand = "engine opentf2options";
    public const string DisconnectCommand = "engine disconnect";
    public const string QuitCommand = "engine quit";

    public static IReadOnlyList<Tf2MenuActionOption> All { get; } =
    [
        new("Inventario", InventoryCommand),
        new("Tienda", StoreCommand),
        new("Servidores comunitarios", ServerBrowserCommand),
        new("Crear servidor local", CreateServerCommand),
        new("Contratos / Misiones", ContractsCommand),
        new("Opciones", OptionsCommand),
        new("Opciones avanzadas", AdvancedOptionsCommand),
        new("Desconectar", DisconnectCommand),
        new("Salir del juego", QuitCommand)
    ];

    // Comandos heredados o incompatibles con MainMenuOverride -> comando real equivalente soportado.
    private static readonly Dictionary<string, string> LegacyCommandMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["OpenMatchmakingLobby"] = ServerBrowserCommand,
        ["find_game"] = ServerBrowserCommand,
        ["OpenCharacterLoadoutDialog"] = InventoryCommand,
        ["OpenGeneralStoreDialog"] = StoreCommand,
        ["disconnect"] = DisconnectCommand,
        ["quit"] = QuitCommand
    };

    public static string? NormalizeCommand(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return command;
        }

        var trimmed = command.Trim();
        return LegacyCommandMap.TryGetValue(trimmed, out var real) ? real : trimmed;
    }

    public static Tf2MenuActionOption? FindByCommand(string? command)
    {
        var normalized = NormalizeCommand(command);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return null;
        }

        return All.FirstOrDefault(o => string.Equals(o.CommandValue, normalized, StringComparison.OrdinalIgnoreCase));
    }
}
