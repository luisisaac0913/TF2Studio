using System.Text;
using System.Text.RegularExpressions;

namespace TF2Studio.HUD.Localization;

/// <summary>
/// Lee y cachea diccionarios de localización de TF2 (tf_spanish.txt con respaldo en tf_english.txt)
/// codificados en UTF-16 LE para traducir tokens #TF_..., #Store_..., #MMenu_... en la vista previa.
/// </summary>
public sealed partial class Tf2LocalizationService
{
    private static readonly Dictionary<string, string> PreviewRuntimeVariables = new(StringComparer.OrdinalIgnoreCase)
    {
        ["HEALTH"] = "125",
        ["MAXHEALTH"] = "125",
        ["AMMO"] = "6",
        ["AMMOINRESERVE"] = "32",
        ["METAL"] = "200",
        ["CHARGE"] = "100%",
        ["LOADOUTCLASS"] = "SCOUT",
        ["blueteamplayercount"] = "12",
        ["redteamplayercount"] = "12",
        ["blueteamscore"] = "2",
        ["redteamscore"] = "1",
        ["blueteamname"] = "BLU",
        ["redteamname"] = "RED",
        ["playername"] = "Jugador",
        ["server"] = "Servidor TF2",
        ["mapname"] = "cp_badwater",
        ["servertime"] = "14:25",
        ["servertimeleft"] = "14:25",
        ["playerscore"] = "58",
        ["score"] = "42",
        ["kills"] = "24",
        ["deaths"] = "7",
        ["assists"] = "11",
        ["destruction"] = "3",
        ["captures"] = "4",
        ["defenses"] = "2",
        ["dominations"] = "2",
        ["Revenge"] = "1",
        ["healing"] = "3450",
        ["invulns"] = "3",
        ["teleports"] = "6",
        ["headshots"] = "5",
        ["backstabs"] = "2",
        ["bonus"] = "3",
        ["support"] = "1200",
        ["damage"] = "4820",
        ["carrying"] = "Escopeta Australium",
        ["numScout"] = "1",
        ["numSoldier"] = "1",
        ["numPyro"] = "1",
        ["numDemoman"] = "1",
        ["numHeavy"] = "1",
        ["numEngineer"] = "1",
        ["numMedic"] = "1",
        ["numSniper"] = "1",
        ["numSpy"] = "1",
        ["waitingtoplay"] = "0",
        ["spectators"] = "0",
        ["EXPLANATIONNUMBER"] = "1",
        ["attriblist"] = "+15% vel. movimiento",
        ["taunt"] = "G",
        ["targetname"] = "Jugador Objetivo",
        ["targetdata"] = "125 / 125",
        ["killername"] = "Jugador Enemigo",
        ["nemesisname"] = "Némesis",
        ["nemesisadvice"] = "Te ha dominado",
        ["movekey"] = "Mouse2",
        ["text"] = "Pulsa F5 para capturar",
        ["maplabel"] = "2FORT",
        ["maptype"] = "CAPTURA LA BANDERA",
        ["gametype"] = "CAPTURA LA BANDERA",
        ["tip"] = "Consejo de clase...",
        ["tiptext"] = "Consejo de clase...",
        ["chat"] = "[Equipo] Medic: ¡Listo!",
        ["title"] = "2FORT",
        ["bluecount"] = "6",
        ["redcount"] = "6",
        ["authors"] = "Equipo TF2",
        ["recede"] = "12",
        ["servermessage"] = "Cambiando de misión...",
        ["class1"] = "Scout",
        ["class2"] = "Soldier",
        ["class3"] = "Pyro",
        ["class4"] = "Demoman",
        ["class5"] = "Heavy",
        ["class6"] = "Engineer",
        ["class7"] = "Medic",
        ["class8"] = "Sniper",
        ["class9"] = "Spy",
        ["classbarlabel1A"] = "12",
        ["classbarlabel1B"] = "2.4h",
        ["classrecord1label"] = "Más puntos",
        ["classrecord1value"] = "24",
        ["name"] = "ISSAC",
        ["desc1"] = "CASUAL",
        ["desc2"] = "NIVEL: 132 RANGO: 3",
        ["current_xp"] = "124889 exp",
        ["next_level_xp"] = "126500 exp"
    };

