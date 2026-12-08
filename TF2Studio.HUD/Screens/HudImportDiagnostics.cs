using System.Text.RegularExpressions;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Screens;

public sealed record HudDiagnosticNotice(
    string Code,
    string Title,
    string Message,
    string? SourcePath = null);

public sealed record HudProjectDiagnosticsReport(
    bool HasInfoVdf,
    string? InfoVdfUiVersion,
    IReadOnlyList<string> CustomAnimationFiles,
    IReadOnlyList<string> CustomSubfolders,
    IReadOnlyList<string> ReferencedAnimationEvents,
    IReadOnlyList<HudDiagnosticNotice> Notices);

/// <summary>
/// Inspecciona proyectos HUD de terceros (ToonHUD, budhud, ahud, etc.) generando avisos informativos
/// no bloqueantes sobre animaciones personalizadas, carpetas extra e info.vdf comunitario.
/// </summary>
public static partial class HudImportDiagnostics
{
    private static readonly HashSet<string> StandardResourceUiSubfolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "build_menu",
        "build_menu_360",
        "destroy_menu",
        "disguise_menu",
        "disguise_menu_360",
        "econ",
        "matchmaking",
        "replay",
        "training"
    };

    private static readonly HashSet<string> StandardHudAnimationFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "scripts/hudanimations.txt",
        "scripts/hudanimations_tf.txt",
        "scripts/hudanimations_manifest.txt"
    };

    [GeneratedRegex(@"^\s*event\s+([A-Za-z0-9_.\-]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex AnimationEventRegex();

    [GeneratedRegex(@"^\s*animate\s+([A-Za-z0-9_.\-]+)\s+", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex AnimationAnimateTargetRegex();

    public static HudProjectDiagnosticsReport InspectProject(string? projectRootDirectory, VdfParser? parser = null)
    {
        if (string.IsNullOrWhiteSpace(projectRootDirectory) || !Directory.Exists(projectRootDirectory))
        {
            return new HudProjectDiagnosticsReport(false, null, [], [], [], []);
        }

        var fullRoot = Path.GetFullPath(projectRootDirectory);
        parser ??= new VdfParser();

        var notices = new List<HudDiagnosticNotice>();
        var customAnimationFiles = new List<string>();
        var customSubfolders = new List<string>();
        var animationEvents = new List<string>();

        // 1. Inspección tolerante de info.vdf
        var (hasInfoVdf, uiVersion) = InspectInfoVdf(fullRoot, parser, notices);

        // 2. Detección de animaciones personalizadas en scripts/hudanimations_*.txt y manifest
        InspectHudAnimations(fullRoot, customAnimationFiles, animationEvents, notices);

        // 3. Carpetas extra comunitarias (customizations/, subcarpetas variantes en resource/ui/)
        InspectCommunityFolders(fullRoot, customSubfolders, notices);

        // 4. Uso de #base en resource/clientscheme.res
        InspectClientSchemeDirectives(fullRoot, parser, notices);

        return new HudProjectDiagnosticsReport(
            HasInfoVdf: hasInfoVdf,
            InfoVdfUiVersion: uiVersion,
            CustomAnimationFiles: customAnimationFiles,
            CustomSubfolders: customSubfolders,
            ReferencedAnimationEvents: animationEvents,
            Notices: notices);
    }

    public static void AppendScreenAnimationNotices(HudScreenDocument screenDocument, string? projectRootDirectory)
    {
        ArgumentNullException.ThrowIfNull(screenDocument);

        if (string.IsNullOrWhiteSpace(projectRootDirectory) || !Directory.Exists(projectRootDirectory))
        {
            return;
        }

        var animFiles = EnumerateCustomAnimationFiles(Path.GetFullPath(projectRootDirectory));
        if (animFiles.Count == 0 || screenDocument.Elements.Count == 0)
        {
            return;
        }

        var elementIds = screenDocument.Elements
            .SelectMany(e => new[] { e.Id, e.FieldName })
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (elementIds.Count == 0)
        {
            return;
        }

        var matchedFiles = new List<string>();
        var matchedControls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var filePath in animFiles)
        {
            try
            {
                var relPath = Path.GetRelativePath(projectRootDirectory, filePath).Replace('\\', '/');
                var touchedThisFile = false;
                foreach (var line in File.ReadLines(filePath))
                {
                    var match = AnimationAnimateTargetRegex().Match(line);
                    if (!match.Success)
                    {
                        continue;
                    }

                    var target = match.Groups[1].Value;
                    if (elementIds.Contains(target))
                    {
                        touchedThisFile = true;
                        matchedControls.Add(target);
                    }
                }

                if (touchedThisFile)
                {
                    matchedFiles.Add(relPath);
                }
            }
            catch
            {
                // Ignorar errores de lectura no bloqueantes en scripts externos.
            }
        }

        if (matchedFiles.Count > 0)
        {
            var targetsPreview = string.Join(", ", matchedControls.Take(4));
            var filesPreview = string.Join(", ", matchedFiles.Take(3));
            var msg = $"Animaciones personalizadas ({filesPreview}) referencian controles de esta pantalla ({targetsPreview}); se conservarán intactas al guardar.";
            if (!screenDocument.Warnings.Contains(msg, StringComparer.Ordinal))
            {
                screenDocument.Warnings.Add(msg);
            }
        }
    }

    public static string? ExtractUiVersionFromInfoVdf(VdfDocument infoDoc)
    {
        ArgumentNullException.ThrowIfNull(infoDoc);

        foreach (var block in infoDoc.Children.OfType<VdfBlockNode>())
        {
            var version = block.GetPropertyValue("ui_version");
            if (!string.IsNullOrWhiteSpace(version))
            {
                return version.Trim();
            }
        }

        var topProp = infoDoc.Children.OfType<VdfPropertyNode>()
            .FirstOrDefault(p => string.Equals(p.Key, "ui_version", StringComparison.OrdinalIgnoreCase));
        return topProp is not null && !string.IsNullOrWhiteSpace(topProp.Value)
            ? topProp.Value.Trim()
            : null;
    }

    private static (bool HasInfoVdf, string? UiVersion) InspectInfoVdf(
        string fullRoot,
        VdfParser parser,
        List<HudDiagnosticNotice> notices)
    {
        var infoVdfPath = Path.Combine(fullRoot, "info.vdf");
        if (!File.Exists(infoVdfPath))
        {
            notices.Add(new HudDiagnosticNotice(
                "Import.MissingInfoVdf",
                "Sin info.vdf",
                "El HUD no incluye 'info.vdf' en la raíz. Puedes editarlo normalmente, aunque deberás añadir '\"ui_version\" \"3\"' antes de exportar a TF2.",
                "info.vdf"));
            return (false, null);
        }

        try
        {
            var content = File.ReadAllText(infoVdfPath);
            var doc = parser.Parse(content);
            var uiVersion = ExtractUiVersionFromInfoVdf(doc);

            if (string.IsNullOrWhiteSpace(uiVersion))
            {
                notices.Add(new HudDiagnosticNotice(
                    "Import.InfoVdfPartial",
                    "info.vdf sin ui_version",
                    "Se detectó 'info.vdf' con formato comunitario sin clave 'ui_version'. El HUD se abrió correctamente y requiere '\"ui_version\" \"3\"' solo al exportar.",
                    "info.vdf"));
            }
            else if (!string.Equals(uiVersion, "3", StringComparison.Ordinal))
            {
                notices.Add(new HudDiagnosticNotice(
                    "Import.InfoVdfLegacyVersion",
                    $"info.vdf con ui_version \"{uiVersion}\"",
                    $"El archivo 'info.vdf' declara ui_version \"{uiVersion}\". TF2 actual requiere \"3\" para exportar, pero puedes editar el proyecto sin restricciones.",
                    "info.vdf"));
            }

            return (true, uiVersion);
        }
        catch (Exception ex)
        {
            notices.Add(new HudDiagnosticNotice(
                "Import.InfoVdfParseWarning",
                "Formato no estándar en info.vdf",
                $"Se encontró un formato inusual en 'info.vdf' ({ex.Message}); el HUD permanece editable.",
                "info.vdf"));
            return (true, null);
        }
    }

    private static void InspectHudAnimations(
        string fullRoot,
        List<string> customAnimationFiles,
        List<string> animationEvents,
        List<HudDiagnosticNotice> notices)
    {
        var scriptsDir = Path.Combine(fullRoot, "scripts");
        if (!Directory.Exists(scriptsDir))
        {
            return;
        }

        var discoveredFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var filePath in EnumerateCustomAnimationFiles(fullRoot))
        {
            var rel = Path.GetRelativePath(fullRoot, filePath).Replace('\\', '/');
            discoveredFiles.Add(rel);
        }

        var manifestPath = Path.Combine(scriptsDir, "hudanimations_manifest.txt");
        if (File.Exists(manifestPath))
        {
            try
            {
                var manifestDoc = new VdfParser().Parse(File.ReadAllText(manifestPath));
                var manifestRoot = manifestDoc.FirstRootBlock;
                if (manifestRoot is not null)
                {
                    foreach (var prop in manifestRoot.Properties)
                    {
                        if (!string.Equals(prop.Key, "file", StringComparison.OrdinalIgnoreCase) ||
                            string.IsNullOrWhiteSpace(prop.Value))
                        {
                            continue;
                        }

                        var normalized = prop.Value.Replace('\\', '/').Trim();
                        if (!StandardHudAnimationFiles.Contains(normalized))
                        {
                            discoveredFiles.Add(normalized);
                        }
                    }
                }
            }
            catch
            {
                // Ignorar fallos parciales en manifest comunitario.
            }
        }

        var sortedFiles = discoveredFiles.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        customAnimationFiles.AddRange(sortedFiles);

        var eventSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rel in sortedFiles)
        {
            var abs = Path.Combine(fullRoot, rel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(abs))
            {
                continue;
            }

            try
            {
                foreach (var line in File.ReadLines(abs))
                {
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith("//", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var match = AnimationEventRegex().Match(trimmed);
                    if (match.Success)
                    {
                        eventSet.Add(match.Groups[1].Value);
                    }
                }
            }
            catch
            {
                // Ignorar error de lectura individual.
            }
        }

        animationEvents.AddRange(eventSet.OrderBy(e => e, StringComparer.OrdinalIgnoreCase));

        if (customAnimationFiles.Count > 0)
        {
            var previewList = string.Join(", ", customAnimationFiles.Take(4));
            var eventInfo = animationEvents.Count > 0
                ? $" ({animationEvents.Count} eventos como {string.Join(", ", animationEvents.Take(3))})"
                : string.Empty;
            notices.Add(new HudDiagnosticNotice(
                "Import.CustomAnimations",
                "Animaciones personalizadas detectadas",
                $"Se detectaron scripts de animación comunitarios: {previewList}{eventInfo}. TF2 Studio los conserva intactos sin modificarlos.",
                customAnimationFiles[0]));
        }
    }

    private static List<string> EnumerateCustomAnimationFiles(string fullRoot)
    {
        var scriptsDir = Path.Combine(fullRoot, "scripts");
        if (!Directory.Exists(scriptsDir))
        {
            return [];
        }

        return Directory
            .EnumerateFiles(scriptsDir, "hudanimations_*.txt", SearchOption.AllDirectories)
            .Where(path =>
            {
                var rel = Path.GetRelativePath(fullRoot, path).Replace('\\', '/');
                return !StandardHudAnimationFiles.Contains(rel);
            })
            .ToList();
    }

    private static void InspectCommunityFolders(
        string fullRoot,
        List<string> customSubfolders,
        List<HudDiagnosticNotice> notices)
    {
        var customizationsDir = Path.Combine(fullRoot, "customizations");
        if (Directory.Exists(customizationsDir))
        {
            customSubfolders.Add("customizations/");
        }

        var resourceUiDir = Path.Combine(fullRoot, "resource", "ui");
        if (Directory.Exists(resourceUiDir))
        {
            foreach (var subDir in Directory.EnumerateDirectories(resourceUiDir, "*", SearchOption.TopDirectoryOnly))
            {
                var name = Path.GetFileName(subDir);
                if (!StandardResourceUiSubfolders.Contains(name))
                {
                    customSubfolders.Add($"resource/ui/{name}/");
                }
            }
        }

        if (customSubfolders.Count > 0)
        {
            notices.Add(new HudDiagnosticNotice(
                "Import.CommunityFolders",
                "Estructura comunitaria detectada",
                $"Carpetas no estándar encontradas ({string.Join(", ", customSubfolders.Take(5))}); las variantes y archivos extra se preservan intactos."));
        }
    }

    private static void InspectClientSchemeDirectives(
        string fullRoot,
        VdfParser parser,
        List<HudDiagnosticNotice> notices)
    {
        var schemePath = Path.Combine(fullRoot, "resource", "clientscheme.res");
        if (!File.Exists(schemePath))
        {
            return;
        }

        try
        {
            var doc = parser.Parse(File.ReadAllText(schemePath));
            var baseCount = doc.Children.OfType<VdfDirectiveNode>()
                .Count(d => d.RawDirective.TrimStart().StartsWith("#base", StringComparison.OrdinalIgnoreCase));
            if (baseCount > 0)
            {
                notices.Add(new HudDiagnosticNotice(
                    "Import.ClientSchemeBase",
                    "ClientScheme con #base",
                    $"resource/clientscheme.res incluye {baseCount} directiva(s) #base externas; se conservarán intactas al editar.",
                    "resource/clientscheme.res"));
            }
        }
        catch
        {
            // Ignorar error de inspección de esquema.
        }
    }
}

