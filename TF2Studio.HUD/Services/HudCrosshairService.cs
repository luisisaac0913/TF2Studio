using System.Globalization;
using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Services;

/// <summary>
/// Inyecta o remueve limpiamente la mira HUD centrada ("TF2StudioCrosshair") en scripts/hudlayout.res
/// leyendo primero la versión vigente en disco sin alterar otros bloques compartidos.
/// </summary>
public sealed class HudCrosshairService
{
    public const string HudLayoutBlockName = "TF2StudioCrosshair";

    private readonly VdfParser _vdfParser;
    private readonly VdfSerializer _vdfSerializer;

    public HudCrosshairService(VdfParser vdfParser, VdfSerializer vdfSerializer)
    {
        _vdfParser = vdfParser;
        _vdfSerializer = vdfSerializer;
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

                TryCopyDefaultHudLayout(hudLayoutPath);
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
                UpsertCrosshairBlock(diskDocument, settings);
                if (openHudLayoutDocument is not null && !ReferenceEquals(openHudLayoutDocument, diskDocument))
                {
                    UpsertCrosshairBlock(openHudLayoutDocument, settings);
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

    public static void UpsertCrosshairBlock(VdfDocument document, CrosshairSettings settings)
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

        var sizeText = Math.Clamp(settings.Size, 10, 128).ToString(CultureInfo.InvariantCulture);
        var glyph = string.IsNullOrEmpty(settings.CrosshairGlyph) ? "+" : settings.CrosshairGlyph;
        var font = string.IsNullOrWhiteSpace(settings.FontName) ? "HudFontMediumBold" : settings.FontName.Trim();
        var normalizedColor = HudColor.TryParseRgba(settings.ColorRgba, out var parsedColor)
            ? parsedColor.ToRgbaString()
            : "0 255 128 255";
        var alpha = Math.Clamp((int)Math.Round(settings.OpacityPercent * 255.0 / 100.0), 0, 255)
            .ToString(CultureInfo.InvariantCulture);

        block.SetProperty("ControlName", "CExLabel");
        block.SetProperty("fieldName", HudLayoutBlockName);
        block.SetProperty("visible", "1");
        block.SetProperty("enabled", "1");
        block.SetProperty("xpos", "cs-0.5");
        block.SetProperty("ypos", "cs-0.5");
        block.SetProperty("zpos", "20");
        block.SetProperty("wide", sizeText);
        block.SetProperty("tall", sizeText);
        block.SetProperty("proportionaltoparent", "1");
        block.SetProperty("font", font);
        block.SetProperty("labelText", glyph);
        block.SetProperty("textAlignment", "center");
        block.SetProperty("fgcolor", normalizedColor);
        block.SetProperty("alpha", alpha);

        root.AddBlock(block);
    }

    public static void RemoveCrosshairBlock(VdfDocument document)
    {
        document.FirstRootBlock?.RemoveBlock(HudLayoutBlockName);
    }

    private static void TryCopyDefaultHudLayout(string destinationPath)
    {
        string[] roots = [AppContext.BaseDirectory, Directory.GetCurrentDirectory()];
        foreach (var startDir in roots)
        {
            var current = new DirectoryInfo(startDir);
            for (var depth = 0; current is not null && depth <= 10; depth++)
            {
                var candidate = Path.Combine(current.FullName, "Templates", "DefaultTF2", "scripts", "hudlayout.res");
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

