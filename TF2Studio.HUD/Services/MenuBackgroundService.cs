using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;
using TF2Studio.HUD.Materials;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Services;

/// <summary>
/// Genera fondos VTF estándar (1024x1024) y widescreen (2048x1024) en materials/console/,
/// ajusta de forma sin pérdida el bloque "Background" de resource/ui/mainmenuoverride.res
/// para desactivar fondos de temporada si el usuario lo solicita, y permite restaurar el fondo clásico.
/// </summary>
public sealed class MenuBackgroundService
{
    public const string MainMenuRelativePath = "resource/ui/mainmenuoverride.res";
    public const string ConsoleMaterialsRelativeDir = "materials/console";
    public const string CustomBackgroundVguiRef = "../console/background01_widescreen";
    public const string DefaultSavedBackgroundRelativePath = "materials/console/background01_widescreen.vtf";

    public static readonly IReadOnlyList<string> StandardBackgroundBaseNames =
    [
        "background01",
        "background_2fort",
        "background_upward",
        "background_gravelpit",
        "background_mvm",
        "background_xmas2011"
    ];

    private readonly VdfParser _vdfParser;
    private readonly VdfSerializer _vdfSerializer;

    public MenuBackgroundService(VdfParser vdfParser, VdfSerializer vdfSerializer)
    {
        _vdfParser = vdfParser;
        _vdfSerializer = vdfSerializer;
    }

    public bool HasCustomBackgroundFiles(StudioProject project)
    {
        if (string.IsNullOrWhiteSpace(project.RootDirectory))
        {
            return false;
        }

        return File.Exists(Path.Combine(project.RootDirectory, "materials", "console", "background01_widescreen.vtf")) ||
               File.Exists(Path.Combine(project.RootDirectory, "materials", "console", "background01.vtf"));
    }

    public RgbaImage? TryLoadCurrentBackgroundPreview(StudioProject project)
    {
        if (string.IsNullOrWhiteSpace(project.RootDirectory))
        {
            return null;
        }

        var widescreenPath = Path.Combine(project.RootDirectory, "materials", "console", "background01_widescreen.vtf");
        var standardPath = Path.Combine(project.RootDirectory, "materials", "console", "background01.vtf");
        var target = File.Exists(widescreenPath) ? widescreenPath : File.Exists(standardPath) ? standardPath : null;
        if (target is null)
        {
            return null;
        }

        try
        {
            return VtfDecoder.Decode(File.ReadAllBytes(target));
        }
        catch
        {
            return null;
        }
    }

    public async Task<Result> ApplyAsync(
        StudioProject project,
        MenuMediaSettings settings,
        RgbaImage? pendingImage = null,
        HudScreenDocument? openMainMenuScreen = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(settings);

        if (string.IsNullOrWhiteSpace(project.RootDirectory) || !Directory.Exists(project.RootDirectory))
        {
            return Result.Failure("MenuBackground.ProjectNotFound", "La carpeta del proyecto no existe.");
        }

        try
        {
            var hasCustomBackground = pendingImage is not null || !string.IsNullOrWhiteSpace(settings.CustomBackgroundImagePath);
            if (pendingImage is not null)
            {
                await WriteConsoleBackgroundPairsAsync(project.RootDirectory, pendingImage, cancellationToken);
                if (string.IsNullOrWhiteSpace(settings.CustomBackgroundImagePath))
                {
                    settings.CustomBackgroundImagePath = DefaultSavedBackgroundRelativePath;
                }
            }
            else if (!hasCustomBackground)
            {
                DeleteGeneratedBackgroundFiles(project.RootDirectory);
            }

            await UpdateMainMenuOverrideAsync(
                project.RootDirectory,
                hasCustomBackground && settings.OverrideSeasonalBackgrounds,
                openMainMenuScreen,
                cancellationToken);

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure("MenuBackground.ApplyFailed", $"No se pudo aplicar el fondo del menú: {ex.Message}");
        }
    }

