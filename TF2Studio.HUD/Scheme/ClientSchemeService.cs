using System.Globalization;
using System.Security.Cryptography;
using TF2Studio.Core.Results;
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

public sealed record ProjectCustomFont(
    string FamilyName,
    string RelativeFontPath,
    string? FullFilePath,
    string? CustomFontFileKey);

public sealed record CustomFontImportResult(
    ProjectCustomFont CustomFont,
    bool WasAlreadyRegistered);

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
    int DrawCornerHeight = 0,
    HudColor? BackgroundColor = null,
    string InsetRaw = "0 0 0 0");

public enum SchemeBorderStyleKind
{
    SolidOrRounded,
    LineSides,
    ScalableImage
}

public sealed record SchemeBorderEntry(
    string Name,
    SchemeBorderStyleKind StyleKind,
    int BackgroundType,
    string FillOrTintColorRaw,
    HudColor ResolvedFillOrTintColor,
    string OutlineColorRaw,
    HudColor ResolvedOutlineColor,
    int Thickness,
    string InsetRaw,
    string ImageName,
    int SrcCornerWidth,
    int SrcCornerHeight,
    int DrawCornerWidth,
    int DrawCornerHeight,
    bool IsPrimaryStyle,
    string DisplayName = "",
    string Description = "",
    string Category = "");

public sealed record SchemeBorderUpdateRequest(
    SchemeBorderStyleKind StyleKind,
    bool RoundedCorners,
    string? FillOrTintColorRaw,
    string? OutlineColorRaw,
    int Thickness,
    string? InsetRaw,
    string? ImageName,
    int SrcCornerSize = 23,
    int DrawCornerSize = 8);

/// <summary>
/// Lee y modifica resource/clientscheme.res preservando el resto del esquema intacto.
/// </summary>
public sealed class ClientSchemeService
{
    public const string CustomFontOptionLabel = "Personalizada";
    public const string CustomSchemeFontPrefix = "TF2StudioCustom_";
    public const string CrosshairSchemeFontKey = "TF2StudioCrosshairFont";
    public const string CustomBorderPrefix = "TF2StudioBorder_";

