using System.Globalization;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Scheme;

public sealed record GlobalSchemeSettings(string FontColorRgba, string FontFamily);

public sealed record SchemeFontMetadata(string Key, string FamilyName, double ApproximatePixelSize);

public sealed record SchemeStyleMetadata(
    string Category,
    string DisplayName,
    string Description,
    bool IsPrimaryStyle);

public sealed record SchemeNamedColorEntry(
    string Key,
    string RawValue,
    HudColor Color,
    string DisplayName = "",
    string Description = "",
    string Category = "",
    bool IsPrimaryStyle = false);

public sealed record SchemeFontEntry(
    string Name,
    string FamilyName,
    int Tall,
    int Weight,
    int ResolutionBlockCount,
    string DisplayName = "",
    string Description = "",
    string Category = "",
    bool IsPrimaryStyle = false);

public sealed record CustomFontFileEntry(string Key, string RelativeFontPath, string? DeclaredName);

public sealed record BorderPreviewInfo(
    bool HasBorder,
    HudColor BorderColor,
    int Thickness,
    bool IsRounded,
    string? ImageName,
    string? ImageDrawColorRaw = null,
    bool IsScalableImage = false,
    int SrcCornerWidth = 0,
    int SrcCornerHeight = 0,
    int DrawCornerWidth = 0,
    int DrawCornerHeight = 0);

/// <summary>
/// Lee y modifica resource/clientscheme.res preservando el resto del esquema intacto.
/// </summary>
public sealed class ClientSchemeService
{
    private static readonly string[] GlobalFontColorKeys =
    [
        "HudWhite",
        "TanLight",
        "White",
        "ProgressOffWhite"
    ];

    private static readonly string[] CommonFontFamilies =
    [
        "Verdana",
        "TF2 Build",
        "TF2 Secondary",
        "TF2",
        "Segoe UI",
        "Arial",
        "Tahoma",
        "Consolas"
    ];

    private static readonly Dictionary<string, (int Order, SchemeStyleMetadata Meta)> KnownColorStyles =
        new(StringComparer.OrdinalIgnoreCase)
        {
            // Textos
            ["TanLight"] = (1, new("Textos", "Texto principal claro", "Textos principales, números claros y etiquetas del HUD.", true)),
            ["HudWhite"] = (2, new("Textos", "Texto blanco puro", "Reloj de partida, munición destacada e íconos claros.", true)),
            ["TanDark"] = (3, new("Textos", "Texto secundario / atenuado", "Subtítulos, detalles y textos secundarios de tarjetas.", true)),
            ["HudOffWhite"] = (4, new("Textos", "Texto crema suave", "Nombres en paneles y textos informativos en partida.", true)),

            // Fondos y bordes
            ["TanDarker"] = (10, new("Fondos y bordes", "Fondo oscuro de paneles", "Fondo base de menús, botones y tarjetas.", true)),
            ["FooterBGBlack"] = (11, new("Fondos y bordes", "Fondo de barras y pies", "Franjas inferiores y fondos oscuros de menú.", true)),
            ["HudPanelBorder"] = (12, new("Fondos y bordes", "Borde claro de tarjetas", "Contornos y líneas divisorias en paneles del HUD.", true)),
            ["TransparentBlack"] = (13, new("Fondos y bordes", "Fondo semitransparente oscuro", "Cajas translúcidas del marcador, avisos y menús.", true)),

            // Salud y combate
            ["HUDDeathWarning"] = (20, new("Salud y combate", "Salud crítica", "Números y alerta cuando tu vida está baja.", true)),
            ["LowHealthRed"] = (21, new("Salud y combate", "Rojo de peligro / daño", "Barras de vida baja e indicadores de daño.", true)),
            ["CreditsGreen"] = (22, new("Salud y combate", "Verde positivo / curación", "Indicadores positivos, mejoras y curación.", true)),
            ["Orange"] = (23, new("Salud y combate", "Naranja destacado de TF2", "Botones activos, selecciones y acentos de menú.", true)),
            ["BrightYellow"] = (24, new("Salud y combate", "Amarillo de alerta y carga", "Tiempos extra, avisos y resaltados importantes.", true)),

            // Equipos
            ["HUDBlueTeamSolid"] = (30, new("Equipos", "Color equipo BLU", "Encabezados del marcador, Killfeed e insignias BLU.", true)),
            ["HUDRedTeamSolid"] = (31, new("Equipos", "Color equipo RED", "Encabezados del marcador, Killfeed e insignias RED.", true)),
            ["HUDBlueTeam"] = (32, new("Equipos", "Fondo equipo BLU (suave)", "Tarjetas y paneles translúcidos del equipo BLU.", true)),
            ["HUDRedTeam"] = (33, new("Equipos", "Fondo equipo RED (suave)", "Tarjetas y paneles translúcidos del equipo RED.", true))
        };