    private static readonly Dictionary<string, string> FallbackLocalizationTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        ["game_respawntime_in_secs"] = "Reaparición: 8 s",
        ["TF_Spectator_ChangeTeam"] = "Cambiar equipo",
        ["TF_Spectator_SwitchCamMode"] = "Cambiar modo de cámara",
        ["TF_Spectator_CycleTargetFwd"] = "Siguiente jugador",
        ["TF_Spectator_CycleTargetRev"] = "Jugador anterior",
        ["TF_Spectator_ClassOrTeamKey"] = "[ESPACIO / CLIC]",
        ["FreezePanel_Item"] = "Arma equipada",
        ["MMenu_Update"] = "DESTACADO",
        ["TF_Competitive_Friends"] = "AMIGOS",
        ["ClassBeingEquipped"] = "EQUIPAMIENTO DE CLASE",
        ["TF_BackCarat"] = "<< ATRÁS",
        ["TF_Taunt"] = "Burlas",
        ["TF_ClassLoadoutTauntInputHint"] = "Haz clic en un espacio para cambiar",
        ["StatSummary_Label_PerformanceReport"] = "Tu informe",
        ["StatSummary_Label_BestMoments"] = "Mejores momentos",
        ["StatSummary_Label_AsAnyClass"] = "Cualquier clase",
        ["StatSummary_StatTitle_MostPoints"] = "Más puntos",
        ["StatSummary_StatTitle_TotalPlaytime"] = "Tiempo jugado",
        ["TF_NextTip"] = "Siguiente consejo",
        ["TF_ResetStats"] = "Reiniciar estadísticas",
        ["SelectClassLoadout"] = "Selecciona una clase para editar su equipamiento",
        ["BackpackTitle"] = "Mochila",
        ["CraftingExplanation_Title"] = "Fabricación",
        ["Armory"] = "Catálogo Mann Co.",
        ["TradingExplanation_Title"] = "Intercambio",
        ["PaintkitTitle"] = "Pinturas de guerra",
        ["ShowBaseItemsCheckBox"] = "Mostrar objetos base",
        ["Store_NameFilterLabel"] = "Filtrar por nombre",
        ["Cancel"] = "Cancelar",
        ["LoadingMap"] = "En camino a",
        ["TF_Close"] = "Cerrar"
        
