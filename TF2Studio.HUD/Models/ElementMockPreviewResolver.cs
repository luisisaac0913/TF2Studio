namespace TF2Studio.HUD.Models;

public enum ElementMockPreviewKind
{
    None = 0,
    FriendsContainer = 1,
    Backpack = 2,
    Store = 3,
    Health = 4,
    Ammo = 5,
    Scoreboard = 6,
    MenuCard = 7
}

/// <summary>
/// Determina si un control nativo de TF2 dispone de una vista simulada representativa para "Editar en detalle".
/// </summary>
public static class ElementMockPreviewResolver
{
    public static ElementMockPreviewKind Resolve(string? elementId, string? controlName = null)
    {
        if (string.IsNullOrWhiteSpace(elementId))
        {
            return ElementMockPreviewKind.None;
        }

        var id = elementId.Trim();

        if (id.Contains("FriendsContainer", StringComparison.OrdinalIgnoreCase))
        {
            return ElementMockPreviewKind.FriendsContainer;
        }

        if (id.Contains("backpack", StringComparison.OrdinalIgnoreCase) &&
            !id.Contains("button", StringComparison.OrdinalIgnoreCase))
        {
            return ElementMockPreviewKind.Backpack;
        }

        if (id.Contains("store", StringComparison.OrdinalIgnoreCase) &&
            !id.Contains("button", StringComparison.OrdinalIgnoreCase))
        {
            return ElementMockPreviewKind.Store;
        }

        if (id.Equals("HudPlayerHealth", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("PlayerStatusHealthValue", StringComparison.OrdinalIgnoreCase) ||
            id.StartsWith("PlayerStatusHealthImage", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("PlayerStatusHealthBonusImage", StringComparison.OrdinalIgnoreCase))
        {
            return ElementMockPreviewKind.Health;
        }

        if (id.Equals("HudAmmoWeapons", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("AmmoInClip", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("AmmoInReserve", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("AmmoNoClip", StringComparison.OrdinalIgnoreCase))
        {
            return ElementMockPreviewKind.Ammo;
        }

        if (id.Equals("scores", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("BluePlayerList", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("RedPlayerList", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("LocalPlayerStatsPanel", StringComparison.OrdinalIgnoreCase))
        {
            return ElementMockPreviewKind.Scoreboard;
        }

        if (id.Equals("EventPromo", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("RankBorder", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("TooltipPanel", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("MOTD_ShowButtonPanel", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("QuestLogButton", StringComparison.OrdinalIgnoreCase) ||
            id.Equals("RankPanel", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(controlName, "CEventPromo", StringComparison.OrdinalIgnoreCase))
        {
            return ElementMockPreviewKind.MenuCard;
        }

        return ElementMockPreviewKind.None;
    }
}