    private static readonly Dictionary<string, (int Order, SchemeStyleMetadata Meta)> KnownFontStyles =
        new(StringComparer.OrdinalIgnoreCase)
        {
            // Salud y Munición
            ["HudFontGiantBold"] = (1, new("Salud y Munición", "Números grandes de salud y munición", "Número principal de vida y cargador en pantalla.", true)),
            ["HudFontMediumBold"] = (2, new("Salud y Munición", "Números medianos destacados", "Porcentaje de ÜberCarga, contadores y encabezados.", true)),
            ["HudFontMediumSmall"] = (3, new("Salud y Munición", "Números medianos de reserva", "Munición de reserva, medidores de ítem y estadísticas.", true)),
            ["HudFontMedium"] = (4, new("Salud y Munición", "Números de daño", "Números flotantes de daño sobre enemigos y avisos medianos.", true)),

            // Títulos y menús
            ["HudFontBiggerBold"] = (10, new("Títulos y menús", "Títulos principales del HUD", "Encabezados grandes de menús, victoria y pantallas.", true)),
            ["MenuMainTitle"] = (11, new("Títulos y menús", "Título del menú principal", "Cabeceras principales en el menú de inicio y selección.", true)),
            ["HudFontSmallBold"] = (12, new("Títulos y menús", "Textos de botones y menús", "Botones de menú, equipamiento, tienda y opciones.", true)),
            ["HudFontSmall"] = (13, new("Títulos y menús", "Textos generales del HUD", "Etiquetas comunes, avisos y descripciones en partida.", true)),

            // Marcador y detalles
            ["ScoreboardSmall"] = (20, new("Marcador y detalles", "Nombres y estadísticas del marcador", "Filas de jugadores, puntuación y ping en el marcador.", true)),
            ["ScoreboardMedium"] = (21, new("Marcador y detalles", "Encabezados del marcador", "Nombres de equipo y totales en la tabla de puntos.", true)),
            ["TargetID"] = (22, new("Marcador y detalles", "Texto al apuntar (Target ID)", "Nombre y vida del jugador al apuntar con la mira.", true)),
            ["HudFontSmallest"] = (23, new("Marcador y detalles", "Textos compactos y pequeños", "Detalles finos, subtítulos de tiempo y notas breves.", true))
        };

    public static SchemeStyleMetadata GetColorStyleInfo(string key)
    {
        if (KnownColorStyles.TryGetValue(key.Trim(), out var entry))
        {
            return entry.Meta;
        }

        return new SchemeStyleMetadata(
            "Otros colores",
            FormatTechnicalStyleName(key),
            "Color adicional del tema del juego.",
            IsPrimaryStyle: false);
    }

    public static SchemeStyleMetadata GetFontStyleInfo(string fontName)
    {
        if (KnownFontStyles.TryGetValue(fontName.Trim(), out var entry))
        {
            return entry.Meta;
        }

        return new SchemeStyleMetadata(
            "Otros estilos",
            FormatTechnicalStyleName(fontName),
            "Estilo tipográfico adicional del tema del juego.",
            IsPrimaryStyle: false);
    }