    public Task<Result> RestoreClassicBackgroundAsync(
        StudioProject project,
        MenuMediaSettings settings,
        HudScreenDocument? openMainMenuScreen = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.CustomBackgroundImagePath = null;
        return ApplyAsync(project, settings, pendingImage: null, openMainMenuScreen, cancellationToken);
    }

    private static async Task WriteConsoleBackgroundPairsAsync(
        string projectRoot,
        RgbaImage image,
        CancellationToken cancellationToken)
    {
        var consoleDir = Path.Combine(projectRoot, "materials", "console");
        Directory.CreateDirectory(consoleDir);

        var standardVtf = VtfGenerator.CreateVtfFromRgba(image, 1024, 1024);
        var widescreenVtf = VtfGenerator.CreateVtfFromRgba(image, 2048, 1024);
        var utf8NoBom = new UTF8Encoding(false);

        foreach (var baseName in StandardBackgroundBaseNames)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await File.WriteAllBytesAsync(Path.Combine(consoleDir, $"{baseName}.vtf"), standardVtf, cancellationToken);
            await File.WriteAllTextAsync(
                Path.Combine(consoleDir, $"{baseName}.vmt"),
                BuildConsoleVmt(baseName),
                utf8NoBom,
                cancellationToken);

            var wideName = $"{baseName}_widescreen";
            await File.WriteAllBytesAsync(Path.Combine(consoleDir, $"{wideName}.vtf"), widescreenVtf, cancellationToken);
            await File.WriteAllTextAsync(
                Path.Combine(consoleDir, $"{wideName}.vmt"),
                BuildConsoleVmt(wideName),
                utf8NoBom,
                cancellationToken);
        }
    }

    public static string BuildConsoleVmt(string textureBaseName)
    {
        var clean = textureBaseName.Replace('\\', '/').TrimStart('/');
        var sb = new StringBuilder();
        sb.AppendLine("\"UnlitGeneric\"");
        sb.AppendLine("{");
        sb.AppendLine($"\t\"$basetexture\"\t\t\"console/{clean}\"");
        sb.AppendLine("\t\"$vertexcolor\"\t\t\"1\"");
        sb.AppendLine("\t\"$no_fullbright\"\t\"1\"");
        sb.AppendLine("\t\"$ignorez\"\t\t\"1\"");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static void DeleteGeneratedBackgroundFiles(string projectRoot)
    {
        var consoleDir = Path.Combine(projectRoot, "materials", "console");
        if (!Directory.Exists(consoleDir))
        {
            return;
        }

        foreach (var baseName in StandardBackgroundBaseNames)
        {
            foreach (var suffix in new[] { string.Empty, "_widescreen" })
            {
                foreach (var ext in new[] { ".vtf", ".vmt" })
                {
                    var filePath = Path.Combine(consoleDir, $"{baseName}{suffix}{ext}");
                    if (File.Exists(filePath))
                    {
                        File.Delete(filePath);
                    }
                }
            }
        }

        if (!Directory.EnumerateFileSystemEntries(consoleDir).Any())
        {
            Directory.Delete(consoleDir);
            var materialsDir = Path.GetDirectoryName(consoleDir);
            if (!string.IsNullOrEmpty(materialsDir) &&
                Directory.Exists(materialsDir) &&
                !Directory.EnumerateFileSystemEntries(materialsDir).Any())
            {
                Directory.Delete(materialsDir);
            }
        }
    }

    private async Task UpdateMainMenuOverrideAsync(
        string projectRoot,
        bool forceCustomOverSeasonal,
        HudScreenDocument? openMainMenuScreen,
        CancellationToken cancellationToken)
    {
        var mainMenuPath = Path.Combine(projectRoot, "resource", "ui", "mainmenuoverride.res");
        if (!File.Exists(mainMenuPath))
        {
            if (!forceCustomOverSeasonal && !IsMainMenuDocument(openMainMenuScreen))
            {
                return;
            }

            TryCopyDefaultMainMenu(mainMenuPath);
        }

        if (!File.Exists(mainMenuPath))
        {
            return;
        }

        var rawMainMenu = await File.ReadAllTextAsync(mainMenuPath, cancellationToken);
        var diskDoc = _vdfParser.Parse(rawMainMenu);
        var diskRoot = diskDoc.FirstRootBlock;
        if (diskRoot is null)
        {
            return;
        }

        VdfBlockNode? updatedBackgroundBlock = null;
        if (forceCustomOverSeasonal)
        {
            var bgBlock = diskRoot.FindBlock("Background");
            if (bgBlock is null)
            {
                bgBlock = CreateDefaultBackgroundBlock();
                diskRoot.AddBlock(bgBlock);
            }

            ApplyCustomOverrideToBackgroundBlock(bgBlock);
            updatedBackgroundBlock = bgBlock;
        }
        else
        {
            updatedBackgroundBlock = RestoreBackgroundBlockFromTemplate(diskRoot);
        }

        var serialized = _vdfSerializer.Serialize(diskDoc);
        var tmpPath = mainMenuPath + ".tmp";
        await File.WriteAllTextAsync(tmpPath, serialized, new UTF8Encoding(false), cancellationToken);
        File.Move(tmpPath, mainMenuPath, overwrite: true);

        if (updatedBackgroundBlock is not null && IsMainMenuDocument(openMainMenuScreen))
        {
            SyncOpenMainMenuScreen(openMainMenuScreen!, updatedBackgroundBlock, forceCustomOverSeasonal);
        }
    }

    private static bool IsMainMenuDocument(HudScreenDocument? doc) =>
        doc is not null &&
        string.Equals(doc.RelativePath.Replace('\\', '/'), MainMenuRelativePath, StringComparison.OrdinalIgnoreCase);

    private static void SyncOpenMainMenuScreen(
        HudScreenDocument openMainMenuScreen,
        VdfBlockNode updatedDiskBlock,
        bool isCustomForced)
    {
        var openRoot = openMainMenuScreen.RootBlock;
        if (openRoot is null)
        {
            return;
        }

        var clonedBlock = CloneVdfBlock(updatedDiskBlock);
        var existingOpenBlock = openRoot.FindBlock("Background");
        if (existingOpenBlock is not null)
        {
            var index = openRoot.Children.IndexOf(existingOpenBlock);
            if (index >= 0)
            {
                openRoot.Children[index] = clonedBlock;
            }
            else
            {
                openRoot.Children.Add(clonedBlock);
            }
        }
        else
        {
            openRoot.AddBlock(clonedBlock);
        }

        var element = openMainMenuScreen.Elements
            .FirstOrDefault(e => string.Equals(e.Id, "Background", StringComparison.OrdinalIgnoreCase));
        if (element is not null)
        {
            element.SourceBlock = clonedBlock;
            element.Visible = string.Equals(clonedBlock.GetPropertyValue("visible"), "1", StringComparison.OrdinalIgnoreCase);
            element.Enabled = string.Equals(clonedBlock.GetPropertyValue("enabled") ?? "1", "1", StringComparison.OrdinalIgnoreCase);
            element.Image = clonedBlock.GetPropertyValue("image") ?? string.Empty;
            element.IsHiddenByUser = !element.Visible && !isCustomForced;
            element.ImageModifiedByUser = false;
        }
    }

    private static void ApplyCustomOverrideToBackgroundBlock(VdfBlockNode bgBlock)
    {
        bgBlock.SetProperty("visible", "1");
        bgBlock.SetProperty("enabled", "1");
        bgBlock.SetProperty("image", CustomBackgroundVguiRef);

        foreach (var childBlock in bgBlock.Blocks)
        {
            if (IsSeasonalConditionKey(childBlock.Key))
            {
                childBlock.SetProperty("image", CustomBackgroundVguiRef);
            }
        }
    }

    private VdfBlockNode? RestoreBackgroundBlockFromTemplate(VdfBlockNode targetRoot)
    {
        var templatePath = FindBundledTemplateFile(MainMenuRelativePath);
        VdfBlockNode? templateBg = null;

        if (!string.IsNullOrEmpty(templatePath) && File.Exists(templatePath))
        {
            var templateDoc = _vdfParser.Parse(File.ReadAllText(templatePath));
            var sourceBg = templateDoc.FirstRootBlock?.FindBlock("Background");
            if (sourceBg is not null)
            {
                templateBg = CloneVdfBlock(sourceBg);
            }
        }

        templateBg ??= CreateDefaultBackgroundBlock();

        var currentBg = targetRoot.FindBlock("Background");
        if (currentBg is not null)
        {
            var index = targetRoot.Children.IndexOf(currentBg);
            if (index >= 0)
            {
                targetRoot.Children[index] = templateBg;
                return templateBg;
            }
        }

        targetRoot.AddBlock(templateBg);
        return templateBg;
    }

    private static bool IsSeasonalConditionKey(string key) =>
        key.StartsWith("if_halloween", StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith("if_christmas", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(key, "if_fullmoon", StringComparison.OrdinalIgnoreCase);

    private static VdfBlockNode CreateDefaultBackgroundBlock()
    {
        var bg = new VdfBlockNode("Background");
        bg.SetProperty("ControlName", "ScalableImagePanel");
        bg.SetProperty("fieldName", "Background");
        bg.SetProperty("xpos", "cs-0.5");
        bg.SetProperty("ypos", "0");
        bg.SetProperty("zpos", "-200");
        bg.SetProperty("wide", "o1.6");
        bg.SetProperty("tall", "f0");
        bg.SetProperty("visible", "0");
        bg.SetProperty("enabled", "1");
        bg.SetProperty("image", string.Empty);
        bg.SetProperty("scaleImage", "1");
        bg.SetProperty("proportionaltoparent", "1");
        return bg;
    }

    private static VdfBlockNode CloneVdfBlock(VdfBlockNode source)
    {
        var clone = new VdfBlockNode(source.Key, source.Condition)
        {
            KeyQuoted = source.KeyQuoted,
            HeaderToBraceTrivia = source.HeaderToBraceTrivia,
            OriginalHeaderContent = source.OriginalHeaderContent,
            ClosingLeadingTrivia = source.ClosingLeadingTrivia,
            LeadingTrivia = source.LeadingTrivia,
            TrailingTrivia = source.TrailingTrivia
        };

        foreach (var child in source.Children)
        {
            switch (child)
            {
                case VdfPropertyNode prop:
                    clone.Children.Add(new VdfPropertyNode(prop.Key, prop.Value, prop.Condition)
                    {
                        KeyQuoted = prop.KeyQuoted,
                        ValueQuoted = prop.ValueQuoted,
                        OriginalRawContent = prop.OriginalRawContent,
                        IsModified = prop.IsModified,
                        LeadingTrivia = prop.LeadingTrivia,
                        TrailingTrivia = prop.TrailingTrivia
                    });
                    break;
                case VdfBlockNode childBlock:
                    clone.Children.Add(CloneVdfBlock(childBlock));
                    break;
                case VdfCommentNode comment:
                    clone.Children.Add(new VdfCommentNode(comment.RawComment)
                    {
                        LeadingTrivia = comment.LeadingTrivia,
                        TrailingTrivia = comment.TrailingTrivia
                    });
                    break;
                case VdfDirectiveNode directive:
                    clone.Children.Add(new VdfDirectiveNode(directive.RawDirective)
                    {
                        LeadingTrivia = directive.LeadingTrivia,
                        TrailingTrivia = directive.TrailingTrivia
                    });
                    break;
            }
        }

        return clone;
    }

    private static void TryCopyDefaultMainMenu(string destinationPath)
    {
        var bundled = FindBundledTemplateFile(MainMenuRelativePath);
        if (string.IsNullOrEmpty(bundled))
        {
            return;
        }

        var dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.Copy(bundled, destinationPath, overwrite: true);
    }

    private static string? FindBundledTemplateFile(string relativePath)
    {
        var osRelative = relativePath.Replace('/', Path.DirectorySeparatorChar);
        foreach (var root in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var current = new DirectoryInfo(root);
            while (current is not null)
            {
                var candidate = Path.Combine(current.FullName, "Templates", "DefaultTF2", osRelative);
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                current = current.Parent;
            }
        }

        return null;
    }
}

