namespace TF2Studio.HUD.Screens;

/// <summary>
/// Mapea identificadores técnicos de controles TF2 a nombres amigables en español.
/// </summary>
public static class HudControlDisplayNames
{
    private static readonly Dictionary<string, string> KnownNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MainMenuOverride"] = "Menú principal",
        ["EventPromo"] = "Destacado",
        ["Background"] = "Fondo principal",
        ["BackgroundHeader"] = "Cabecera de fondo",
        ["BackgroundFooter"] = "Pie de página",
        ["FooterLine"] = "Línea inferior",
        ["TFLogoImage"] = "Logo de TF2",
        ["TFCharacterImage"] = "Personaje de menú",
        ["RankModelPanel"] = "Medalla de rango",
        ["RankPanel"] = "Panel de rango",
        ["FriendsContainer"] = "Lista de amigos",
        ["Notifications_ShowButtonPanel"] = "Botón de notificaciones",
        ["WatchStreamButton"] = "Ver transmisiones",
        ["QuestLogButton"] = "Contratos / Misiones",
        ["MOTD_ShowButtonPanel"] = "Noticias / MOTD",
        ["CharacterSetupButton"] = "Equipamiento",
        ["GeneralStoreButton"] = "Tienda",
        ["SettingsButton"] = "Opciones",
        ["TF2SettingsButton"] = "Opciones avanzadas",
        ["NewUserForumsButton"] = "Foro de ayuda",
        ["AchievementsButton"] = "Logros",
        ["CommentaryButton"] = "Comentarios",
        ["CoachPlayersButton"] = "Entrenador",
        ["WorkshopButton"] = "Workshop",
        ["ReplayButton"] = "Repeticiones",
        ["ReportBugButton"] = "Reportar error",
        ["QuitButton"] = "Salir",
        ["CloseButton"] = "Cerrar",
        ["CheckoutButton"] = "Pagar",
        ["store_panel"] = "Panel de tienda",
        ["backpack_panel"] = "Panel de mochila",
        ["class_loadout_panel"] = "Panel de equipamiento",
        ["HudPlayerHealth"] = "Panel de salud",
        ["HudWeaponAmmo"] = "Contenedor de munición",
        ["HudMedicCharge"] = "Contenedor de carga Medic",
        ["PlayerStatusHealthImage"] = "Cruz de salud",
        ["PlayerStatusHealthImageBG"] = "Fondo de salud",
        ["PlayerStatusHealthValue"] = "Número de salud",
        ["HudWeaponAmmoBG"] = "Fondo de munición",
        ["AmmoInClip"] = "Munición cargador",
        ["AmmoInReserve"] = "Munición reserva",
        ["AmmoNoClip"] = "Munición sin cargador",
        ["TimePanelBG"] = "Fondo de tiempo",
        ["TimePanelProgressBar"] = "Barra de tiempo",
        ["WaitingForPlayersLabel"] = "Esperando jugadores",
        ["OvertimeLabel"] = "Tiempo extra",
        ["SuddenDeathLabel"] = "Muerte súbita",
        ["ServerTimeLimitLabel"] = "Límite de tiempo",
        ["scores"] = "Tabla de puntuaciones",
        ["BluePlayerList"] = "Lista equipo BLU",
        ["RedPlayerList"] = "Lista equipo RED",
        ["ChargeMeter"] = "Barra de ÜberCarga",
        ["ChargeLabel"] = "Porcentaje ÜberCarga",
        ["CancelButton"] = "Cancelar",
        ["EditLoadoutButton"] = "Modificar equipamiento",
        ["ResetButton"] = "Reiniciar clase",
        ["ClassMenuSelect"] = "Título de selección",
        ["SubImage"] = "Ícono",
        ["TopBar"] = "Barra superior",
        ["MMDashboard"] = "Cabecera del tablero",
        ["ToggleChatButton"] = "Chat de grupo",
        ["QueueContainer"] = "Cola de partida",
        ["JoinPartyLobbyContainer"] = "Unirse a grupo",
        ["FindAGameButton"] = "Buscar partida",
        ["ResumeButton"] = "Reanudar partida",
        ["DisconnectButton"] = "Desconectar",
        ["ShowRarityComboBox"] = "Rareza",
        ["SortByComboBox"] = "Ordenar por",
        ["NameFilterTextEntry"] = "Buscar artículo...",
        ["MvMScoreboard"] = "Marcador MvM",
        ["mouseOverItemPanel"] = "Tooltip de artículo",
        ["ClassHighlightPanel"] = "Resaltado de clase",
        ["NotificationsPresentPanel"] = "Panel de notificaciones",
        ["armory_panel"] = "Armería",
        ["TooltipPanel"] = "Panel de ayuda",
        ["RankTooltipPanel"] = "Ayuda de rango",
        ["CDamageAccountPanel"] = "Números de daño",
        ["HudItemEffectMeter"] = "Contenedor medidor de ítem",
        ["ItemEffectMeterBG"] = "Fondo medidor de ítem",
        ["ItemEffectMeterLabel"] = "Etiqueta medidor de ítem",
        ["ItemEffectMeter"] = "Barra de progreso del ítem",
        ["CMainTargetID"] = "Contenedor Target ID",
        ["TargetIDBG"] = "Fondo Target ID",
        ["TargetIDBG_Spec_Blue"] = "Fondo Target ID (Espectador BLU)",
        ["TargetIDBG_Spec_Red"] = "Fondo Target ID (Espectador RED)",
        ["TargetNameLabel"] = "Nombre del objetivo",
        ["TargetDataLabel"] = "Datos del objetivo",
        ["SpectatorGUIHealth"] = "Salud en Target ID",
        ["AmmoIcon"] = "Ícono de munición",
        ["KillStreakIcon"] = "Ícono de racha",
        ["MoveableSubPanel"] = "Aviso de edificio transportable",
        ["AvatarImage"] = "Avatar del jugador",
        ["HudDeathNotice"] = "Killfeed (Registro de bajas)",
        ["FreezePanel"] = "Panel raíz de muerte",
        ["FreezePanelBase"] = "Contenedor panel de muerte",
        ["FreezePanelBG"] = "Fondo panel de muerte",
        ["FreezeLabel"] = "Etiqueta asesino",
        ["FreezePanelHealth"] = "Salud del asesino",
        ["FreezeLabelKiller"] = "Nombre del asesino",
        ["NemesisSubPanel"] = "Panel de némesis",
        ["ScreenshotPanel"] = "Aviso de captura de pantalla",
        ["itempanel"] = "Tarjeta de arma del asesino",
        ["BuildingStatusHealthImageBG"] = "Fondo salud de edificio",
        ["PlayerStatusHealthBonusImage"] = "Sobrecuración (Overheal)",
        ["PlayerStatusPlayerLevel"] = "Nivel de jugador / edificio",

