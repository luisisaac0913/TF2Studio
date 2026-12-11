using System.Text.RegularExpressions;
using TF2Studio.HUD.Models;

namespace TF2Studio.HUD.Screens;

/// <summary>
/// Mapea identificadores técnicos de controles TF2 a nombres amigables en español.
/// </summary>
public static partial class HudControlDisplayNames
{
    private static readonly Dictionary<string, string> KnownNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MainMenuOverride"] = "Menú principal",
        ["EventPromo"] = "Destacado",
        ["Background"] = "Fondo principal",
        ["BackgroundHeader"] = "Fondo superior",
        ["BackgroundFooter"] = "Fondo inferior",
        ["HeaderLine"] = "Línea superior",
        ["FooterLine"] = "Línea inferior",
        ["TopLine"] = "Línea superior",
        ["BGPanel"] = "Fondo superior",
        ["Gradient"] = "Degradado de fondo",
        ["MainBG"] = "Fondo del marcador",
        ["BlueTeamLabel"] = "Nombre equipo BLU",
        ["RedTeamLabel"] = "Nombre equipo RED",
        ["BlueTeamScore"] = "Puntuación BLU",
        ["RedTeamScore"] = "Puntuación RED",
        ["ServerLabel"] = "Nombre del servidor",
        ["MapName"] = "Nombre del mapa",
        ["LocalPlayerStatsPanel"] = "Panel de estadísticas locales",
        ["LocalPlayerDuelStatsPanel"] = "Panel de duelo local",
        ["TFLogoImage"] = "Logo de TF2",
        ["TFCharacterImage"] = "Personaje de menú",
        ["RankModelPanel"] = "Medalla de rango",
        ["RankPanel"] = "Panel de rango",
        ["RankBorder"] = "Marco de rango",
        ["CycleRankTypeButton"] = "Botón de perfil/ajustes",
        ["MedalButton"] = "Medalla",
        ["NameLabel"] = "Nombre de usuario",
        ["DescLine1"] = "Casual / Competitivo",
        ["DescLine2"] = "Nivel y rango",
        ["ProgressBarsContainer"] = "Barra de experiencia",
        ["XPBar"] = "Barra de experiencia",
        ["CurrentXPLabel"] = "Experiencia actual",
        ["NextLevelXPLabel"] = "Experiencia siguiente nivel",
        ["CyclingAd"] = "Artículo",
        ["FriendsContainer"] = "Amigos",
        ["SteamFriendsList"] = "Lista de amigos",
        ["MOTD_Panel"] = "Mensaje del día (MOTD)",
        ["Notifications_Panel"] = "Panel de notificaciones",
        ["SafeMode"] = "Modo seguro",
        ["Notifications_ShowButtonPanel"] = "Panel de notificaciones",
        ["Notifications_ShowButtonPanel_SB"] = "Botón de notificaciones",
        ["WatchStreamButton"] = "Ver transmisiones",
        ["QuestLogButton"] = "Contratos / Misiones",
        ["MOTD_ShowButtonPanel"] = "Noticias / MOTD",
        ["MOTD_ShowButtonPanel_SB"] = "Botón de noticias",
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
        ["BackButton"] = "Atrás",
        ["CheckoutButton"] = "Pagar",
        ["store_panel"] = "Panel de tienda",
        ["backpack_panel"] = "Contenedor interno (Mochila)",
        ["BackpackPanel"] = "Contenedor interno (Mochila)",
        ["class_loadout_panel"] = "Contenedor interno (Equipamiento)",
        ["ClassLoadoutPanel"] = "Contenedor interno (Equipamiento)",
        ["InspectionPanel"] = "Contenedor auxiliar",
        ["character_info"] = "Marco de inventario y estadísticas",
        ["CharInfoLoadoutSubPanel"] = "Contenedor raíz del menú de inventario",
        ["Sheet"] = "Pestañas Equipamiento y Estadísticas",
        ["ClassLabel"] = "Nombre de clase",
        ["CaratLabel"] = "Indicador de clase",
        ["TauntCaratLabel"] = "Indicador de burlas",
        ["TauntLabel"] = "Título de burlas",
        ["TauntHintLabel"] = "Indicación de burlas",
        ["classmodelpanel"] = "Modelo del personaje",
        ["TFPlayerModel"] = "Modelo 3D",
        ["ClassMenuBG"] = "Fondo de selección de clase",
        ["loadout_preset_panel"] = "Equipamientos (A, B, C, D)",
        ["LoadoutPresetPanel"] = "Equipamientos (A, B, C, D)",
        ["PassiveAttribsLabel"] = "Atributos pasivos",
        ["ItemOptionsPanel"] = "Opciones de cosmético",
        ["CharacterLoadoutButton"] = "Objetos equipados",
        ["TauntLoadoutButton"] = "Burlas",
        ["SelectLabel"] = "Instrucción",
        ["ItemsLabel"] = "Objetos de clase",
        ["LoadoutChangesLabel"] = "Aviso de cambios de equipamiento",
        ["NoSteamLabel"] = "Aviso sin Steam",
        ["NoGCLabel"] = "Aviso sin conexión",
        ["ShowExplanationsButton"] = "Botón de ayuda (?)",
        ["ShowBackpackButton"] = "Mochila",
        ["ShowBackpackLabel"] = "Título Mochila",
        ["ShowCraftingButton"] = "Fabricación",
        ["ShowCraftingLabel"] = "Título Fabricación",
        ["ShowArmoryButton"] = "Catálogo Mann Co.",
        ["ShowArmoryLabel"] = "Título Catálogo Mann Co.",
        ["ShowTradeButton"] = "Intercambio",
        ["ShowTradeLabel"] = "Título Intercambio",
        ["ShowPaintkitsButton"] = "Pinturas de guerra",
        ["ShowPaintkitsLabel"] = "Título Pinturas de guerra",
        ["scout"] = "Imagen de Scout",
        ["soldier"] = "Imagen de Soldier",
        ["pyro"] = "Imagen de Pyro",
        ["demoman"] = "Imagen de Demoman",
        ["heavyweapons"] = "Imagen de Heavy",
        ["engineer"] = "Imagen de Engineer",
        ["medic"] = "Imagen de Medic",
        ["sniper"] = "Imagen de Sniper",
        ["spy"] = "Imagen de Spy",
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
        ["BlueScoreBG"] = "Fondo cabecera BLU",
        ["RedScoreBG"] = "Fondo cabecera RED",
        ["BlueTeamImage"] = "Emblema equipo BLU",
        ["RedTeamImage"] = "Emblema equipo RED",
        ["BlueLeaderAvatar"] = "Avatar líder BLU",
        ["BlueLeaderAvatarBG"] = "Fondo avatar BLU",
        ["RedLeaderAvatar"] = "Avatar líder RED",
        ["RedLeaderAvatarBG"] = "Fondo avatar RED",
        ["MainBG"] = "Fondo del marcador",
        ["BlueTeamLabel"] = "Nombre equipo BLU",
        ["RedTeamLabel"] = "Nombre equipo RED",
        ["BlueTeamScore"] = "Puntuación equipo BLU",
        ["BlueTeamScoreDropshadow"] = "Sombra puntuación BLU",
        ["RedTeamScore"] = "Puntuación equipo RED",
        ["RedTeamScoreDropshadow"] = "Sombra puntuación RED",
        ["BlueTeamPlayerCount"] = "Conteo de jugadores BLU",
        ["RedTeamPlayerCount"] = "Conteo de jugadores RED",
        ["ServerLabel"] = "Nombre del servidor",
        ["ServerLabelNew"] = "Nombre del servidor",
        ["MapName"] = "Nombre del mapa",
        ["TimerBG"] = "Fondo reloj del mapa",
        ["ServerTimeLeftInsetBG"] = "Caja tiempo restante",
        ["ServerTimeLeftLabel"] = "Etiqueta tiempo restante",
        ["ServerTimeLeftValue"] = "Tiempo restante",
        ["ServerTimeLeft"] = "Tiempo restante (MvM)",
        ["VerticalLine"] = "Línea divisoria vertical",
        ["HorizontalLine"] = "Línea divisoria horizontal",
        ["Spectators"] = "Lista de espectadores",
        ["SpectatorsInQueue"] = "Espectadores en cola",
        ["ClassImage"] = "Retrato de clase (2D)",
        ["PlayerNameBG"] = "Caja nombre del jugador",
        ["PlayerNameLabel"] = "Nombre del jugador",
        ["PlayerScoreLabel"] = "Puntuación personal",
        ["LocalPlayerStatsPanel"] = "Panel de estadísticas locales",
        ["LocalPlayerDuelStatsPanel"] = "Panel de duelo local",

