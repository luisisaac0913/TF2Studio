using System.Globalization;
using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Services;

/// <summary>
/// Inyecta o remueve limpiamente la mira HUD centrada ("TF2StudioCrosshair") en scripts/hudlayout.res
/// y registra su fuente escalada en resource/clientscheme.res sin alterar otros bloques compartidos.
/// </summary>
public sealed class HudCrosshairService
{
    public const string HudLayoutBlockName = "TF2StudioCrosshair";

    private readonly VdfParser _vdfParser;
    private readonly VdfSerializer _vdfSerializer;
    private readonly ClientSchemeService _schemeService;

    public HudCrosshairService(
        VdfParser vdfParser,
        VdfSerializer vdfSerializer,
        ClientSchemeService? schemeService = null)
    {
        _vdfParser = vdfParser;
        _vdfSerializer = vdfSerializer;
        _schemeService = schemeService ?? new ClientSchemeService();
    }

    public async Task<Result> ApplyAsync(
        StudioProject project,
        CrosshairSettings settings,
        VdfDocument? openHudLayoutDocument = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(settings);

        if (string.IsNullOrWhiteSpace(project.RootDirectory) || !Directory.Exists(project.RootDirectory))
        {
            return Result.Failure("Crosshair.ProjectNotFound", "La carpeta del proyecto no existe.");
        }

        try
        {
            var hudLayoutPath = Path.Combine(project.RootDirectory, "scripts", "hudlayout.res");
            if (!File.Exists(hudLayoutPath))
            {
                if (!settings.UseHudCrosshair && openHudLayoutDocument is null)
                {
                    return Result.Success();
                }

                TryCopyDefaultTemplateFile("scripts", "hudlayout.res", hudLayoutPath);
            }

            if (!File.Exists(hudLayoutPath))
            {
                return Result.Failure(
                    "Crosshair.HudLayoutMissing",
                    "No se encontró 'scripts/hudlayout.res' en el proyecto ni en la plantilla base.");
            }

            var rawHudLayout = await File.ReadAllTextAsync(hudLayoutPath, cancellationToken);
            var diskDocument = _vdfParser.Parse(rawHudLayout);

            if (settings.UseHudCrosshair)
            {
                var effectiveFontKey = await EnsureCrosshairSchemeFontAsync(
                    project.RootDirectory,
                    settings,
                    cancellationToken);

                UpsertCrosshairBlock(diskDocument, settings, effectiveFontKey);
                if (openHudLayoutDocument is not null && !ReferenceEquals(openHudLayoutDocument, diskDocument))
                {
                    UpsertCrosshairBlock(openHudLayoutDocument, settings, effectiveFontKey);
                }
            }
            else
            {
                RemoveCrosshairBlock(diskDocument);
                if (openHudLayoutDocument is not null && !ReferenceEquals(openHudLayoutDocument, diskDocument))
                {
                    RemoveCrosshairBlock(openHudLayoutDocument);
                }
            }

            var serialized = _vdfSerializer.Serialize(diskDocument);
            var tmpPath = hudLayoutPath + ".tmp";
            await File.WriteAllTextAsync(tmpPath, serialized, new UTF8Encoding(false), cancellationToken);
            File.Move(tmpPath, hudLayoutPath, overwrite: true);

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure("Crosshair.ApplyFailed", $"No se pudo aplicar la mira del HUD: {ex.Message}");
        }
    }

    public static void UpsertCrosshairBlock(
        VdfDocument document,
        CrosshairSettings settings,
        string? effectiveFontName = null)
    {
        var root = document.FirstRootBlock;
        if (root is null)
        {
            return;
        }

        var block = root.FindBlock(HudLayoutBlockName);
        if (block is not null)
        {
            root.Children.Remove(block);
        }
        else
        {
            block = new VdfBlockNode(HudLayoutBlockName);
        }

        // En la raíz HudLayout, xpos/ypos con c-<mitad> garantizan centrado exacto en TF2
        // sin depender de cs-0.5 ni proportionaltoparent (que fallan sobre la raíz).
        var glyphSize = Math.Clamp(settings.Size, 8, 128);
        var boxSize = Math.Clamp(Math.Max(60, glyphSize + 16), 60, 160);
        if (boxSize % 2 != 0)
        {
            boxSize++;
        }

        var half = boxSize / 2;
        var sizeText = boxSize.ToString(CultureInfo.InvariantCulture);
        var centerOffset = $"c-{half.ToString(CultureInfo.InvariantCulture)}";

        var glyph = string.IsNullOrEmpty(settings.CrosshairGlyph) ? "+" : settings.CrosshairGlyph;
        var font = !string.IsNullOrWhiteSpace(effectiveFontName)
            ? effectiveFontName.Trim()
            : string.IsNullOrWhiteSpace(settings.FontName) ? "HudFontMediumBold" : settings.FontName.Trim();
        var normalizedColor = HudColor.TryParseRgba(settings.ColorRgba, out var parsedColor)
            ? parsedColor.ToRgbaString()
            : "0 255 128 255";
        var alpha = Math.Clamp((int)Math.Round(settings.OpacityPercent * 255.0 / 100.0), 0, 255)
            .ToString(CultureInfo.InvariantCulture);

        block.SetProperty("ControlName", "CExLabel");
        block.SetProperty("fieldName", HudLayoutBlockName);
        block.SetProperty("visible", "1");
        block.SetProperty("enabled", "1");
        block.SetProperty("xpos", centerOffset);
        block.SetProperty("ypos", centerOffset);
        block.SetProperty("zpos", "10");
        block.SetProperty("wide", sizeText);
        block.SetProperty("tall", sizeText);
        block.RemoveProperty("proportionaltoparent");
        block.SetProperty("font", font);
        block.SetProperty("labelText", glyph);
        block.SetProperty("textAlignment", "center");
        block.SetProperty("fgcolor", normalizedColor);
        block.SetProperty("fgcolor_override", normalizedColor);
        block.SetProperty("bgcolor_override", "0 0 0 0");
        block.SetProperty("paintbackground", "0");
        block.SetProperty("paintborder", "0");
        block.SetProperty("auto_wide_tocontents", "0");
        block.SetProperty("alpha", alpha);

        root.AddBlock(block);
    }

