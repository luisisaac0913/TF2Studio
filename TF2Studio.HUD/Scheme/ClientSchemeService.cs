using TF2Studio.HUD.Models;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Scheme;

public sealed record GlobalSchemeSettings(string FontColorRgba, string FontFamily);

public sealed record SchemeFontMetadata(string Key, string FamilyName, double ApproximatePixelSize);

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
        var tall = double.TryParse(tallText, out var parsed) ? Math.Clamp(parsed, 8.0, 48.0) : 13.0;

        return new SchemeFontMetadata(fallbackKey, family, tall);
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

