using System.Globalization;
using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;
using TF2Studio.HUD.Materials;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Services;

/// <summary>
/// Genera el material Refract en materials/vgui/replay/thumbnails/ (compatible con sv_pure 1)
/// e inyecta o elimina limpiamente el bloque TF2StudioTransparentViewmodel en scripts/hudlayout.res.
/// </summary>
public sealed class TransparentViewmodelService
{
    public const string HudLayoutBlockName = "TF2StudioTransparentViewmodel";
    public const string VtfRelativePath = "materials/vgui/replay/thumbnails/tf2studio_refract.vtf";
    public const string VmtRelativePath = "materials/vgui/replay/thumbnails/tf2studio_refract.vmt";
    public const string HudImageReference = "replay/thumbnails/tf2studio_refract";
    public const string MaterialNormalMapReference = "vgui/replay/thumbnails/tf2studio_refract";

    private readonly VdfParser _vdfParser;
    private readonly VdfSerializer _vdfSerializer;

    public TransparentViewmodelService(VdfParser vdfParser, VdfSerializer vdfSerializer)
    {
        _vdfParser = vdfParser;
        _vdfSerializer = vdfSerializer;
    }

    public static byte[] CreateFlatNormalVtf4x4(double opacity = 0.70)
    {
        // Normal map plano #8080FF con opacidad inversa en el canal Alfa:
        // opacity representa la visibilidad del arma (p. ej. 0.66 -> maskAlpha = 87).
        var clampedOpacity = Math.Clamp(opacity, 0.0, 1.0);
        var maskAlpha = (byte)Math.Clamp((int)Math.Round((1.0 - clampedOpacity) * 255.0), 0, 255);

        const int width = 4;
        const int height = 4;
        var pixels = new byte[width * height * 4];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 128;
            pixels[i + 1] = 128;
            pixels[i + 2] = 255;
            pixels[i + 3] = maskAlpha;
        }

        return VtfGenerator.CreateVtfFromRgba(new RgbaImage(width, height, pixels));
    }

    public static string BuildRefractVmt(double _ = 0.70)
    {
        var sb = new StringBuilder();
        sb.AppendLine("\"Refract\"");
        sb.AppendLine("{");
        sb.AppendLine("\t\"%keywords\"\t\t\t\"tf\"");
        sb.AppendLine("\t\"$refractamount\"\t\"0.0\"");
        sb.AppendLine("\t\"$refracttint\"\t\t\"{255 255 255}\"");
        sb.AppendLine("\t\"$refractblur\"\t\t\"0.0\"");
        sb.AppendLine("\t\"$scale\"\t\t\t\"[1 1]\"");
        sb.AppendLine($"\t\"$normalmap\"\t\t\"{MaterialNormalMapReference}\"");
        sb.AppendLine("}");
        return sb.ToString();
    }

    public async Task<Result> ApplyAsync(
        StudioProject project,
        ViewmodelExtrasSettings settings,
        VdfDocument? openHudLayoutDocument = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(settings);

        if (string.IsNullOrWhiteSpace(project.RootDirectory) || !Directory.Exists(project.RootDirectory))
        {
            return Result.Failure("Viewmodel.ProjectNotFound", "La carpeta del proyecto no existe.");
        }

        try
        {
            var hudLayoutPath = Path.Combine(project.RootDirectory, "scripts", "hudlayout.res");
            if (!File.Exists(hudLayoutPath))
            {
                if (!settings.TransparentViewmodelsEnabled && openHudLayoutDocument is null)
                {
                    DeleteMaterialFiles(project.RootDirectory);
                    return Result.Success();
                }

                TryCopyDefaultHudLayout(hudLayoutPath);
            }

            if (!File.Exists(hudLayoutPath))
            {
                return Result.Failure(
                    "Viewmodel.HudLayoutMissing",
                    "No se encontró 'scripts/hudlayout.res' en el proyecto ni en la plantilla base.");
            }

            var rawHudLayout = await File.ReadAllTextAsync(hudLayoutPath, cancellationToken);
            var diskDocument = _vdfParser.Parse(rawHudLayout);

            if (settings.TransparentViewmodelsEnabled)
            {
                var vtfPath = Path.Combine(project.RootDirectory, VtfRelativePath.Replace('/', Path.DirectorySeparatorChar));
                var vmtPath = Path.Combine(project.RootDirectory, VmtRelativePath.Replace('/', Path.DirectorySeparatorChar));
                var matDir = Path.GetDirectoryName(vtfPath);
                if (!string.IsNullOrEmpty(matDir))
                {
                    Directory.CreateDirectory(matDir);
                }

                await File.WriteAllBytesAsync(vtfPath, CreateFlatNormalVtf4x4(settings.TransparentViewmodelOpacity), cancellationToken);
                await File.WriteAllTextAsync(vmtPath, BuildRefractVmt(settings.TransparentViewmodelOpacity), new UTF8Encoding(false), cancellationToken);

                UpsertOverlayBlock(diskDocument, settings.TransparentViewmodelOpacity);
                if (openHudLayoutDocument is not null && !ReferenceEquals(openHudLayoutDocument, diskDocument))
                {
                    UpsertOverlayBlock(openHudLayoutDocument, settings.TransparentViewmodelOpacity);
                }
            }
            else
            {
                RemoveOverlayBlock(diskDocument);
                if (openHudLayoutDocument is not null && !ReferenceEquals(openHudLayoutDocument, diskDocument))
                {
                    RemoveOverlayBlock(openHudLayoutDocument);
                }

                DeleteMaterialFiles(project.RootDirectory);
            }

            var serialized = _vdfSerializer.Serialize(diskDocument);
            var tmpPath = hudLayoutPath + ".tmp";
            await File.WriteAllTextAsync(tmpPath, serialized, new UTF8Encoding(false), cancellationToken);
            File.Move(tmpPath, hudLayoutPath, overwrite: true);

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure("Viewmodel.ApplyFailed", $"No se pudo aplicar Viewmodels transparentes: {ex.Message}");
        }
    }

    public static void UpsertOverlayBlock(VdfDocument document, double opacity)
    {
        _ = opacity;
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

        // Insertar siempre al final del bloque raíz HudLayout
        root.AddBlock(block);

        block.SetProperty("ControlName", "ImagePanel");
        block.SetProperty("fieldName", HudLayoutBlockName);
        block.SetProperty("xpos", "0");
        block.SetProperty("ypos", "0");
        block.SetProperty("zpos", "-100");
        block.SetProperty("wide", "f0");
        block.SetProperty("tall", "480");
        block.SetProperty("visible", "1");
        block.SetProperty("enabled", "1");
        block.SetProperty("scaleImage", "1");
        block.SetProperty("image", HudImageReference);
        // La intensidad se controla desde el canal Alfa del .vtf; ImagePanel permanece en 255.
        block.SetProperty("alpha", "255");
    }

    public static void RemoveOverlayBlock(VdfDocument document)
    {
        var root = document.FirstRootBlock;
        root?.RemoveBlock(HudLayoutBlockName);
    }

    private static void DeleteMaterialFiles(string projectRoot)
    {
        var vtfPath = Path.Combine(projectRoot, VtfRelativePath.Replace('/', Path.DirectorySeparatorChar));
        var vmtPath = Path.Combine(projectRoot, VmtRelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(vtfPath))
        {
            File.Delete(vtfPath);
        }

        if (File.Exists(vmtPath))
        {
            File.Delete(vmtPath);
        }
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