    public static void RemoveCrosshairBlock(VdfDocument document)
    {
        document.FirstRootBlock?.RemoveBlock(HudLayoutBlockName);
    }

    private async Task<string?> EnsureCrosshairSchemeFontAsync(
        string projectRootDirectory,
        CrosshairSettings settings,
        CancellationToken cancellationToken)
    {
        var clientSchemePath = Path.Combine(projectRootDirectory, "resource", "clientscheme.res");
        if (!File.Exists(clientSchemePath))
        {
            TryCopyDefaultTemplateFile("resource", "clientscheme.res", clientSchemePath);
        }

        if (!File.Exists(clientSchemePath))
        {
            return null;
        }

        var schemeRaw = await File.ReadAllTextAsync(clientSchemePath, cancellationToken);
        var schemeDoc = _vdfParser.Parse(schemeRaw);
        PopulateBaseDocuments(schemeDoc, Path.GetDirectoryName(clientSchemePath)!, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.GetFullPath(clientSchemePath) });

        var crosshairFontKey = _schemeService.EnsureCrosshairFontStyle(
            schemeDoc,
            settings.FontName,
            settings.Size,
            settings.CrosshairGlyph,
            projectRootDirectory);

        var serializedScheme = _vdfSerializer.Serialize(schemeDoc);
        var tmpPath = clientSchemePath + ".tmp";
        await File.WriteAllTextAsync(tmpPath, serializedScheme, new UTF8Encoding(false), cancellationToken);
        File.Move(tmpPath, clientSchemePath, overwrite: true);

        return crosshairFontKey;
    }

    private void PopulateBaseDocuments(VdfDocument doc, string currentDir, HashSet<string> visited, int depth = 0)
    {
        if (depth >= 8)
        {
            return;
        }

        foreach (var directive in doc.Children.OfType<VdfDirectiveNode>())
        {
            var raw = directive.RawDirective.Trim();
            if (!raw.StartsWith("#base", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var cleaned = raw[5..].Trim().Trim('"').Replace('/', Path.DirectorySeparatorChar);
            if (string.IsNullOrWhiteSpace(cleaned))
            {
                continue;
            }

            var candidate = Path.GetFullPath(Path.Combine(currentDir, cleaned));
            if (!File.Exists(candidate) || !visited.Add(candidate))
            {
                continue;
            }

            var baseDoc = _vdfParser.Parse(File.ReadAllText(candidate));
            PopulateBaseDocuments(baseDoc, Path.GetDirectoryName(candidate)!, visited, depth + 1);
            doc.BaseDocuments.Add(baseDoc);
        }
    }

    private static void TryCopyDefaultTemplateFile(string relativeFolder, string fileName, string destinationPath)
    {
        string[] roots = [AppContext.BaseDirectory, Directory.GetCurrentDirectory()];
        foreach (var startDir in roots)
        {
            var current = new DirectoryInfo(startDir);
            for (var depth = 0; current is not null && depth <= 10; depth++)
            {
                var candidate = Path.Combine(current.FullName, "Templates", "DefaultTF2", relativeFolder, fileName);
                if (File.Exists(candidate))
                {
                    var destDir = Path.GetDirectoryName(destinationPath);
                    if (!string.IsNullOrEmpty(destDir))
                    {
                        Directory.CreateDirectory(destDir);
                    }

                    File.Copy(candidate, destinationPath, overwrite: false);
                    return;
                }

                current = current.Parent;
            }
        }
    }
}