        // Retrato de clase en HUD (hudplayerclass.res)
        ["HudPlayerClass"] = "Contenedor retrato de clase",
        ["PlayerStatusClassImage"] = "Retrato de clase 2D",
        ["PlayerStatusSpyImage"] = "Ícono de disfraz (Spy)",
        ["PlayerStatusSpyOutlineImage"] = "Contorno de disfraz (Spy)",
        ["PlayerStatusClassImageBG"] = "Fondo retrato 2D",
        ["classmodelpanelBG"] = "Fondo modelo 3D",
        ["classmodelpanel"] = "Modelo 3D de clase",
        ["CarryingWeapon"] = "Aviso de arma portada",
        ["CarryingBackground"] = "Fondo arma portada",
        ["CarryingLabel"] = "Texto arma portada",
        ["CarryingLabelDropShadow"] = "Sombra arma portada",
        ["OwnerLabel"] = "Dueño del arma",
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
        ["NameFilterLabel"] = "Etiqueta de búsqueda",
        ["ShowBaseItemsCheckbox"] = "Mostrar objetos base",
        ["DragToNextPageButton"] = "Página siguiente",
        ["DragToPrevPageButton"] = "Página anterior",
        ["CancelApplyToolButton"] = "Cancelar herramienta",
        ["tool_icon"] = "Ícono de herramienta",
        ["SubButton"] = "Botón interno",
        ["PartySlot0"] = "Espacio de grupo 1",
        ["PartySlot1"] = "Espacio de grupo 2",
        ["PartySlot2"] = "Espacio de grupo 3",
        ["PartySlot3"] = "Espacio de grupo 4",
        ["PartySlot4"] = "Espacio de grupo 5",
        ["PartySlot5"] = "Espacio de grupo 6",
        ["OuterShadow"] = "Sombra exterior",
        ["MvMScoreboard"] = "Marcador MvM",
        ["mouseOverItemPanel"] = "Tooltip de artículo",
        ["ClassHighlightPanel"] = "Resaltado de clase",
        ["NotificationsPresentPanel"] = "Panel de notificaciones",
        ["armory_panel"] = "Contenedor interno (Armería)",
        ["ArmoryPanel"] = "Contenedor interno (Armería)",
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

