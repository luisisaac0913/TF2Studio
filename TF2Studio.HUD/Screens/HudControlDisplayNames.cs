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
        ["HudChatHistory"] = "Historial de mensajes del chat",

        // Menús de clase (Engineer / Spy)
        ["HudMenuEngyBuild"] = "Menú de construcción",
        ["HudMenuEngyDestroy"] = "Menú de demolición",
        ["HudMenuSpyDisguise"] = "Menú de disfraz",
        ["Divider"] = "Separador",
        ["BuildIcon"] = "Ícono de construcción",
        ["BuildIconShadow"] = "Sombra ícono de construcción",
        ["DestroyIcon"] = "Ícono de demolición",
        ["SpyIcon"] = "Ícono de Spy",
        ["TitleLabel"] = "Título del menú",
        ["TitleLabelDropshadow"] = "Sombra del título",
        ["CancelLabel"] = "Aviso cancelar",
        ["ToggleLabel"] = "Aviso cambiar equipo",
        ["active_item_1"] = "Tarjeta activa 1 (Centinela)",
        ["active_item_2"] = "Tarjeta activa 2 (Dispensador)",
        ["active_item_3"] = "Tarjeta activa 3 (Entrada Teleporter)",
        ["active_item_4"] = "Tarjeta activa 4 (Salida Teleporter)",
        ["already_built_item_1"] = "Ya construido 1 (Centinela)",
        ["already_built_item_2"] = "Ya construido 2 (Dispensador)",
        ["already_built_item_3"] = "Ya construido 3 (Entrada Teleporter)",
        ["already_built_item_4"] = "Ya construido 4 (Salida Teleporter)",
        ["cant_afford_item_1"] = "Sin metal 1 (Centinela)",
        ["cant_afford_item_2"] = "Sin metal 2 (Dispensador)",
        ["cant_afford_item_3"] = "Sin metal 3 (Entrada Teleporter)",
        ["cant_afford_item_4"] = "Sin metal 4 (Salida Teleporter)",
        ["inactive_item_1"] = "Inactivo 1 (Centinela)",
        ["inactive_item_2"] = "Inactivo 2 (Dispensador)",
        ["inactive_item_3"] = "Inactivo 3 (Entrada Teleporter)",
        ["inactive_item_4"] = "Inactivo 4 (Salida Teleporter)",
        ["unavailable_item_1"] = "No disponible 1 (Centinela)",
        ["unavailable_item_2"] = "No disponible 2 (Dispensador)",
        ["unavailable_item_3"] = "No disponible 3 (Entrada Teleporter)",
        ["unavailable_item_4"] = "No disponible 4 (Salida Teleporter)",
        ["class_item_red_1"] = "Disfraz RED 1 (Scout)",
        ["class_item_red_2"] = "Disfraz RED 2 (Soldier)",
        ["class_item_red_3"] = "Disfraz RED 3 (Pyro)",
        ["class_item_red_4"] = "Disfraz RED 4 (Demoman)",
        ["class_item_red_5"] = "Disfraz RED 5 (Heavy)",
        ["class_item_red_6"] = "Disfraz RED 6 (Engineer)",
        ["class_item_red_7"] = "Disfraz RED 7 (Medic)",
        ["class_item_red_8"] = "Disfraz RED 8 (Sniper)",
        ["class_item_red_9"] = "Disfraz RED 9 (Spy)",
        ["class_item_blue_1"] = "Disfraz BLU 1 (Scout)",
        ["class_item_blue_2"] = "Disfraz BLU 2 (Soldier)",
        ["class_item_blue_3"] = "Disfraz BLU 3 (Pyro)",
        ["class_item_blue_4"] = "Disfraz BLU 4 (Demoman)",
        ["class_item_blue_5"] = "Disfraz BLU 5 (Heavy)",
        ["class_item_blue_6"] = "Disfraz BLU 6 (Engineer)",
        ["class_item_blue_7"] = "Disfraz BLU 7 (Medic)",
        ["class_item_blue_8"] = "Disfraz BLU 8 (Sniper)",
        ["class_item_blue_9"] = "Disfraz BLU 9 (Spy)",
        ["NumberBg1"] = "Fondo tecla 1",
        ["NumberBg2"] = "Fondo tecla 2",
        ["NumberBg3"] = "Fondo tecla 3",
        ["NumberLabel1"] = "Número tecla 1",
        ["NumberLabel2"] = "Número tecla 2",
        ["NumberLabel3"] = "Número tecla 3",

        // Objetivos de mapa: KOTH y Payload
        ["HudKothTimeStatus"] = "Contenedor reloj KOTH",
        ["BlueTimer"] = "Cronómetro equipo BLU",
        ["RedTimer"] = "Cronómetro equipo RED",
        ["ActiveTimerBG"] = "Fondo de reloj activo",
        ["ObjectiveStatusEscort"] = "Contenedor carreta (Payload)",
        ["LevelBar"] = "Vía / barra de recorrido",
        ["ProgressBar"] = "Barra de progreso del carrito",
        ["HomeCPIcon"] = "Ícono de inicio de carreta",
        ["SimpleControlPointTemplate"] = "Punto de control intermedio",
        ["EscortItemPanel"] = "Carrito e indicadores",

        // Vista de espectador (spectator.res)
        ["Spectator"] = "Panel raíz de espectador",
        ["topbar"] = "Barra superior de espectador",
        ["BottomBar"] = "Barra inferior de espectador",
        ["bottombarblank"] = "Fondo barra inferior",
        ["ReinforcementsLabel"] = "Tiempo de reaparición",
        ["BuyBackLabel"] = "Aviso de recompra (MvM)",
        ["ClassOrTeamLabel"] = "Aviso cambio de equipo",
        ["SwitchCamModeKeyLabel"] = "Tecla cambiar cámara",
        ["SwitchCamModeLabel"] = "Texto cambiar cámara",
        ["CycleTargetFwdKeyLabel"] = "Tecla siguiente jugador",
        ["CycleTargetFwdLabel"] = "Texto siguiente jugador",
        ["CycleTargetRevKeyLabel"] = "Tecla jugador anterior",
        ["CycleTargetRevLabel"] = "Texto jugador anterior",
        ["spectator_extras"] = "Extras de espectador",

        // Mann vs. Machine (hudmannvsmachinestatus.res)
        ["HudMannVsMachineStatus"] = "Contenedor Mann vs. Machine",
        ["WaveStatusPanel"] = "Panel de oleada y robots",
        ["WaveCompleteSummaryPanel"] = "Resumen de oleada completada",
        ["BossStatusPanel"] = "Estado de jefe / tanque MvM",
        ["InWorldCurrencyPanel"] = "Créditos / dinero recogido",
        ["WarningSwoop"] = "Alerta visual de peligro MvM",
        ["UpgradeLevelContainer"] = "Mejoras de portador de bomba",
        ["UpgradeProgressTrack"] = "Progreso de portador de bomba",
        ["UpgradeLevel1"] = "Mejora bomba nivel 1",
        ["UpgradeLevel2"] = "Mejora bomba nivel 2",
        ["UpgradeLevel3"] = "Mejora bomba nivel 3",
        ["UpgradeLevelBoss"] = "Mejora bomba jefe",
        ["VictorySplash"] = "Banner de victoria MvM",
        ["VictoryPanelContainer"] = "Panel de victoria MvM",
        ["WaveLossPanel"] = "Panel de derrota MvM",
        ["ServerChangeMessage"] = "Aviso de cambio de servidor",
        ["ServerChangeLabel"] = "Texto cambio de servidor"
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