    private static readonly Dictionary<string, (int Order, SchemeStyleMetadata Meta)> KnownBorderStyles =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["TFFatLineBorder"] = (1, new("Paneles del HUD", "Panel estándar del HUD", "Cajas translúcidas clásicas con esquinas redondeadas.", true)),
            ["TFFatLineBorderOpaque"] = (2, new("Paneles del HUD", "Panel opaco del HUD", "Fondo sólido oscuro para paneles, medidores y tarjetas.", true)),
            ["TFFatLineBorderClearBG"] = (3, new("Paneles del HUD", "Panel transparente con marco", "Contorno redondeado con interior translúcido suave.", true)),
            ["TFFatLineBorderRedBG"] = (4, new("Paneles del HUD", "Panel equipo RED", "Cajas y encabezados del equipo RED.", true)),
            ["TFFatLineBorderBlueBG"] = (5, new("Paneles del HUD", "Panel equipo BLU", "Cajas y encabezados del equipo BLU.", true)),
            ["TFThinLineBorder"] = (6, new("Paneles del HUD", "Marco fino de marcador / torneo", "Contorno fino usado en marcadores y paneles en partida.", true)),
            ["MainMenuBGBorder"] = (10, new("Menús y tarjetas", "Marco de menú principal", "Tarjetas, avisos, listas y paneles del menú principal.", true)),
            ["ReplayDefaultBorder"] = (11, new("Menús y tarjetas", "Barra superior y avisos", "Contenedor de barra superior, cola de partida y replay.", true)),
            ["RankBorder"] = (12, new("Menús y tarjetas", "Tarjeta de rango / nivel", "Paneles de progreso competitivo, experiencia y medallas.", true)),
            ["NotificationDefault"] = (13, new("Menús y tarjetas", "Tarjeta de notificación", "Borde para notificaciones y mensajes en menú.", true)),
            ["MainMenuButtonDefault"] = (14, new("Botones", "Botón de menú (Normal)", "Estilo en reposo de los botones principales del menú.", true)),
            ["MainMenuButtonArmed"] = (15, new("Botones", "Botón de menú (Hover)", "Estilo resaltado al pasar el cursor por encima.", true)),
            ["ButtonBorder"] = (16, new("Botones", "Botón estándar redondeado", "Cajas y botones generales con esquinas suaves.", true)),
            ["ToolTipBorder"] = (17, new("Menús y tarjetas", "Borde de tooltip", "Contorno fino para cuadros emergentes e información.", true)),
            ["NoBorder"] = (99, new("Paneles del HUD", "Sin borde (transparente)", "Oculta el borde o marco alrededor del control.", true))
        };

    private static readonly HashSet<string> BuiltInTf2CustomFontPaths =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "resource/tf.ttf",
            "resource/tfd.ttf",
            "resource/tf2.ttf",
            "resource/tf2secondary.ttf",
            "resource/tf2professor.ttf",
            "resource/tf2build.ttf",
            "resource/ocra.ttf"
        };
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

    public static SchemeStyleMetadata GetBorderStyleInfo(string borderName)
    {
        var clean = borderName.Trim();
        if (KnownBorderStyles.TryGetValue(clean, out var entry))
        {
            return entry.Meta;
        }

        if (clean.StartsWith(CustomBorderPrefix, StringComparison.OrdinalIgnoreCase) ||
            clean.StartsWith("TF2Studio_", StringComparison.OrdinalIgnoreCase))
        {
            return new SchemeStyleMetadata(
                "Personalizados",
                FormatTechnicalStyleName(clean.Replace(CustomBorderPrefix, string.Empty, StringComparison.OrdinalIgnoreCase)),
                "Borde personalizado creado o duplicado desde TF2 Studio.",
                IsPrimaryStyle: true);
        }

        return new SchemeStyleMetadata(
            "Otros bordes",
            FormatTechnicalStyleName(clean),
            "Estilo de borde adicional definido en ClientScheme.res.",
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

    private static IEnumerable<VdfDocument> EnumerateEffectiveDocuments(VdfDocument? schemeDocument)
    {
        if (schemeDocument is null)
        {
            yield break;
        }

        yield return schemeDocument;

        for (var i = schemeDocument.BaseDocuments.Count - 1; i >= 0; i--)
        {
            foreach (var nested in EnumerateEffectiveDocuments(schemeDocument.BaseDocuments[i]))
            {
                yield return nested;
            }
        }
    }

    private static VdfBlockNode EnsureSectionBlock(VdfDocument schemeDocument, string sectionKey)
    {
        var root = schemeDocument.FirstRootBlock;
        if (root is null)
        {
            root = new VdfBlockNode("Scheme")
            {
                KeyQuoted = false,
                LeadingTrivia = schemeDocument.Children.Count > 0 ? "\n" : string.Empty,
                HeaderToBraceTrivia = "\n",
                TrailingTrivia = "\n"
            };
            schemeDocument.Children.Add(root);
        }

        var section = root.FindBlock(sectionKey);
        if (section is null)
        {
            section = new VdfBlockNode(sectionKey) { KeyQuoted = false };
            root.AddBlock(section);
        }

        return section;
    }

    private static VdfBlockNode? FindEffectiveSectionChildBlock(VdfDocument? schemeDocument, string sectionKey, string childKey)
    {
        foreach (var doc in EnumerateEffectiveDocuments(schemeDocument))
        {
            var found = doc.FirstRootBlock?.FindBlock(sectionKey)?.FindBlock(childKey);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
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

        var trimmedKey = rawValue.Trim();
        foreach (var doc in EnumerateEffectiveDocuments(schemeDocument))
        {
            var colorsBlock = doc.FirstRootBlock?.FindBlock("Colors");
            var lookedUp = colorsBlock?.GetPropertyValue(trimmedKey);
            if (lookedUp is not null && HudColor.TryParseRgba(lookedUp, out var resolved))
            {
                return resolved;
            }
        }

        if (string.Equals(trimmedKey, "Blank", StringComparison.OrdinalIgnoreCase))
        {
            return new HudColor(0, 0, 0, 0);
        }

        return null;
    }

    public IReadOnlyList<string> GetSchemeFontKeys(VdfDocument? schemeDocument)
    {
        var keys = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var doc in EnumerateEffectiveDocuments(schemeDocument))
        {
            var fontsBlock = doc.FirstRootBlock?.FindBlock("Fonts");
            if (fontsBlock is null)
            {
                continue;
            }

            foreach (var block in fontsBlock.Blocks)
            {
                if (!string.IsNullOrWhiteSpace(block.Key) && seen.Add(block.Key))
                {
                    keys.Add(block.Key);
                }
            }
        }

        if (keys.Count == 0)
        {
            return ["Default", "HudFontSmallBold", "HudFontMedium", "HudFontMediumBold", "HudFontBig", "HudFontGiant"];
        }

        return keys;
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

    public IReadOnlyList<string> GetPresetSchemeFontKeys(VdfDocument? schemeDocument) =>
        GetSchemeFontKeys(schemeDocument)
            .Where(k => !k.StartsWith(CustomSchemeFontPrefix, StringComparison.OrdinalIgnoreCase))
            .ToList();

    public IReadOnlyList<string> GetPresetFontFamilies(
        VdfDocument? schemeDocument,
        IReadOnlyList<ProjectCustomFont>? customFonts = null)
    {
        var excludedFamilies = new HashSet<string>(
            (customFonts ?? []).Select(f => f.FamilyName).Where(n => !string.IsNullOrWhiteSpace(n)),
            StringComparer.OrdinalIgnoreCase);

        var families = new List<string>();
        foreach (var fam in CommonFontFamilies)
        {
            if (!excludedFamilies.Contains(fam) && !families.Contains(fam, StringComparer.OrdinalIgnoreCase))
            {
                families.Add(fam);
            }
        }

        var fontsBlock = schemeDocument?.FirstRootBlock?.FindBlock("Fonts");
        if (fontsBlock is not null)
        {
            foreach (var fontBlock in fontsBlock.Blocks)
            {
                var firstSub = fontBlock.Blocks.FirstOrDefault();
                var name = firstSub?.GetPropertyValue("name")?.Trim();
                if (!string.IsNullOrWhiteSpace(name) &&
                    !excludedFamilies.Contains(name) &&
                    !families.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    families.Add(name);
                }
            }
        }

        return families;
    }

    public static bool IsBuiltInTf2FontPath(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        var normalized = relativePath.Trim().Replace('\\', '/').TrimStart('/');
        return BuiltInTf2CustomFontPaths.Contains(normalized) ||
               normalized.StartsWith("resource/linux_fonts/", StringComparison.OrdinalIgnoreCase);
    }

    public IReadOnlyList<ProjectCustomFont> GetProjectCustomFonts(
        string? projectRootDirectory,
        VdfDocument? schemeDocument,
        Func<string, string?>? familyNameResolver = null)
    {
        var byPath = new Dictionary<string, ProjectCustomFont>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in GetCustomFontFiles(schemeDocument))
        {
            var relPath = entry.RelativeFontPath.Trim().Replace('\\', '/').TrimStart('/');
            var isCustomDir = relPath.StartsWith("resource/fonts/", StringComparison.OrdinalIgnoreCase);
            var isCustomFileExt = relPath.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) ||
                                  relPath.EndsWith(".otf", StringComparison.OrdinalIgnoreCase);

            if (!isCustomDir && (IsBuiltInTf2FontPath(relPath) || !isCustomFileExt))
            {
                continue;
            }

            string? fullPath = null;
            if (!string.IsNullOrWhiteSpace(projectRootDirectory))
            {
                var candidate = Path.GetFullPath(Path.Combine(
                    projectRootDirectory,
                    relPath.Replace('/', Path.DirectorySeparatorChar)));
                if (File.Exists(candidate))
                {
                    fullPath = candidate;
                }
            }

            // En HUDs estándar sin resource/fonts/, solo incluir CustomFontFiles no nativas si el archivo existe en el proyecto o está en resource/fonts/.
            if (!isCustomDir && fullPath is null)
            {
                continue;
            }

            var familyName = !string.IsNullOrWhiteSpace(entry.DeclaredName)
                ? entry.DeclaredName.Trim()
                : (fullPath is not null ? familyNameResolver?.Invoke(fullPath)?.Trim() : null)
                  ?? Path.GetFileNameWithoutExtension(relPath);

            if (string.IsNullOrWhiteSpace(familyName))
            {
                familyName = Path.GetFileNameWithoutExtension(relPath);
            }

            byPath[relPath] = new ProjectCustomFont(familyName, relPath, fullPath, entry.Key);
        }

        if (!string.IsNullOrWhiteSpace(projectRootDirectory))
        {
            var fontsDir = Path.Combine(projectRootDirectory, "resource", "fonts");
            if (Directory.Exists(fontsDir))
            {
                foreach (var file in Directory.EnumerateFiles(fontsDir, "*.*", SearchOption.AllDirectories)
                             .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    var ext = Path.GetExtension(file);
                    if (!ext.Equals(".ttf", StringComparison.OrdinalIgnoreCase) &&
                        !ext.Equals(".otf", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var relPath = Path.GetRelativePath(projectRootDirectory, file).Replace('\\', '/');
                    if (byPath.ContainsKey(relPath))
                    {
                        continue;
                    }

                    var familyName = familyNameResolver?.Invoke(file)?.Trim();
                    if (string.IsNullOrWhiteSpace(familyName))
                    {
                        familyName = Path.GetFileNameWithoutExtension(file);
                    }

                    byPath[relPath] = new ProjectCustomFont(familyName, relPath, Path.GetFullPath(file), null);
                }
            }
        }

        return byPath.Values
            .OrderBy(f => f.FamilyName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(f => f.RelativeFontPath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public ProjectCustomFont? TryMatchProjectCustomFont(
        VdfDocument? schemeDocument,
        string? fontKeyOrFamily,
        IReadOnlyList<ProjectCustomFont> projectCustomFonts)
    {
        if (string.IsNullOrWhiteSpace(fontKeyOrFamily) || projectCustomFonts.Count == 0)
        {
            return null;
        }

        var raw = fontKeyOrFamily.Trim();
        var directMatch = projectCustomFonts.FirstOrDefault(f =>
            string.Equals(f.FamilyName, raw, StringComparison.OrdinalIgnoreCase));
        if (directMatch is not null)
        {
            return directMatch;
        }

        var metadata = ResolveFontMetadata(schemeDocument, raw);
        return projectCustomFonts.FirstOrDefault(f =>
            string.Equals(f.FamilyName, metadata.FamilyName, StringComparison.OrdinalIgnoreCase));
    }

    public Result<CustomFontImportResult> ImportCustomFont(
        string projectRootDirectory,
        string sourceFontPath,
        VdfDocument? schemeDocument,
        Func<string, string?>? familyNameResolver = null)
    {
        if (string.IsNullOrWhiteSpace(projectRootDirectory))
        {
            return Result<CustomFontImportResult>.Failure("Font.EmptyProject", "No hay un proyecto HUD activo.");
        }

        if (string.IsNullOrWhiteSpace(sourceFontPath) || !File.Exists(sourceFontPath))
        {
            return Result<CustomFontImportResult>.Failure("Font.NotFound", "El archivo de fuente seleccionado no existe.");
        }

        var ext = Path.GetExtension(sourceFontPath).ToLowerInvariant();
        if (ext != ".ttf" && ext != ".otf")
        {
            return Result<CustomFontImportResult>.Failure("Font.InvalidExtension", "Solo se admiten fuentes TrueType (.ttf) u OpenType (.otf).");
        }

        try
        {
            var resolvedFamily = familyNameResolver?.Invoke(sourceFontPath)?.Trim();
            if (string.IsNullOrWhiteSpace(resolvedFamily))
            {
                resolvedFamily = Path.GetFileNameWithoutExtension(sourceFontPath).Trim();
            }

            if (string.IsNullOrWhiteSpace(resolvedFamily))
            {
                resolvedFamily = "TF2CustomFont";
            }

            var fontsDir = Path.Combine(projectRootDirectory, "resource", "fonts");
            Directory.CreateDirectory(fontsDir);

            var destPath = ResolveOrCopyFontFile(fontsDir, sourceFontPath, ext);
            var relPath = Path.GetRelativePath(projectRootDirectory, destPath).Replace('\\', '/');

            string? assignedKey = null;
            var wasAlreadyRegistered = false;
            if (schemeDocument is not null)
            {
                var reg = RegisterCustomFontFile(schemeDocument, relPath, resolvedFamily);
                assignedKey = reg.AssignedKey;
                wasAlreadyRegistered = reg.WasAlreadyRegistered;
            }

            var customFont = new ProjectCustomFont(resolvedFamily, relPath, destPath, assignedKey);
            return Result<CustomFontImportResult>.Success(new CustomFontImportResult(customFont, wasAlreadyRegistered));
        }
        catch (Exception ex)
        {
            return Result<CustomFontImportResult>.Failure("Font.ImportFailed", $"No se pudo importar la fuente: {ex.Message}");
        }
    }

    public (bool WasAlreadyRegistered, string? AssignedKey) RegisterCustomFontFile(
        VdfDocument? schemeDocument,
        string relativeFontPath,
        string familyName)
    {
        var root = schemeDocument?.FirstRootBlock;
        if (root is null || string.IsNullOrWhiteSpace(relativeFontPath))
        {
            return (false, null);
        }

        var normalizedRel = relativeFontPath.Trim().Replace('\\', '/').TrimStart('/');
        var cleanFamily = string.IsNullOrWhiteSpace(familyName)
            ? Path.GetFileNameWithoutExtension(normalizedRel)
            : familyName.Trim();

        var customFontsBlock = root.FindBlock("CustomFontFiles");
        if (customFontsBlock is null)
        {
            customFontsBlock = new VdfBlockNode("CustomFontFiles") { KeyQuoted = false };
            root.AddBlock(customFontsBlock);
        }

        for (var i = 0; i < customFontsBlock.Children.Count; i++)
        {
            var node = customFontsBlock.Children[i];
            if (node is VdfBlockNode existingBlock)
            {
                var existingPath = existingBlock.GetPropertyValue("font")?.Trim().Replace('\\', '/').TrimStart('/');
                if (string.Equals(existingPath, normalizedRel, StringComparison.OrdinalIgnoreCase))
                {
                    existingBlock.SetProperty("font", normalizedRel);
                    existingBlock.SetProperty("name", cleanFamily);
                    return (true, existingBlock.Key);
                }
            }
            else if (node is VdfPropertyNode existingProp)
            {
                var existingPath = existingProp.Value.Trim().Replace('\\', '/').TrimStart('/');
                if (string.Equals(existingPath, normalizedRel, StringComparison.OrdinalIgnoreCase))
                {
                    var upgraded = new VdfBlockNode(existingProp.Key)
                    {
                        KeyQuoted = existingProp.KeyQuoted,
                        LeadingTrivia = existingProp.LeadingTrivia,
                        TrailingTrivia = existingProp.TrailingTrivia
                    };
                    upgraded.SetProperty("font", normalizedRel);
                    upgraded.SetProperty("name", cleanFamily);
                    customFontsBlock.Children[i] = upgraded;
                    return (true, upgraded.Key);
                }
            }
        }

        var maxNumericKey = 0;
        foreach (var node in customFontsBlock.Children)
        {
            var key = node switch
            {
                VdfPropertyNode p => p.Key,
                VdfBlockNode b => b.Key,
                _ => null
            };
            if (!string.IsNullOrWhiteSpace(key) &&
                int.TryParse(key.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) &&
                parsed > maxNumericKey)
            {
                maxNumericKey = parsed;
            }
        }

        var nextKey = (maxNumericKey + 1).ToString(CultureInfo.InvariantCulture);
        var entryBlock = new VdfBlockNode(nextKey);
        customFontsBlock.AddBlock(entryBlock);
        entryBlock.SetProperty("font", normalizedRel);
        entryBlock.SetProperty("name", cleanFamily);
        return (false, nextKey);
    }

    public string EnsureCustomSchemeFontStyle(
        VdfDocument? schemeDocument,
        string customFamilyName,
        string? referenceFontKey = null,
        int defaultTall = 16,
        int defaultWeight = 500)
    {
        var cleanFamily = string.IsNullOrWhiteSpace(customFamilyName) ? "Verdana" : customFamilyName.Trim();
        var root = schemeDocument?.FirstRootBlock;
        if (root is null)
        {
            return $"{CustomSchemeFontPrefix}{SanitizeSchemeToken(cleanFamily)}_{defaultTall}";
        }

        var fontsBlock = root.FindBlock("Fonts");
        if (fontsBlock is null)
        {
            fontsBlock = new VdfBlockNode("Fonts") { KeyQuoted = false };
            root.AddBlock(fontsBlock);
        }

        VdfBlockNode? referenceBlock = null;
        if (!string.IsNullOrWhiteSpace(referenceFontKey))
        {
            referenceBlock = fontsBlock.FindBlock(referenceFontKey.Trim());
        }

        var targetTall = Math.Clamp(defaultTall, 6, 160);
        var targetWeight = Math.Clamp(defaultWeight, 0, 1000);
        if (referenceBlock is not null)
        {
            var primary = referenceBlock.Blocks.FirstOrDefault(b => b.Key == "1")
                ?? referenceBlock.Blocks.FirstOrDefault(b => b.Key == "2")
                ?? referenceBlock.Blocks.FirstOrDefault(b => b.Key == "3")
                ?? referenceBlock.Blocks.FirstOrDefault();

            if (primary is not null)
            {
                if (int.TryParse(primary.GetPropertyValue("tall"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedTall))
                {
                    targetTall = Math.Clamp(parsedTall, 6, 160);
                }

                if (int.TryParse(primary.GetPropertyValue("weight"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedWeight))
                {
                    targetWeight = Math.Clamp(parsedWeight, 0, 1000);
                }
            }
        }

        var styleKey = $"{CustomSchemeFontPrefix}{SanitizeSchemeToken(cleanFamily)}_{targetTall}";
        var existingStyle = fontsBlock.FindBlock(styleKey);
        if (existingStyle is not null)
        {
            var existingSubBlocks = existingStyle.Blocks.ToList();
            if (existingSubBlocks.Count == 0)
            {
                var sub = new VdfBlockNode("1");
                sub.SetProperty("name", cleanFamily);
                sub.SetProperty("tall", targetTall.ToString(CultureInfo.InvariantCulture));
                sub.SetProperty("weight", targetWeight.ToString(CultureInfo.InvariantCulture));
                sub.SetProperty("additive", "0");
                sub.SetProperty("antialias", "1");
                existingStyle.AddBlock(sub);
            }
            else
            {
                foreach (var sub in existingSubBlocks)
                {
                    sub.SetProperty("name", cleanFamily);
                }
            }

            return existingStyle.Key;
        }

        VdfBlockNode createdStyle;
        if (referenceBlock is not null && referenceBlock.Blocks.Any())
        {
            createdStyle = referenceBlock.DeepClone();
            createdStyle.Key = styleKey;
            createdStyle.KeyQuoted = true;
            createdStyle.OriginalHeaderContent = null;
            createdStyle.LeadingTrivia = string.Empty;
            createdStyle.TrailingTrivia = string.Empty;
            createdStyle.HeaderToBraceTrivia = "\n";

            foreach (var sub in createdStyle.Blocks)
            {
                sub.SetProperty("name", cleanFamily);
            }
        }
        else
        {
            createdStyle = new VdfBlockNode(styleKey);
            var sub = new VdfBlockNode("1");
            sub.SetProperty("name", cleanFamily);
            sub.SetProperty("tall", targetTall.ToString(CultureInfo.InvariantCulture));
            sub.SetProperty("weight", targetWeight.ToString(CultureInfo.InvariantCulture));
            sub.SetProperty("additive", "0");
            sub.SetProperty("antialias", "1");
            createdStyle.AddBlock(sub);
        }

        fontsBlock.AddBlock(createdStyle);
        return styleKey;
    }

    private static string ResolveOrCopyFontFile(string fontsDir, string sourceFontPath, string ext)
    {
        var sourceBytes = File.ReadAllBytes(sourceFontPath);
        var sourceHash = SHA256.HashData(sourceBytes);

        foreach (var existingFile in Directory.EnumerateFiles(fontsDir, $"*{ext}", SearchOption.TopDirectoryOnly))
        {
            try
            {
                var existingBytes = File.ReadAllBytes(existingFile);
                if (existingBytes.Length == sourceBytes.Length &&
                    CryptographicOperations.FixedTimeEquals(SHA256.HashData(existingBytes), sourceHash))
                {
                    return Path.GetFullPath(existingFile);
                }
            }
            catch
            {
                // Ignorar archivos bloqueados al comparar duplicados
            }
        }

        var safeStem = SanitizeSafeFileName(Path.GetFileNameWithoutExtension(sourceFontPath));
        var candidate = Path.Combine(fontsDir, safeStem + ext);
        var suffix = 2;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(fontsDir, $"{safeStem}_{suffix++}{ext}");
        }

        File.WriteAllBytes(candidate, sourceBytes);
        return Path.GetFullPath(candidate);
    }

    private static string SanitizeSafeFileName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "custom_font";
        }

        var chars = new List<char>(raw.Length);
        var prevUnderscore = false;
        foreach (var ch in raw.Trim())
        {
            if (char.IsAsciiLetterOrDigit(ch) || ch == '-')
            {
                chars.Add(ch);
                prevUnderscore = false;
            }
            else if (!prevUnderscore)
            {
                chars.Add('_');
                prevUnderscore = true;
            }
        }

        var result = new string(chars.ToArray()).Trim('_', '-');
        return string.IsNullOrWhiteSpace(result) ? "custom_font" : result;
    }

    private static string SanitizeSchemeToken(string raw)
    {
        var token = SanitizeSafeFileName(raw).Replace('-', '_');
        return string.IsNullOrWhiteSpace(token) ? "Font" : token;
    }

    public IReadOnlyList<string> GetCustomFontFamiliesFromScheme(VdfDocument? schemeDocument) =>
        GetCustomFontFiles(schemeDocument)
            .Where(c => !IsBuiltInTf2FontPath(c.RelativeFontPath))
            .Select(c => !string.IsNullOrWhiteSpace(c.DeclaredName)
                ? c.DeclaredName!
                : Path.GetFileNameWithoutExtension(c.RelativeFontPath))
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public IReadOnlyList<CustomFontFileEntry> GetCustomFontFiles(VdfDocument? schemeDocument)
    {
        var entries = new List<CustomFontFileEntry>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var doc in EnumerateEffectiveDocuments(schemeDocument))
        {
            var customFontsBlock = doc.FirstRootBlock?.FindBlock("CustomFontFiles");
            if (customFontsBlock is null)
            {
                continue;
            }

            foreach (var node in customFontsBlock.Children)
            {
                if (node is VdfPropertyNode prop && !string.IsNullOrWhiteSpace(prop.Value))
                {
                    var norm = prop.Value.Trim().Replace('\\', '/');
                    if (seenPaths.Add(norm))
                    {
                        entries.Add(new CustomFontFileEntry(prop.Key, norm, null));
                    }
                }
                else if (node is VdfBlockNode block)
                {
                    var fontPath = block.GetPropertyValue("font");
                    if (!string.IsNullOrWhiteSpace(fontPath))
                    {
                        var norm = fontPath.Trim().Replace('\\', '/');
                        if (seenPaths.Add(norm))
                        {
                            entries.Add(new CustomFontFileEntry(
                                block.Key,
                                norm,
                                block.GetPropertyValue("name")?.Trim()));
                        }
                    }
                }
            }
        }

        return entries;
    }

    public SchemeFontMetadata ResolveFontMetadata(VdfDocument? schemeDocument, string? fontKey)
    {
        var fallbackKey = string.IsNullOrWhiteSpace(fontKey) ? "Default" : fontKey.Trim();
        var targetFontBlock = FindEffectiveSectionChildBlock(schemeDocument, "Fonts", fallbackKey);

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
        if (schemeDocument is null)
        {
            return [];
        }

        var results = new List<SchemeNamedColorEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var doc in EnumerateEffectiveDocuments(schemeDocument))
        {
            var colorsBlock = doc.FirstRootBlock?.FindBlock("Colors");
            if (colorsBlock is null)
            {
                continue;
            }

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

        var colorsBlock = EnsureSectionBlock(schemeDocument, "Colors");
        colorsBlock.SetProperty(key.Trim(), color.ToRgbaString());
        return true;
    }

    public IReadOnlyList<SchemeFontEntry> ListFonts(VdfDocument? schemeDocument)
    {
        if (schemeDocument is null)
        {
            return [];
        }

        var entries = new List<SchemeFontEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var doc in EnumerateEffectiveDocuments(schemeDocument))
        {
            var fontsBlock = doc.FirstRootBlock?.FindBlock("Fonts");
            if (fontsBlock is null)
            {
                continue;
            }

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
        }

        return entries
            .OrderBy(f => KnownFontStyles.TryGetValue(f.Name, out var info) ? info.Order : 1000)
            .ThenBy(f => f.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public int ResolveFontTall(VdfDocument? schemeDocument, string? fontKeyOrFamily, int fallbackTall = 16)
    {
        var fallback = Math.Clamp(fallbackTall, 6, 160);
        if (schemeDocument is null || string.IsNullOrWhiteSpace(fontKeyOrFamily))
        {
            return fallback;
        }

        var fontBlock = FindEffectiveSectionChildBlock(schemeDocument, "Fonts", fontKeyOrFamily.Trim());
        if (fontBlock is null)
        {
            return fallback;
        }

        var subBlock = fontBlock.Blocks.FirstOrDefault(b => b.Key == "1")
            ?? fontBlock.Blocks.FirstOrDefault(b => b.Key == "2")
            ?? fontBlock.Blocks.FirstOrDefault(b => b.Key == "3")
            ?? fontBlock.Blocks.FirstOrDefault();

        return int.TryParse(subBlock?.GetPropertyValue("tall"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? Math.Clamp(parsed, 6, 160)
            : fallback;
    }

    public bool UpdateFontTall(VdfDocument? schemeDocument, string fontName, int tall)
    {
        if (schemeDocument is null || string.IsNullOrWhiteSpace(fontName))
        {
            return false;
        }

        var cleanName = fontName.Trim();
        var fontBlock = FindEffectiveSectionChildBlock(schemeDocument, "Fonts", cleanName);
        if (fontBlock is null)
        {
            return false;
        }

        var primary = fontBlock.Blocks.FirstOrDefault(b => b.Key == "1")
            ?? fontBlock.Blocks.FirstOrDefault(b => b.Key == "2")
            ?? fontBlock.Blocks.FirstOrDefault(b => b.Key == "3")
            ?? fontBlock.Blocks.FirstOrDefault();

        var currentWeight = int.TryParse(primary?.GetPropertyValue("weight"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedWeight)
            ? parsedWeight
            : 500;
        var currentFamily = primary?.GetPropertyValue("name");
        return UpdateFontTallAndWeight(schemeDocument, cleanName, tall, currentWeight, currentFamily);
    }

    /// <summary>
    /// Crea o reutiliza una entrada dedicada por tamaño en Fonts (p. ej. BaseFont_24) clonando
    /// familia, grosor, antialias y dropshadow de la fuente base sin sobrescribir estilos compartidos.
    /// </summary>
    public string EnsureFontSizeVariant(
        VdfDocument? schemeDocument,
        string? baseFontKeyOrFamily,
        int targetTall,
        string? preferredFamily = null)
    {
        var clampedTall = Math.Clamp(targetTall, 6, 160);
        var cleanBase = string.IsNullOrWhiteSpace(baseFontKeyOrFamily) ? "Default" : baseFontKeyOrFamily.Trim();
        var root = schemeDocument?.FirstRootBlock;
        if (root is null)
        {
            return $"{StripTrailingSizeSuffix(cleanBase)}_{clampedTall}";
        }

        var fontsBlock = EnsureSectionBlock(schemeDocument!, "Fonts");
        var templateBlock = FindEffectiveSectionChildBlock(schemeDocument, "Fonts", cleanBase)
            ?? FindEffectiveSectionChildBlock(schemeDocument, "Fonts", "HudFontMediumBold")
            ?? FindEffectiveSectionChildBlock(schemeDocument, "Fonts", "Default");

        var resolvedFamily = preferredFamily?.Trim();
        if (string.IsNullOrWhiteSpace(resolvedFamily) && templateBlock is not null)
        {
            var templatePrimary = templateBlock.Blocks.FirstOrDefault(b => b.Key == "1")
                ?? templateBlock.Blocks.FirstOrDefault(b => b.Key == "2")
                ?? templateBlock.Blocks.FirstOrDefault();
            resolvedFamily = templatePrimary?.GetPropertyValue("name")?.Trim();
        }

        if (string.IsNullOrWhiteSpace(resolvedFamily))
        {
            resolvedFamily = !string.IsNullOrWhiteSpace(cleanBase) && !cleanBase.StartsWith("HudFont", StringComparison.OrdinalIgnoreCase)
                ? cleanBase
                : "Verdana";
        }

        string stem;
        if (!string.IsNullOrWhiteSpace(preferredFamily) &&
            cleanBase.StartsWith(CustomSchemeFontPrefix, StringComparison.OrdinalIgnoreCase))
        {
            stem = $"{CustomSchemeFontPrefix}{SanitizeSchemeToken(preferredFamily)}";
        }
        else
        {
            var stripped = StripTrailingSizeSuffix(cleanBase);
            stem = string.IsNullOrWhiteSpace(stripped)
                ? $"TF2StudioFont_{SanitizeSchemeToken(resolvedFamily)}"
                : SanitizeSchemeToken(stripped);
        }

        var variantKey = $"{stem}_{clampedTall}";
        var existing = fontsBlock.FindBlock(variantKey);
        if (existing is not null)
        {
            var existingWeight = ResolveFontWeightFromBlock(existing, 500);
            UpdateFontTallAndWeight(schemeDocument, variantKey, clampedTall, existingWeight, preferredFamily);
            return existing.Key;
        }

        VdfBlockNode created;
        if (templateBlock is not null && templateBlock.Blocks.Any())
        {
            created = templateBlock.DeepClone();
            created.Key = variantKey;
            created.KeyQuoted = true;
            created.OriginalHeaderContent = null;
            created.LeadingTrivia = string.Empty;
            created.TrailingTrivia = string.Empty;
            created.HeaderToBraceTrivia = "\n";
        }
        else
        {
            created = new VdfBlockNode(variantKey);
            var sub = new VdfBlockNode("1");
            sub.SetProperty("name", resolvedFamily);
            sub.SetProperty("tall", clampedTall.ToString(CultureInfo.InvariantCulture));
            sub.SetProperty("weight", "500");
            sub.SetProperty("additive", "0");
            sub.SetProperty("antialias", "1");
            created.AddBlock(sub);
        }

        fontsBlock.AddBlock(created);
        var clonedWeight = ResolveFontWeightFromBlock(created, 500);
        UpdateFontTallAndWeight(schemeDocument, variantKey, clampedTall, clonedWeight, resolvedFamily);
        return variantKey;
    }

    private static string StripTrailingSizeSuffix(string fontKey)
    {
        var lastUnderscore = fontKey.LastIndexOf('_');
        if (lastUnderscore > 0 && lastUnderscore < fontKey.Length - 1)
        {
            var suffix = fontKey[(lastUnderscore + 1)..];
            if (int.TryParse(suffix, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
            {
                return fontKey[..lastUnderscore];
            }
        }

        return fontKey;
    }

    private static int ResolveFontWeightFromBlock(VdfBlockNode fontBlock, int fallback)
    {
        var primary = fontBlock.Blocks.FirstOrDefault(b => b.Key == "1")
            ?? fontBlock.Blocks.FirstOrDefault(b => b.Key == "2")
            ?? fontBlock.Blocks.FirstOrDefault();
        return int.TryParse(primary?.GetPropertyValue("weight"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var w)
            ? Math.Clamp(w, 0, 1000)
            : fallback;
    }

    public string EnsureCrosshairFontStyle(
        VdfDocument schemeDocument,
        string? sourceFontOrFamily,
        int size,
        string? glyphText = null,
        string? projectRootDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(schemeDocument);

        var clampedTall = Math.Clamp(size, 8, 128);
        var requested = string.IsNullOrWhiteSpace(sourceFontOrFamily)
            ? "HudFontMediumBold"
            : sourceFontOrFamily.Trim();
        var effectiveGlyph = string.IsNullOrWhiteSpace(glyphText) ? "+" : glyphText;

        var resolvedFamily = "TF2 Secondary";
        var resolvedWeight = "700";

        var sourceBlock = FindEffectiveSectionChildBlock(schemeDocument, "Fonts", requested);
        if (sourceBlock is not null)
        {
            var sourceSub = sourceBlock.Blocks.FirstOrDefault(b => b.Key == "1")
                ?? sourceBlock.Blocks.FirstOrDefault(b => b.Key == "2")
                ?? sourceBlock.Blocks.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(sourceSub?.GetPropertyValue("name")))
            {
                resolvedFamily = sourceSub.GetPropertyValue("name")!.Trim();
            }

            if (int.TryParse(sourceSub?.GetPropertyValue("weight"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var w) && w > 0)
            {
                resolvedWeight = w.ToString(CultureInfo.InvariantCulture);
            }
        }
        else if (!requested.StartsWith("HudFont", StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(requested, "Default", StringComparison.OrdinalIgnoreCase))
        {
            resolvedFamily = requested;
        }

        resolvedFamily = EnsureCrosshairSymbolCapableFamily(
            schemeDocument,
            resolvedFamily,
            effectiveGlyph,
            projectRootDirectory);

        var fontsBlock = EnsureSectionBlock(schemeDocument, "Fonts");
        var crosshairBlock = fontsBlock.FindBlock(CrosshairSchemeFontKey);
        if (crosshairBlock is null)
        {
            crosshairBlock = new VdfBlockNode(CrosshairSchemeFontKey);
            fontsBlock.AddBlock(crosshairBlock);
        }

        crosshairBlock.Children.RemoveAll(c => c is VdfBlockNode b && !string.Equals(b.Key, "1", StringComparison.OrdinalIgnoreCase));
        var entry = crosshairBlock.FindBlock("1");
        if (entry is null)
        {
            entry = new VdfBlockNode("1");
            crosshairBlock.AddBlock(entry);
        }

        entry.SetProperty("name", resolvedFamily);
        entry.SetProperty("tall", clampedTall.ToString(CultureInfo.InvariantCulture));
        entry.SetProperty("weight", resolvedWeight);
        entry.SetProperty("additive", "0");
        entry.SetProperty("antialias", "1");
        entry.RemoveProperty("range");

        return CrosshairSchemeFontKey;
    }

    private string EnsureCrosshairSymbolCapableFamily(
        VdfDocument schemeDocument,
        string resolvedFamily,
        string glyphText,
        string? projectRootDirectory)
    {
        var requiresExtendedUnicodeSymbol = glyphText.EnumerateRunes().Any(r => r.Value > 0x00FF);

        // Si el estilo de origen hereda una fuente personalizada (.ttf/.otf), validar su tabla cmap
        // para no quedar con el glifo vacío (.notdef) en TF2 (p. ej. Minecrafter Alt carece de '+' y '⊕').
        var matchingCustom = GetCustomFontFiles(schemeDocument).FirstOrDefault(c =>
            !IsBuiltInTf2FontPath(c.RelativeFontPath) &&
            (string.Equals(c.DeclaredName?.Trim(), resolvedFamily, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(Path.GetFileNameWithoutExtension(c.RelativeFontPath), resolvedFamily, StringComparison.OrdinalIgnoreCase)));

        if (matchingCustom is not null)
        {
            var supportsAll = false;
            if (!string.IsNullOrWhiteSpace(projectRootDirectory))
            {
                var relPath = matchingCustom.RelativeFontPath.Trim().Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
                var fontPath = Path.Combine(projectRootDirectory, relPath);
                if (File.Exists(fontPath))
                {
                    supportsAll = TtfGlyphSupportHelper.SupportsAllCharacters(fontPath, glyphText);
                }
            }

            if (!supportsAll)
            {
                return requiresExtendedUnicodeSymbol ? "Segoe UI Symbol" : "Verdana";
            }

            return resolvedFamily;
        }

        if (requiresExtendedUnicodeSymbol)
        {
            return "Segoe UI Symbol";
        }

        return resolvedFamily;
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

        var cleanName = fontName.Trim();
        var fontsBlock = EnsureSectionBlock(schemeDocument, "Fonts");
        var fontBlock = fontsBlock.FindBlock(cleanName);
        if (fontBlock is null)
        {
            var baseFontBlock = FindEffectiveSectionChildBlock(schemeDocument, "Fonts", cleanName);
            if (baseFontBlock is null)
            {
                return false;
            }

            fontBlock = baseFontBlock.DeepClone();
            fontBlock.OriginalHeaderContent = null;
            fontsBlock.AddBlock(fontBlock);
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
                        if (string.Equals(resolutionEntry.GetPropertyValue("bitmap")?.Trim(), "1", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        var updatedAny = false;
                        foreach (var nameProp in resolutionEntry.Properties
                                     .Where(p => string.Equals(p.Key, "name", StringComparison.OrdinalIgnoreCase)))
                        {
                            var cond = nameProp.Condition;
                            if (!string.IsNullOrWhiteSpace(cond) &&
                                (cond.Contains("$OSX", StringComparison.OrdinalIgnoreCase) && !cond.Contains("!$", StringComparison.OrdinalIgnoreCase) ||
                                 cond.Contains("$LINUX", StringComparison.OrdinalIgnoreCase) && !cond.Contains("!$", StringComparison.OrdinalIgnoreCase) ||
                                 cond.Contains("$X360", StringComparison.OrdinalIgnoreCase) && !cond.Contains("!$", StringComparison.OrdinalIgnoreCase) ||
                                 cond.Contains("$POSIX", StringComparison.OrdinalIgnoreCase) && !cond.Contains("!$", StringComparison.OrdinalIgnoreCase)))
                            {
                                continue;
                            }

                            if (!string.Equals(nameProp.Value, cleanFamily, StringComparison.Ordinal))
                            {
                                nameProp.Value = cleanFamily;
                                nameProp.IsModified = true;
                            }

                            updatedAny = true;
                        }

                        if (!updatedAny && resolutionEntry.FindProperty("name") is not null)
                        {
                            resolutionEntry.SetProperty("name", cleanFamily);
                        }
                    }
                }
            }

            var customFamilies = GetCustomFontFamiliesFromScheme(schemeDocument);
            if (customFamilies.Contains(cleanFamily, StringComparer.OrdinalIgnoreCase))
            {
                EnsureCustomSchemeFontStyle(schemeDocument, cleanFamily, "Default");
            }
        }
    }

    public IReadOnlyList<string> ListBorderNames(VdfDocument? schemeDocument)
    {
        var names = new List<string> { "NoBorder" };
        var seen = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);

        foreach (var entry in ListBorders(schemeDocument))
        {
            if (seen.Add(entry.Name))
            {
                names.Add(entry.Name);
            }
        }

        if (names.Count == 1)
        {
            names.AddRange(["TFFatLineBorder", "TFFatLineBorderOpaque", "TFThinLineBorder", "MainMenuBGBorder", "ReplayDefaultBorder"]);
        }

        return names;
    }

    public IReadOnlyList<SchemeBorderEntry> ListBorders(VdfDocument? schemeDocument)
    {
        if (schemeDocument is null)
        {
            return [];
        }

        var entries = new List<SchemeBorderEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var doc in EnumerateEffectiveDocuments(schemeDocument))
        {
            var bordersBlock = doc.FirstRootBlock?.FindBlock("Borders");
            if (bordersBlock is null)
            {
                continue;
            }

            foreach (var borderBlock in bordersBlock.Blocks)
            {
                var key = borderBlock.Key?.Trim();
                if (string.IsNullOrWhiteSpace(key) || !seen.Add(key))
                {
                    continue;
                }

                entries.Add(ParseBorderEntry(schemeDocument, key, borderBlock));
            }
        }

        return entries
            .OrderBy(b => KnownBorderStyles.TryGetValue(b.Name, out var info) ? info.Order : 1000)
            .ThenBy(b => b.IsPrimaryStyle ? 0 : 1)
            .ThenBy(b => b.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public bool UpdateBorder(
        VdfDocument? schemeDocument,
        string borderName,
        SchemeBorderUpdateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (schemeDocument is null || string.IsNullOrWhiteSpace(borderName))
        {
            return false;
        }

        var cleanName = borderName.Trim();
        var bordersBlock = EnsureSectionBlock(schemeDocument, "Borders");
        var borderBlock = bordersBlock.FindBlock(cleanName);
        if (borderBlock is null)
        {
            var baseBorder = FindEffectiveSectionChildBlock(schemeDocument, "Borders", cleanName);
            borderBlock = baseBorder is not null ? baseBorder.DeepClone() : new VdfBlockNode(cleanName);
            borderBlock.Key = cleanName;
            borderBlock.OriginalHeaderContent = null;
            bordersBlock.AddBlock(borderBlock);
        }

        var inset = string.IsNullOrWhiteSpace(request.InsetRaw) ? "0 0 0 0" : request.InsetRaw.Trim();
        borderBlock.SetProperty("inset", inset);
        borderBlock.SetProperty("backgroundtype", request.RoundedCorners ? "2" : "0");

        if (request.StyleKind == SchemeBorderStyleKind.ScalableImage)
        {
            RemoveBorderSideBlocks(borderBlock);
            borderBlock.RemoveProperty("backgroundcolor");
            borderBlock.RemoveProperty("fillcolor");

            borderBlock.SetProperty("bordertype", "scalable_image");
            var image = string.IsNullOrWhiteSpace(request.ImageName) ? "White" : request.ImageName.Trim();
            borderBlock.SetProperty("image", image);

            if (!string.IsNullOrWhiteSpace(request.FillOrTintColorRaw))
            {
                borderBlock.SetProperty("color", request.FillOrTintColorRaw.Trim());
            }
            else
            {
                borderBlock.RemoveProperty("color");
            }

            var srcCorner = Math.Clamp(request.SrcCornerSize, 1, 128).ToString(CultureInfo.InvariantCulture);
            var drawCorner = Math.Clamp(request.DrawCornerSize, 1, 128).ToString(CultureInfo.InvariantCulture);
            borderBlock.SetProperty("src_corner_width", srcCorner);
            borderBlock.SetProperty("src_corner_height", srcCorner);
            borderBlock.SetProperty("draw_corner_width", drawCorner);
            borderBlock.SetProperty("draw_corner_height", drawCorner);
            return true;
        }

        borderBlock.RemoveProperty("bordertype");
        borderBlock.RemoveProperty("image");
        borderBlock.RemoveProperty("drawColor");
        borderBlock.RemoveProperty("src_corner_width");
        borderBlock.RemoveProperty("src_corner_height");
        borderBlock.RemoveProperty("draw_corner_width");
        borderBlock.RemoveProperty("draw_corner_height");

        if (request.StyleKind == SchemeBorderStyleKind.SolidOrRounded)
        {
            var fillRaw = request.FillOrTintColorRaw?.Trim();
            if (!string.IsNullOrWhiteSpace(fillRaw))
            {
                borderBlock.SetProperty("backgroundcolor", fillRaw);
                borderBlock.SetProperty("color", fillRaw);
            }
            else
            {
                borderBlock.RemoveProperty("backgroundcolor");
                borderBlock.RemoveProperty("color");
            }

            var outlineRaw = request.OutlineColorRaw?.Trim();
            if (!string.IsNullOrWhiteSpace(outlineRaw) &&
                !string.Equals(outlineRaw, "Blank", StringComparison.OrdinalIgnoreCase) &&
                request.Thickness > 0)
            {
                WriteBorderSideBlocks(borderBlock, outlineRaw, request.Thickness);
            }
            else
            {
                RemoveBorderSideBlocks(borderBlock);
            }

            return true;
        }

        // LineSides: contorno clásico de 4 lados Left/Right/Top/Bottom (con relleno opcional)
        borderBlock.RemoveProperty("fillcolor");
        borderBlock.RemoveProperty("color");
        if (!string.IsNullOrWhiteSpace(request.FillOrTintColorRaw) &&
            !string.Equals(request.FillOrTintColorRaw.Trim(), "Blank", StringComparison.OrdinalIgnoreCase))
        {
            borderBlock.SetProperty("backgroundcolor", request.FillOrTintColorRaw.Trim());
        }
        else
        {
            borderBlock.RemoveProperty("backgroundcolor");
        }

        var lineColor = string.IsNullOrWhiteSpace(request.OutlineColorRaw)
            ? "235 226 202 255"
            : request.OutlineColorRaw.Trim();
        WriteBorderSideBlocks(borderBlock, lineColor, Math.Max(1, request.Thickness));
        return true;
    }

    public Result<SchemeBorderEntry> CreateOrDuplicateBorder(
        VdfDocument? schemeDocument,
        string? requestedName = null,
        string? sourceBorderToDuplicate = null)
    {
        if (schemeDocument is null)
        {
            return Result<SchemeBorderEntry>.Failure("Scheme.Null", "No hay documento ClientScheme.res cargado.");
        }

        var existingNames = new HashSet<string>(
            ListBorders(schemeDocument).Select(b => b.Name),
            StringComparer.OrdinalIgnoreCase);

        var candidate = SanitizeBorderName(requestedName, sourceBorderToDuplicate);
        var uniqueName = candidate;
        var suffix = 2;
        while (existingNames.Contains(uniqueName) || string.Equals(uniqueName, "NoBorder", StringComparison.OrdinalIgnoreCase))
        {
            uniqueName = $"{candidate}_{suffix++}";
        }

        var bordersBlock = EnsureSectionBlock(schemeDocument, "Borders");
        VdfBlockNode newBlock;

        var sourceBlock = !string.IsNullOrWhiteSpace(sourceBorderToDuplicate)
            ? FindEffectiveSectionChildBlock(schemeDocument, "Borders", sourceBorderToDuplicate.Trim())
            : null;
        if (sourceBlock is not null)
        {
            newBlock = sourceBlock.DeepClone();
            newBlock.Key = uniqueName;
            newBlock.KeyQuoted = true;
            newBlock.OriginalHeaderContent = null;
            newBlock.LeadingTrivia = string.Empty;
            newBlock.TrailingTrivia = string.Empty;
            newBlock.HeaderToBraceTrivia = "\n";
        }
        else
        {
            newBlock = new VdfBlockNode(uniqueName);
            newBlock.SetProperty("inset", "0 0 0 0");
            newBlock.SetProperty("backgroundtype", "2");
            newBlock.SetProperty("backgroundcolor", "38 35 34 220");
            WriteBorderSideBlocks(newBlock, "235 226 202 255", 1);
        }

        bordersBlock.AddBlock(newBlock);
        return Result<SchemeBorderEntry>.Success(ParseBorderEntry(schemeDocument, uniqueName, newBlock));
    }

    private SchemeBorderEntry ParseBorderEntry(
        VdfDocument schemeDocument,
        string name,
        VdfBlockNode borderBlock)
    {
        var bgType = int.TryParse(borderBlock.GetPropertyValue("backgroundtype")?.Trim(), out var parsedBg)
            ? parsedBg
            : 0;
        var borderType = borderBlock.GetPropertyValue("bordertype")?.Trim() ?? string.Empty;
        var imageName = borderBlock.GetPropertyValue("image")?.Trim() ?? string.Empty;
        var insetRaw = borderBlock.GetPropertyValue("inset")?.Trim();
        if (string.IsNullOrWhiteSpace(insetRaw))
        {
            insetRaw = "0 0 0 0";
        }

        var fillRaw = borderBlock.GetPropertyValue("backgroundcolor")
            ?? borderBlock.GetPropertyValue("fillcolor")
            ?? borderBlock.GetPropertyValue("drawColor")
            ?? borderBlock.GetPropertyValue("color")
            ?? string.Empty;
        fillRaw = fillRaw.Trim();

        var resolvedFill = ResolveColor(schemeDocument, fillRaw)
            ?? (string.IsNullOrWhiteSpace(fillRaw) ? new HudColor(46, 43, 42, 0) : new HudColor(235, 226, 202, 255));

        var sideBlocks = new[] { "Left", "Right", "Top", "Bottom" }
            .Select(side => borderBlock.FindBlock(side))
            .Where(b => b is not null)
            .Cast<VdfBlockNode>()
            .ToList();

        var thickness = sideBlocks.Count > 0
            ? Math.Clamp(sideBlocks.Max(s => s.Blocks.Count()), 1, 8)
            : 0;

        var firstSideColor = sideBlocks
            .SelectMany(s => s.Blocks)
            .Select(line => line.GetPropertyValue("color"))
            .FirstOrDefault(c => !string.IsNullOrWhiteSpace(c))?.Trim() ?? string.Empty;

        var resolvedOutline = ResolveColor(schemeDocument, firstSideColor)
            ?? (sideBlocks.Count > 0 ? new HudColor(235, 226, 202, 255) : new HudColor(0, 0, 0, 0));

        var srcCornerW = ParseCornerDimension(borderBlock.GetPropertyValue("src_corner_width"));
        var srcCornerH = ParseCornerDimension(borderBlock.GetPropertyValue("src_corner_height"));
        var drawCornerW = ParseCornerDimension(borderBlock.GetPropertyValue("draw_corner_width"));
        var drawCornerH = ParseCornerDimension(borderBlock.GetPropertyValue("draw_corner_height"));

        SchemeBorderStyleKind styleKind;
        if (string.Equals(borderType, "scalable_image", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(borderType, "image", StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrWhiteSpace(imageName))
        {
            styleKind = SchemeBorderStyleKind.ScalableImage;
        }
        else if (sideBlocks.Count > 0 && string.IsNullOrWhiteSpace(borderBlock.GetPropertyValue("backgroundcolor")) &&
                 string.IsNullOrWhiteSpace(borderBlock.GetPropertyValue("fillcolor")))
        {
            styleKind = SchemeBorderStyleKind.LineSides;
        }
        else
        {
            styleKind = SchemeBorderStyleKind.SolidOrRounded;
        }

        var meta = GetBorderStyleInfo(name);
        return new SchemeBorderEntry(
            name,
            styleKind,
            bgType,
            fillRaw,
            resolvedFill,
            firstSideColor,
            resolvedOutline,
            thickness,
            insetRaw,
            imageName,
            srcCornerW > 0 ? srcCornerW : 23,
            srcCornerH > 0 ? srcCornerH : 23,
            drawCornerW > 0 ? drawCornerW : 8,
            drawCornerH > 0 ? drawCornerH : 8,
            meta.IsPrimaryStyle,
            meta.DisplayName,
            meta.Description,
            meta.Category);
    }

    private static string SanitizeBorderName(string? requestedName, string? sourceBorderToDuplicate)
    {
        if (!string.IsNullOrWhiteSpace(requestedName))
        {
            var token = SanitizeSchemeToken(requestedName);
            return string.IsNullOrWhiteSpace(token) ? $"{CustomBorderPrefix}1" : token;
        }

        if (!string.IsNullOrWhiteSpace(sourceBorderToDuplicate))
        {
            var baseToken = SanitizeSchemeToken(sourceBorderToDuplicate);
            return $"{baseToken}_Copia";
        }

        return $"{CustomBorderPrefix}1";
    }

    private static void RemoveBorderSideBlocks(VdfBlockNode borderBlock)
    {
        foreach (var side in new[] { "Left", "Right", "Top", "Bottom" })
        {
            borderBlock.RemoveBlock(side);
        }
    }

    private static void WriteBorderSideBlocks(VdfBlockNode borderBlock, string lineColor, int thickness)
    {
        RemoveBorderSideBlocks(borderBlock);
        var clamped = Math.Clamp(thickness, 1, 8);
        foreach (var side in new[] { "Left", "Right", "Top", "Bottom" })
        {
            var sideBlock = new VdfBlockNode(side) { KeyQuoted = false };
            borderBlock.AddBlock(sideBlock);
            for (var i = 1; i <= clamped; i++)
            {
                var lineBlock = new VdfBlockNode(i.ToString(CultureInfo.InvariantCulture));
                sideBlock.AddBlock(lineBlock);
                lineBlock.SetProperty("color", lineColor);
                lineBlock.SetProperty("offset", "0 0");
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

        var borderBlock = FindEffectiveSectionChildBlock(schemeDocument, "Borders", borderName.Trim());
        if (borderBlock is null)
        {
            return new BorderPreviewInfo(true, new HudColor(180, 170, 150, 220), 1, false, null);
        }

        var bgType = borderBlock.GetPropertyValue("backgroundtype");
        var isRounded = string.Equals(bgType?.Trim(), "2", StringComparison.Ordinal);
        var image = borderBlock.GetPropertyValue("image")?.Trim();
        var drawColor = (borderBlock.GetPropertyValue("drawColor")
            ?? borderBlock.GetPropertyValue("color"))?.Trim();
        var fillRaw = (borderBlock.GetPropertyValue("backgroundcolor")
            ?? borderBlock.GetPropertyValue("fillcolor"))?.Trim();
        var borderType = borderBlock.GetPropertyValue("bordertype")?.Trim();
        var isScalableImage = string.Equals(borderType, "scalable_image", StringComparison.OrdinalIgnoreCase) &&
                              !string.IsNullOrWhiteSpace(image);
        var insetRaw = borderBlock.GetPropertyValue("inset")?.Trim() ?? "0 0 0 0";

        var srcCornerW = ParseCornerDimension(borderBlock.GetPropertyValue("src_corner_width"));
        var srcCornerH = ParseCornerDimension(borderBlock.GetPropertyValue("src_corner_height"));
        var drawCornerW = ParseCornerDimension(borderBlock.GetPropertyValue("draw_corner_width"));
        var drawCornerH = ParseCornerDimension(borderBlock.GetPropertyValue("draw_corner_height"));

        var isWhiteTintImage = string.Equals(image, "White", StringComparison.OrdinalIgnoreCase);
        var resolvedBgColor = ResolveColor(schemeDocument, fillRaw)
            ?? (isWhiteTintImage ? ResolveColor(schemeDocument, drawColor) : null);

        var leftBlock = borderBlock.FindBlock("Left");
        if (leftBlock is not null)
        {
            var thickness = Math.Clamp(leftBlock.Blocks.Count(), 1, 8);
            var firstLineColor = leftBlock.Blocks.FirstOrDefault()?.GetPropertyValue("color");
            var resolvedColor = ResolveColor(schemeDocument, firstLineColor) ?? new HudColor(235, 226, 202, 255);
            return new BorderPreviewInfo(
                true, resolvedColor, thickness, isRounded, isWhiteTintImage ? null : image, drawColor,
                !isWhiteTintImage && isScalableImage, srcCornerW, srcCornerH, drawCornerW, drawCornerH,
                resolvedBgColor, insetRaw);
        }

        var tintOrFallbackColor = ResolveColor(schemeDocument, drawColor)
            ?? resolvedBgColor
            ?? new HudColor(200, 190, 170, 220);
        return new BorderPreviewInfo(
            true,
            isWhiteTintImage ? new HudColor(0, 0, 0, 0) : tintOrFallbackColor,
            isWhiteTintImage ? 0 : 2,
            isRounded,
            isWhiteTintImage ? null : image,
            drawColor,
            !isWhiteTintImage && isScalableImage,
            srcCornerW,
            srcCornerH,
            drawCornerW,
            drawCornerH,
            resolvedBgColor,
            insetRaw);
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