        // Pantalla de carga y estadísticas (statsummary.res / statsummary_embedded.res)
        ["TFStatsSummary"] = "Panel raíz de carga y estadísticas",
        ["MainBackground"] = "Fondo del inventario",
        ["MapInfo"] = "Información del mapa",
        ["OnYourWayLabel"] = "Etiqueta en camino al mapa",
        ["MapLabel"] = "Nombre del mapa",
        ["MapType"] = "Modo / tipo de mapa",
        ["StatData"] = "Panel de estadísticas y mejores momentos",
        ["NonInteractiveHeaders"] = "Encabezados de estadísticas",
        ["InteractiveHeaders"] = "Selectores de estadísticas",
        ["BarChartLabelA"] = "Etiqueta de estadística 1",
        ["BarChartLabelB"] = "Etiqueta de estadística 2",
        ["BarChartComboA"] = "Selector de estadística 1",
        ["BarChartComboB"] = "Selector de estadística 2",
        ["ClassCombo"] = "Selector de clase",
        ["OverallRecordLabel"] = "Récords por clase",
        ["AveragesBG"] = "Tabla de estadísticas por clase",
        ["AveragesLabel"] = "Título (Tu informe)",
        ["RecordsBG"] = "Panel de mejores momentos",
        ["RecordsLabel1"] = "Mejores momentos",
        ["RecordsLabel"] = "Récords",
        ["RecordsSubBG1"] = "Estadísticas",
        ["TipImage"] = "Retrato",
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

    public static string GetFriendlyName(
        string? id,
        string? fieldName = null,
        string? controlName = null,
        string? labelText = null,
        string? image = null,
        string? command = null,
        HudElementKind? kind = null)
    {
        if (!string.IsNullOrWhiteSpace(id) && KnownNames.TryGetValue(id.Trim(), out var mapped))
        {
            return mapped;
        }

        if (!string.IsNullOrWhiteSpace(fieldName) && KnownNames.TryGetValue(fieldName.Trim(), out var mappedField))
        {
            return mappedField;
        }

        var raw = !string.IsNullOrWhiteSpace(fieldName) ? fieldName.Trim() : (id ?? string.Empty).Trim();
        if (TryMapDynamicPattern(raw, out var dynamicMapped))
        {
            return dynamicMapped;
        }

        return BuildNaturalFallbackName(raw, controlName, labelText, image, command, kind);
    }