    private static string FormatTechnicalStyleName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "Estilo";
        }

        var clean = raw.Trim().Replace('_', ' ');
        var sb = new System.Text.StringBuilder(clean.Length + 8);
        for (var i = 0; i < clean.Length; i++)
        {
            var ch = clean[i];
            if (i > 0 && char.IsUpper(ch) && char.IsLower(clean[i - 1]))
            {
                sb.Append(' ');
            }

            sb.Append(i == 0 ? char.ToUpperInvariant(ch) : ch);
        }

        return sb.ToString();
    }

    public HudColor? ResolveColor(VdfDocument? schemeDocument, string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return null;
        }

        if (HudColor.TryParseRgba(rawValue, out var direct))
        {
            return direct;
        }

        if (HudColor.TryParseHex(rawValue, out var hex))
        {
            return hex;
        }

        var colorsBlock = schemeDocument?.FirstRootBlock?.FindBlock("Colors");
        var lookedUp = colorsBlock?.GetPropertyValue(rawValue.Trim());
        if (lookedUp is not null && HudColor.TryParseRgba(lookedUp, out var resolved))
        {
            return resolved;
        }

        if (string.Equals(rawValue.Trim(), "Blank", StringComparison.OrdinalIgnoreCase))
        {
            return new HudColor(0, 0, 0, 0);
        }

        return null;
    }

    public IReadOnlyList<string> GetSchemeFontKeys(VdfDocument? schemeDocument)
    {
        var fontsBlock = schemeDocument?.FirstRootBlock?.FindBlock("Fonts");
        if (fontsBlock is null)
        {
            return ["Default", "HudFontSmallBold", "HudFontMedium", "HudFontMediumBold", "HudFontBig", "HudFontGiant"];
        }

        return fontsBlock.Blocks
            .Select(b => b.Key)
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<string> GetAvailableFontFamilies(VdfDocument? schemeDocument)
    {
        var families = new List<string>(CommonFontFamilies);
        var fontsBlock = schemeDocument?.FirstRootBlock?.FindBlock("Fonts");
        if (fontsBlock is not null)
        {
            foreach (var fontBlock in fontsBlock.Blocks)
            {
                var firstSub = fontBlock.Blocks.FirstOrDefault();
                var name = firstSub?.GetPropertyValue("name");
                if (!string.IsNullOrWhiteSpace(name) &&
                    !families.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    families.Add(name);
                }
            }
        }

        foreach (var custom in GetCustomFontFiles(schemeDocument))
        {
            if (!string.IsNullOrWhiteSpace(custom.DeclaredName) &&
                !families.Contains(custom.DeclaredName, StringComparer.OrdinalIgnoreCase))
            {
                families.Add(custom.DeclaredName);
            }
        }

        return families;
    }

    public IReadOnlyList<CustomFontFileEntry> GetCustomFontFiles(VdfDocument? schemeDocument)
    {
        var customFontsBlock = schemeDocument?.FirstRootBlock?.FindBlock("CustomFontFiles");
        if (customFontsBlock is null)
        {
            return [];
        }

        var entries = new List<CustomFontFileEntry>();
        foreach (var node in customFontsBlock.Children)
        {
            if (node is VdfPropertyNode prop && !string.IsNullOrWhiteSpace(prop.Value))
            {
                entries.Add(new CustomFontFileEntry(prop.Key, prop.Value.Trim().Replace('\\', '/'), null));
            }
            else if (node is VdfBlockNode block)
            {
                var fontPath = block.GetPropertyValue("font");
                if (!string.IsNullOrWhiteSpace(fontPath))
                {
                    entries.Add(new CustomFontFileEntry(
                        block.Key,
                        fontPath.Trim().Replace('\\', '/'),
                        block.GetPropertyValue("name")?.Trim()));
                }
            }
        }

        return entries;
    }

    public SchemeFontMetadata ResolveFontMetadata(VdfDocument? schemeDocument, string? fontKey)
    {
        var fallbackKey = string.IsNullOrWhiteSpace(fontKey) ? "Default" : fontKey.Trim();
        var fontsBlock = schemeDocument?.FirstRootBlock?.FindBlock("Fonts");
        var targetFontBlock = fontsBlock?.FindBlock(fallbackKey);

        if (targetFontBlock is null)
        {
            var customMatch = GetCustomFontFiles(schemeDocument).FirstOrDefault(c =>
                string.Equals(c.DeclaredName, fallbackKey, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileNameWithoutExtension(c.RelativeFontPath), fallbackKey, StringComparison.OrdinalIgnoreCase));

            if (customMatch is not null)
            {
                var familyName = !string.IsNullOrWhiteSpace(customMatch.DeclaredName)
                    ? customMatch.DeclaredName
                    : fallbackKey;
                return new SchemeFontMetadata(fallbackKey, familyName, 16.0);
            }

            if (CommonFontFamilies.Contains(fallbackKey, StringComparer.OrdinalIgnoreCase))
            {
                return new SchemeFontMetadata(fallbackKey, fallbackKey, 16.0);
            }

            return new SchemeFontMetadata(fallbackKey, "Segoe UI", 13.0);
        }

        var subBlock = targetFontBlock.Blocks.FirstOrDefault(b => b.Key == "1")
            ?? targetFontBlock.Blocks.FirstOrDefault(b => b.Key == "2")
            ?? targetFontBlock.Blocks.FirstOrDefault(b => b.Key == "3")
            ?? targetFontBlock.Blocks.FirstOrDefault();

        var family = subBlock?.GetPropertyValue("name") ?? "Verdana";
        var tallText = subBlock?.GetPropertyValue("tall");
        var tall = double.TryParse(tallText, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? Math.Clamp(parsed, 8.0, 96.0)
            : 13.0;

        return new SchemeFontMetadata(fallbackKey, family, tall);
    }

    public IReadOnlyList<SchemeNamedColorEntry> ListNamedColors(VdfDocument? schemeDocument)
    {
        var colorsBlock = schemeDocument?.FirstRootBlock?.FindBlock("Colors");
        if (colorsBlock is null)
        {
            return [];
        }

        var results = new List<SchemeNamedColorEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var prop in colorsBlock.Properties)
        {
            if (string.IsNullOrWhiteSpace(prop.Key))
            {
                continue;
            }

            var key = prop.Key.Trim();
            if (!seen.Add(key))
            {
                continue;
            }

            var resolved = ResolveColor(schemeDocument, prop.Value) ?? new HudColor(255, 255, 255, 255);
            var raw = colorsBlock.GetPropertyValue(key) ?? prop.Value;
            var meta = GetColorStyleInfo(key);
            results.Add(new SchemeNamedColorEntry(
                key,
                raw,
                resolved,
                meta.DisplayName,
                meta.Description,
                meta.Category,
                meta.IsPrimaryStyle));
        }

        return results
            .OrderBy(c => KnownColorStyles.TryGetValue(c.Key, out var info) ? info.Order : 1000)
            .ThenBy(c => c.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public bool UpdateNamedColor(VdfDocument? schemeDocument, string key, HudColor color)
    {
        if (schemeDocument is null || string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        var colorsBlock = schemeDocument.FirstRootBlock?.FindBlock("Colors");
        if (colorsBlock is null)
        {
            return false;
        }

        colorsBlock.SetProperty(key.Trim(), color.ToRgbaString());
        return true;
    }

    public IReadOnlyList<SchemeFontEntry> ListFonts(VdfDocument? schemeDocument)
    {
        var fontsBlock = schemeDocument?.FirstRootBlock?.FindBlock("Fonts");
        if (fontsBlock is null)
        {
            return [];
        }

        var entries = new List<SchemeFontEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var fontBlock in fontsBlock.Blocks)
        {
            if (string.IsNullOrWhiteSpace(fontBlock.Key) || !seen.Add(fontBlock.Key))
            {
                continue;
            }

            var subBlocks = fontBlock.Blocks.ToList();
            if (subBlocks.Count == 0)
            {
                continue;
            }

            var primary = subBlocks.FirstOrDefault(b => b.Key == "1")
                ?? subBlocks.FirstOrDefault(b => b.Key == "2")
                ?? subBlocks.FirstOrDefault(b => b.Key == "3")
                ?? subBlocks[0];

            var family = primary.GetPropertyValue("name")?.Trim();
            if (string.IsNullOrWhiteSpace(family))
            {
                family = "Verdana";
            }

            var tall = int.TryParse(primary.GetPropertyValue("tall"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedTall)
                ? Math.Clamp(parsedTall, 6, 160)
                : 14;
            var weight = int.TryParse(primary.GetPropertyValue("weight"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedWeight)
                ? Math.Clamp(parsedWeight, 0, 1000)
                : 500;

            var meta = GetFontStyleInfo(fontBlock.Key);
            entries.Add(new SchemeFontEntry(
                fontBlock.Key,
                family,
                tall,
                weight,
                subBlocks.Count,
                meta.DisplayName,
                meta.Description,
                meta.Category,
                meta.IsPrimaryStyle));
        }

        return entries
            .OrderBy(f => KnownFontStyles.TryGetValue(f.Name, out var info) ? info.Order : 1000)
            .ThenBy(f => f.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public bool UpdateFontTallAndWeight(
        VdfDocument? schemeDocument,
        string fontName,
        int tall,
        int weight,
        string? familyName = null)
    {
        if (schemeDocument is null || string.IsNullOrWhiteSpace(fontName))
        {
            return false;
        }

        var fontsBlock = schemeDocument.FirstRootBlock?.FindBlock("Fonts");
        var fontBlock = fontsBlock?.FindBlock(fontName.Trim());
        if (fontBlock is null)
        {
            return false;
        }

        var subBlocks = fontBlock.Blocks.ToList();
        if (subBlocks.Count == 0)
        {
            return false;
        }

        var clampedTall = Math.Clamp(tall, 6, 160);
        var clampedWeight = Math.Clamp(weight, 0, 1000);

        var primary = subBlocks.FirstOrDefault(b => b.Key == "1")
            ?? subBlocks.FirstOrDefault(b => b.Key == "2")
            ?? subBlocks.FirstOrDefault(b => b.Key == "3")
            ?? subBlocks[0];

        var oldPrimaryTall = int.TryParse(primary.GetPropertyValue("tall"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var prevTall) && prevTall > 0
            ? prevTall
            : 0;

        foreach (var sub in subBlocks)
        {
            if (ReferenceEquals(sub, primary) || oldPrimaryTall <= 0)
            {
                sub.SetProperty("tall", clampedTall.ToString(CultureInfo.InvariantCulture));
            }
            else if (int.TryParse(sub.GetPropertyValue("tall"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var subOldTall) && subOldTall > 0)
            {
                var scaledTall = Math.Clamp((int)Math.Round(subOldTall * (clampedTall / (double)oldPrimaryTall)), 6, 160);
                sub.SetProperty("tall", scaledTall.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                sub.SetProperty("tall", clampedTall.ToString(CultureInfo.InvariantCulture));
            }

            sub.SetProperty("weight", clampedWeight.ToString(CultureInfo.InvariantCulture));

            if (!string.IsNullOrWhiteSpace(familyName) && sub.FindProperty("name") is not null)
            {
                sub.SetProperty("name", familyName.Trim());
            }
        }

        return true;
    }

    public GlobalSchemeSettings ReadGlobalSettings(VdfDocument? schemeDocument)
    {
        var colorsBlock = schemeDocument?.FirstRootBlock?.FindBlock("Colors");
        var color = colorsBlock?.GetPropertyValue("TanLight")
            ?? colorsBlock?.GetPropertyValue("HudWhite")
            ?? "235 226 202 255";

        var fontsBlock = schemeDocument?.FirstRootBlock?.FindBlock("Fonts");
        var sampleFont = fontsBlock?.FindBlock("HudFontMediumBold")
            ?? fontsBlock?.FindBlock("HudFontSmallBold")
            ?? fontsBlock?.FindBlock("Default");

        var fontFamily = sampleFont?.Blocks.FirstOrDefault()?.GetPropertyValue("name") ?? "Verdana";
        return new GlobalSchemeSettings(color, fontFamily);
    }

    public void ApplyGlobalSettings(
        VdfDocument schemeDocument,
        string? globalFontColorRgba,
        string? globalFontFamily)
    {
        var root = schemeDocument.FirstRootBlock;
        if (root is null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(globalFontColorRgba) &&
            HudColor.TryParseRgba(globalFontColorRgba, out var normalizedColor))
        {
            var colorsBlock = root.FindBlock("Colors");
            if (colorsBlock is not null)
            {
                var rgba = normalizedColor.ToRgbaString();
                foreach (var key in GlobalFontColorKeys)
                {
                    if (colorsBlock.FindProperty(key) is not null)
                    {
                        colorsBlock.SetProperty(key, rgba);
                    }
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(globalFontFamily))
        {
            var cleanFamily = globalFontFamily.Trim();
            var fontsBlock = root.FindBlock("Fonts");
            if (fontsBlock is not null)
            {
                foreach (var fontDef in fontsBlock.Blocks)
                {
                    foreach (var resolutionEntry in fontDef.Blocks)
                    {
                        if (resolutionEntry.FindProperty("name") is not null)
                        {
                            resolutionEntry.SetProperty("name", cleanFamily);
                        }
                    }
                }
            }
        }
    }

    public BorderPreviewInfo ResolveBorderPreview(VdfDocument? schemeDocument, string? borderName)
    {
        if (string.IsNullOrWhiteSpace(borderName) ||
            string.Equals(borderName.Trim(), "NoBorder", StringComparison.OrdinalIgnoreCase))
        {
            return new BorderPreviewInfo(false, new HudColor(0, 0, 0, 0), 0, false, null);
        }

        var bordersBlock = schemeDocument?.FirstRootBlock?.FindBlock("Borders");
        var borderBlock = bordersBlock?.FindBlock(borderName.Trim());
        if (borderBlock is null)
        {
            return new BorderPreviewInfo(true, new HudColor(180, 170, 150, 220), 1, false, null);
        }

        var bgType = borderBlock.GetPropertyValue("backgroundtype");
        var isRounded = string.Equals(bgType?.Trim(), "2", StringComparison.Ordinal);
        var image = borderBlock.GetPropertyValue("image");
        var drawColor = borderBlock.GetPropertyValue("drawColor")
            ?? borderBlock.GetPropertyValue("color");
        var borderType = borderBlock.GetPropertyValue("bordertype");
        var isScalableImage = string.Equals(borderType?.Trim(), "scalable_image", StringComparison.OrdinalIgnoreCase) &&
                              !string.IsNullOrWhiteSpace(image);

        var srcCornerW = ParseCornerDimension(borderBlock.GetPropertyValue("src_corner_width"));
        var srcCornerH = ParseCornerDimension(borderBlock.GetPropertyValue("src_corner_height"));
        var drawCornerW = ParseCornerDimension(borderBlock.GetPropertyValue("draw_corner_width"));
        var drawCornerH = ParseCornerDimension(borderBlock.GetPropertyValue("draw_corner_height"));

        var leftBlock = borderBlock.FindBlock("Left");
        if (leftBlock is not null)
        {
            var thickness = Math.Clamp(leftBlock.Blocks.Count(), 1, 8);
            var firstLineColor = leftBlock.Blocks.FirstOrDefault()?.GetPropertyValue("color");
            var resolvedColor = ResolveColor(schemeDocument, firstLineColor) ?? new HudColor(235, 226, 202, 255);
            return new BorderPreviewInfo(
                true, resolvedColor, thickness, isRounded, image, drawColor,
                isScalableImage, srcCornerW, srcCornerH, drawCornerW, drawCornerH);
        }

        return new BorderPreviewInfo(
            true, new HudColor(200, 190, 170, 220), 2, isRounded, image, drawColor,
            isScalableImage, srcCornerW, srcCornerH, drawCornerW, drawCornerH);
    }

    public void ApplyCustomBorder(
        VdfDocument schemeDocument,
        string borderName,
        string colorRgba,
        int thickness,
        bool rounded,
        string? vguiBorderImage = null)
    {
        var root = schemeDocument.FirstRootBlock;
        if (root is null)
        {
            return;
        }

        var bordersBlock = root.FindBlock("Borders");
        if (bordersBlock is null)
        {
            bordersBlock = new VdfBlockNode("Borders") { KeyQuoted = false };
            root.AddBlock(bordersBlock);
        }

        var existing = bordersBlock.FindBlock(borderName);
        if (existing is not null)
        {
            bordersBlock.Children.Remove(existing);
        }

        var borderBlock = new VdfBlockNode(borderName);
        bordersBlock.AddBlock(borderBlock);

        if (!string.IsNullOrWhiteSpace(vguiBorderImage))
        {
            borderBlock.SetProperty("bordertype", "scalable_image");
            borderBlock.SetProperty("backgroundtype", "2");
            borderBlock.SetProperty("image", vguiBorderImage.Trim());
            borderBlock.SetProperty("src_corner_height", "16");
            borderBlock.SetProperty("src_corner_width", "16");
            borderBlock.SetProperty("draw_corner_width", Math.Clamp(thickness * 4, 4, 24).ToString());
            borderBlock.SetProperty("draw_corner_height", Math.Clamp(thickness * 4, 4, 24).ToString());
            return;
        }

        var normalizedColor = HudColor.TryParseRgba(colorRgba, out var parsed)
            ? parsed.ToRgbaString()
            : "235 226 202 255";
        var clampedThickness = Math.Clamp(thickness, 1, 8);

        borderBlock.SetProperty("inset", "0 0 0 0");
        borderBlock.SetProperty("backgroundtype", rounded ? "2" : "0");

        foreach (var side in new[] { "Left", "Right", "Top", "Bottom" })
        {
            var sideBlock = new VdfBlockNode(side) { KeyQuoted = false };
            borderBlock.AddBlock(sideBlock);
            for (var i = 1; i <= clampedThickness; i++)
            {
                var lineBlock = new VdfBlockNode(i.ToString());
                sideBlock.AddBlock(lineBlock);
                lineBlock.SetProperty("color", normalizedColor);
                lineBlock.SetProperty("offset", "0 0");
            }
        }
    }

    private static int ParseCornerDimension(string? raw) =>
        int.TryParse(raw?.Trim(), out var parsed) && parsed > 0 ? parsed : 0;
}