        // Pantalla de carga y estadísticas (statsummary.res)
        ["TFStatsSummary"] = "Panel raíz de carga y estadísticas",
        ["MainBackground"] = "Fondo principal de carga",
        ["MapInfo"] = "Información del mapa",
        ["OnYourWayLabel"] = "Etiqueta en camino al mapa",
        ["MapLabel"] = "Nombre del mapa",
        ["MapType"] = "Modo / tipo de mapa",
        ["StatData"] = "Panel de estadísticas y mejores momentos",
        ["TipImage"] = "Ícono de consejo",
        ["TipText"] = "Consejo de clase",
        ["NextTipButton"] = "Siguiente consejo",
        ["ResetStatsButton"] = "Reiniciar estadísticas",

        // Barra de carga (loadingdialog.res)
        ["LoadingDialog"] = "Ventana de carga",
        ["InfoLabel"] = "Estado de conexión / carga",
        ["progress"] = "Barra de progreso",
        ["Divider1"] = "Separador de barra de carga",
        ["Label1"] = "Aviso de servidor",
        ["BannerAd"] = "Banner del servidor",

        // Selector de equipo (teammenu.res)
        ["team"] = "Panel raíz de equipo",
        ["teambutton0"] = "Botón equipo BLU",
        ["teambutton1"] = "Botón equipo RED",
        ["teambutton2"] = "Botón equipo aleatorio",
        ["teambutton3"] = "Botón espectador",
        ["TeamMenuSelect"] = "Título de selección de equipo",
        ["TeamMenuAuto"] = "Etiqueta equipo aleatorio",
        ["TeamMenuSpectate"] = "Etiqueta espectador",
        ["BlueCount"] = "Jugadores en BLU",
        ["RedCount"] = "Jugadores en RED",
        ["bluedoor"] = "Puerta equipo BLU",
        ["reddoor"] = "Puerta equipo RED",
        ["autodoor"] = "Puerta aleatoria",
        ["spectate"] = "Vista de espectador",
        ["MenuBG"] = "Fondo del menú",
        ["ShadedBar"] = "Barra sombreada inferior",

        // Chat en partida (basechat.res)
        ["HudChat"] = "Contenedor del chat",
        ["ChatInputLine"] = "Línea de entrada del chat",
        ["ChatFiltersButton"] = "Botón filtros de chat",
        ["HudChatHistory"] = "Historial de mensajes del chat"
    };

    public static string GetFriendlyName(string? id, string? fieldName = null)
    {
        if (!string.IsNullOrWhiteSpace(id) && KnownNames.TryGetValue(id.Trim(), out var mapped))
        {
            return mapped;
        }

        if (!string.IsNullOrWhiteSpace(fieldName) && KnownNames.TryGetValue(fieldName.Trim(), out var mappedField))
        {
            return mappedField;
        }

        var raw = !string.IsNullOrWhiteSpace(fieldName) ? fieldName.Trim() : (id ?? "Elemento").Trim();
        if (raw.StartsWith("Explanation", StringComparison.OrdinalIgnoreCase))
        {
            return $"Explicación ({FormatTechnicalName(raw["Explanation".Length..])})".Trim();
        }

        if (raw.StartsWith("MVMUpgrade", StringComparison.OrdinalIgnoreCase))
        {
            return $"Mejora MvM ({FormatTechnicalName(raw["MVMUpgrade".Length..])})".Trim();
        }

        return FormatTechnicalName(raw);
    }

    private static string FormatTechnicalName(string raw)
    {
        if (raw.StartsWith("TF2Studio_", StringComparison.OrdinalIgnoreCase))
        {
            raw = raw["TF2Studio_".Length..];
        }

        return raw.Replace('_', ' ');
    }
}