    public static bool IsLikelyRawTechnicalIdentifier(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        if (trimmed.Contains('_', StringComparison.Ordinal) ||
            trimmed.StartsWith("TF2Studio", StringComparison.OrdinalIgnoreCase) ||
            trimmed.EndsWith("SB", StringComparison.Ordinal))
        {
            return true;
        }

        if (!trimmed.Contains(' ', StringComparison.Ordinal) &&
            RawTechnicalCamelCaseRegex().IsMatch(trimmed))
        {
            return true;
        }

        return false;
    }

    private static bool TryMapDynamicPattern(string raw, out string friendly)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            friendly = "Elemento";
            return false;
        }

        if (raw.StartsWith("Explanation", StringComparison.OrdinalIgnoreCase))
        {
            friendly = "Ventana explicativa";
            return true;
        }

        if (raw.StartsWith("MVMUpgrade", StringComparison.OrdinalIgnoreCase))
        {
            friendly = "Mejora MvM";
            return true;
        }

        if (raw.StartsWith("TF2Studio_", StringComparison.OrdinalIgnoreCase))
        {
            var lower = raw.ToLowerInvariant();
            if (lower.Contains("gif"))
            {
                friendly = "GIF animado personalizado";
                return true;
            }

            if (lower.Contains("imagen") || lower.Contains("img") || lower.Contains("png") || lower.Contains("vtf"))
            {
                friendly = "Imagen personalizada";
                return true;
            }

            if (lower.Contains("circle") || lower.Contains("circulo"))
            {
                friendly = "Círculo personalizado";
                return true;
            }

            if (lower.Contains("action") || lower.Contains("btn") || lower.Contains("boton"))
            {
                friendly = "Botón personalizado";
                return true;
            }

            if (lower.Contains("text") || lower.Contains("label") || lower.Contains("texto"))
            {
                friendly = "Texto personalizado";
                return true;
            }

            friendly = "Panel personalizado";
            return true;
        }

        var barBgMatch = ClassBarBgRegex().Match(raw);
        if (barBgMatch.Success)
        {
            friendly = $"Fondo de barra de clase {barBgMatch.Groups[1].Value} ({barBgMatch.Groups[2].Value.ToUpperInvariant()})";
            return true;
        }

        var barValueMatch = ClassBarLabelRegex().Match(raw);
        if (barValueMatch.Success)
        {
            friendly = $"Valor de clase {barValueMatch.Groups[1].Value} ({barValueMatch.Groups[2].Value.ToUpperInvariant()})";
            return true;
        }

        var barFillMatch = ClassBarFillRegex().Match(raw);
        if (barFillMatch.Success)
        {
            friendly = $"Barra de clase {barFillMatch.Groups[1].Value} ({barFillMatch.Groups[2].Value.ToUpperInvariant()})";
            return true;
        }

        var classRowMatch = StatClassRowLabelRegex().Match(raw);
        if (classRowMatch.Success)
        {
            friendly = $"Nombre de clase {classRowMatch.Groups[1].Value}";
            return true;
        }

        var recordMatch = OverallRecordRegex().Match(raw);
        if (recordMatch.Success)
        {
            var isVal = string.Equals(recordMatch.Groups[2].Value, "Value", StringComparison.OrdinalIgnoreCase);
            friendly = isVal
                ? $"Valor de estadística {recordMatch.Groups[1].Value}"
                : $"Estadística {recordMatch.Groups[1].Value}";
            return true;
        }

        var partySlotMatch = PartySlotRegex().Match(raw);
        if (partySlotMatch.Success && int.TryParse(partySlotMatch.Groups[1].Value, out var slotIdx))
        {
            friendly = $"Espacio de grupo {slotIdx + 1}";
            return true;
        }

        friendly = string.Empty;
        return false;
    }

    private static string BuildNaturalFallbackName(
        string raw,
        string? controlName,
        string? labelText,
        string? image,
        string? command,
        HudElementKind? kind)
    {
        var cleanLabel = ExtractCleanVisibleText(labelText);
        var lowerId = raw.ToLowerInvariant();
        var lowerCtrl = (controlName ?? string.Empty).ToLowerInvariant();

        if (!string.IsNullOrWhiteSpace(cleanLabel))
        {
            if (lowerCtrl.Contains("button") || lowerId.EndsWith("button", StringComparison.Ordinal) || kind == HudElementKind.ActionButton)
            {
                return $"Botón ({cleanLabel})";
            }

            if (lowerId.Contains("title") || lowerId.Contains("header"))
            {
                return $"Título ({cleanLabel})";
            }

            return cleanLabel;
        }

        if (lowerId.Contains("background") || lowerId.EndsWith("bg", StringComparison.Ordinal) || lowerId.Contains("shadow"))
        {
            return "Fondo";
        }

        if (lowerId.Contains("divider") || lowerId.Contains("line") || lowerId.Contains("separator"))
        {
            return "Línea divisoria";
        }

        if (lowerCtrl.Contains("combobox") || lowerId.Contains("combo"))
        {
            return "Selector";
        }

        if (lowerCtrl.Contains("checkbutton") || lowerId.Contains("checkbox") || lowerId.Contains("check"))
        {
            return "Casilla de opción";
        }

        if (lowerCtrl.Contains("textentry"))
        {
            return "Campo de texto";
        }

        if (lowerCtrl.Contains("modelpanel") || lowerId.Contains("model"))
        {
            return "Modelo 3D";
        }

        if (lowerCtrl.Contains("progressbar") || lowerId.Contains("progress") || lowerId.Contains("meter"))
        {
            return "Barra de progreso";
        }

        if (lowerCtrl.Contains("button") || lowerId.EndsWith("button", StringComparison.Ordinal) || !string.IsNullOrWhiteSpace(command) || kind == HudElementKind.ActionButton)
        {
            return !string.IsNullOrWhiteSpace(image) ? "Botón con imagen" : "Botón";
        }

        if (lowerCtrl.Contains("image") || !string.IsNullOrWhiteSpace(image) || kind is HudElementKind.Image or HudElementKind.Gif)
        {
            return lowerId.Contains("icon") || lowerId.Contains("glyph") ? "Ícono" : "Imagen";
        }

        if (lowerCtrl.Contains("label") || lowerId.Contains("title"))
        {
            return lowerId.Contains("title") || lowerId.Contains("header") ? "Título" : "Etiqueta de texto";
        }

        if (kind == HudElementKind.Circle)
        {
            return "Círculo";
        }

        if (kind == HudElementKind.Text)
        {
            return "Etiqueta de texto";
        }

        return lowerId.Contains("container") ? "Contenedor" : "Panel";
    }

    private static string? ExtractCleanVisibleText(string? labelText)
    {
        if (string.IsNullOrWhiteSpace(labelText))
        {
            return null;
        }

        var trimmed = labelText.Trim().Replace("&", string.Empty, StringComparison.Ordinal).Trim();
        if (trimmed.Length == 0 ||
            trimmed.StartsWith('#') ||
            trimmed.StartsWith('%') ||
            IsLikelyRawTechnicalIdentifier(trimmed))
        {
            return null;
        }

        return trimmed.Length > 34 ? trimmed[..34].TrimEnd() + "…" : trimmed;
    }

    [GeneratedRegex(@"^[a-z0-9]+[A-Z][A-Za-z0-9]*$|^[A-Z][a-z]+[A-Z][A-Za-z0-9]*$")]
    private static partial Regex RawTechnicalCamelCaseRegex();

    [GeneratedRegex(@"^ClassBarBG(\d+)([AB])$", RegexOptions.IgnoreCase)]
    private static partial Regex ClassBarBgRegex();

    [GeneratedRegex(@"^ClassBarLabel(\d+)([AB])$", RegexOptions.IgnoreCase)]
    private static partial Regex ClassBarLabelRegex();

    [GeneratedRegex(@"^ClassBar(\d+)([AB])$", RegexOptions.IgnoreCase)]
    private static partial Regex ClassBarFillRegex();

    [GeneratedRegex(@"^ClassLabel(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex StatClassRowLabelRegex();

    [GeneratedRegex(@"^OverallRecord(\d+)(Label|Value)$", RegexOptions.IgnoreCase)]
    private static partial Regex OverallRecordRegex();

    [GeneratedRegex(@"^PartySlot(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex PartySlotRegex();
}