        ["Scoreboard_TimeLeftLabel"] = "TIEMPO:",
        ["TF_ScoreBoard_Dueling"] = "Duelo",
        ["TF_ScoreBoard_KillsLabel"] = "Bajas:",
        ["TF_ScoreBoard_DeathsLabel"] = "Muertes:",
        ["TF_ScoreBoard_AssistsLabel"] = "Asistencias:",
        ["TF_ScoreBoard_DestructionLabel"] = "Destrucciones:",
        ["TF_ScoreBoard_CapturesLabel"] = "Capturas:",
        ["TF_ScoreBoard_DefensesLabel"] = "Defensas:",
        ["TF_ScoreBoard_DominationLabel"] = "Dominaciones:",
        ["TF_ScoreBoard_RevengeLabel"] = "Venganzas:",
        ["TF_ScoreBoard_HealingLabel"] = "Curación:",
        ["TF_ScoreBoard_InvulnLabel"] = "ÜberCargas:",
        ["TF_ScoreBoard_TeleportsLabel"] = "Teletransportes:",
        ["TF_ScoreBoard_HeadshotsLabel"] = "Tiros cabeza:",
        ["TF_ScoreBoard_BackstabsLabel"] = "Puñaladas:",
        ["TF_ScoreBoard_BonusLabel"] = "Bonificación:",
        ["TF_Scoreboard_Support"] = "Apoyo:",
        ["TF_Scoreboard_Damage"] = "Daño:"
    };

    [GeneratedRegex(@"%([A-Za-z0-9_]+)%")]
    private static partial Regex RuntimeVariableRegex();

    private readonly object _syncLock = new();
    private Dictionary<string, string> _tokens = new(StringComparer.OrdinalIgnoreCase);
    private string? _loadedTfDirectory;

    public int TokenCount
    {
        get
        {
            lock (_syncLock)
            {
                return _tokens.Count;
            }
        }
    }

    public void LoadFromTf2Directory(
        string? tfDirectory,
        Func<string, byte[]?>? vpkEntryReader = null)
    {
        lock (_syncLock)
        {
            if (string.IsNullOrWhiteSpace(tfDirectory))
            {
                _loadedTfDirectory = null;
                _tokens.Clear();
                return;
            }

            if (string.Equals(_loadedTfDirectory, tfDirectory, StringComparison.OrdinalIgnoreCase) &&
                _tokens.Count > 0)
            {
                return;
            }

            var englishBytes = ReadDiskOrVpk(tfDirectory, "resource/tf_english.txt", vpkEntryReader);
            var spanishBytes = ReadDiskOrVpk(tfDirectory, "resource/tf_spanish.txt", vpkEntryReader);

            LoadFromBytes(englishBytes, spanishBytes);
            _loadedTfDirectory = tfDirectory;
        }
    }

    public void LoadFromFiles(string? englishFilePath, string? spanishFilePath)
    {
        var englishBytes = !string.IsNullOrWhiteSpace(englishFilePath) && File.Exists(englishFilePath)
            ? File.ReadAllBytes(englishFilePath)
            : null;
        var spanishBytes = !string.IsNullOrWhiteSpace(spanishFilePath) && File.Exists(spanishFilePath)
            ? File.ReadAllBytes(spanishFilePath)
            : null;

        LoadFromBytes(englishBytes, spanishBytes);
    }

    public void LoadFromBytes(byte[]? englishBytes, byte[]? spanishBytes)
    {
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (englishBytes is { Length: > 0 })
        {
            ParseIntoDictionary(DecodeText(englishBytes), merged);
        }

        if (spanishBytes is { Length: > 0 })
        {
            ParseIntoDictionary(DecodeText(spanishBytes), merged);
        }

        lock (_syncLock)
        {
            _tokens = merged;
        }
    }

    public bool TryGetRawTokenValue(string? tokenOrKey, out string rawValue)
    {
        rawValue = string.Empty;
        if (string.IsNullOrWhiteSpace(tokenOrKey))
        {
            return false;
        }

        var key = tokenOrKey.Trim().TrimStart('#');
        lock (_syncLock)
        {
            if (_tokens.TryGetValue(key, out var found))
            {
                rawValue = found;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Traduce un token "#..." y sustituye variables dinámicas "%...%" únicamente para vista previa
    /// (limpiando aceleradores '&amp;' simples y '\n') sin modificar el diccionario ni el .res original.
    /// </summary>
    public string ResolveText(string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return rawText ?? string.Empty;
        }

        var result = rawText;
        var trimmed = rawText.Trim();
        if (trimmed.StartsWith('#'))
        {
            var key = trimmed[1..];
            string? rawTranslation;
            lock (_syncLock)
            {
                _tokens.TryGetValue(key, out rawTranslation);
            }

            if (rawTranslation is not null)
            {
                result = FormatForDisplay(rawTranslation);
            }
            else if (FallbackLocalizationTokens.TryGetValue(key, out var fallbackTranslation))
            {
                result = fallbackTranslation;
            }
        }

        return ReplaceRuntimeVariables(result);
    }

    public static string ReplaceRuntimeVariables(string text)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('%'))
        {
            return text;
        }

        return RuntimeVariableRegex().Replace(text, match =>
        {
            var varName = match.Groups[1].Value;
            return PreviewRuntimeVariables.TryGetValue(varName, out var replacement)
                ? replacement
                : match.Value;
        });
    }

    public static string FormatForDisplay(string rawLocalized)
    {
        if (string.IsNullOrEmpty(rawLocalized))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(rawLocalized.Length);
        for (var i = 0; i < rawLocalized.Length; i++)
        {
            var ch = rawLocalized[i];
            if (ch == '\\' && i + 1 < rawLocalized.Length)
            {
                var next = rawLocalized[i + 1];
                if (next == 'n')
                {
                    sb.Append('\n');
                    i++;
                    continue;
                }

                if (next == 't')
                {
                    sb.Append('\t');
                    i++;
                    continue;
                }
            }

            if (ch == '&')
            {
                if (i + 1 < rawLocalized.Length && rawLocalized[i + 1] == '&')
                {
                    sb.Append('&');
                    i++;
                    continue;
                }

                var hasSpaceBefore = i > 0 && char.IsWhiteSpace(rawLocalized[i - 1]);
                var hasSpaceAfter = i + 1 < rawLocalized.Length && char.IsWhiteSpace(rawLocalized[i + 1]);
                if (hasSpaceBefore && hasSpaceAfter)
                {
                    sb.Append('&');
                }

                // Acelerador de tecla (ej. "&Aceptar" o "&1 Equipo") -> se omite en vista previa
                continue;
            }

            sb.Append(ch);
        }

        return sb.ToString();
    }

    public static string DecodeText(byte[] bytes)
    {
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        }

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        }

        // Detectar UTF-16 LE sin BOM revisando bytes nulos en posiciones impares
        var sample = Math.Min(bytes.Length, 128);
        var oddNulls = 0;
        for (var i = 1; i < sample; i += 2)
        {
            if (bytes[i] == 0)
            {
                oddNulls++;
            }
        }

        return oddNulls > sample / 6
            ? Encoding.Unicode.GetString(bytes)
            : Encoding.UTF8.GetString(bytes);
    }

    private static byte[]? ReadDiskOrVpk(
        string tfDirectory,
        string relativePath,
        Func<string, byte[]?>? vpkEntryReader)
    {
        var diskPath = Path.Combine(tfDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(diskPath))
        {
            return File.ReadAllBytes(diskPath);
        }

        return vpkEntryReader?.Invoke(relativePath);
    }

    private static void ParseIntoDictionary(string content, Dictionary<string, string> target)
    {
        var pos = 0;
        var len = content.Length;
        var depth = 0;
        var inTokensBlock = false;
        var tokensDepth = -1;
        string? pendingKey = null;

        while (pos < len)
        {
            var ch = content[pos];

            if (char.IsWhiteSpace(ch))
            {
                pos++;
                continue;
            }

            if (ch == '/' && pos + 1 < len && content[pos + 1] == '/')
            {
                while (pos < len && content[pos] != '\n')
                {
                    pos++;
                }

                continue;
            }

            if (ch == '{')
            {
                depth++;
                if (pendingKey is not null &&
                    string.Equals(pendingKey, "Tokens", StringComparison.OrdinalIgnoreCase))
                {
                    inTokensBlock = true;
                    tokensDepth = depth;
                }

                pendingKey = null;
                pos++;
                continue;
            }

            if (ch == '}')
            {
                if (inTokensBlock && depth == tokensDepth)
                {
                    inTokensBlock = false;
                    tokensDepth = -1;
                }

                depth = Math.Max(0, depth - 1);
                pendingKey = null;
                pos++;
                continue;
            }

            if (ch == '[')
            {
                // Condicional opcional de plataforma (ej. [$WIN32]) al final de una entrada
                while (pos < len && content[pos] != ']' && content[pos] != '\n')
                {
                    pos++;
                }

                if (pos < len && content[pos] == ']')
                {
                    pos++;
                }

                continue;
            }

            var token = ReadToken(content, ref pos);
            if (!inTokensBlock)
            {
                pendingKey = token;
                continue;
            }

            if (depth == tokensDepth)
            {
                if (pendingKey is null)
                {
                    pendingKey = token;
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(pendingKey) &&
                        !pendingKey.StartsWith("[english]", StringComparison.OrdinalIgnoreCase))
                    {
                        target[pendingKey] = token;
                    }

                    pendingKey = null;
                }
            }
        }
    }

    private static string ReadToken(string content, ref int pos)
    {
        var len = content.Length;
        if (content[pos] == '"')
        {
            pos++;
            var sb = new StringBuilder();
            while (pos < len)
            {
                var ch = content[pos++];
                if (ch == '\\' && pos < len)
                {
                    var next = content[pos];
                    if (next == '"')
                    {
                        sb.Append('"');
                        pos++;
                        continue;
                    }

                    if (next == '\\')
                    {
                        sb.Append('\\');
                        pos++;
                        continue;
                    }
                }

                if (ch == '"')
                {
                    break;
                }

                sb.Append(ch);
            }

            return sb.ToString();
        }

        var start = pos;
        while (pos < len &&
               !char.IsWhiteSpace(content[pos]) &&
               content[pos] != '{' &&
               content[pos] != '}' &&
               content[pos] != '"')
        {
            pos++;
        }

        return content[start..pos];
    }
}

