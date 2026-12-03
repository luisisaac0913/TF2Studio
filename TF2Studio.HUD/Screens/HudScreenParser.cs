using System.Globalization;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Screens;

/// <summary>
/// Convierte un archivo .res de TF2 (incluyendo herencia #base en lectura) en HudScreenDocument
/// y aplica modificaciones de vuelta al AST VDF sin perder propiedades ni comentarios.
/// </summary>
public sealed class HudScreenParser
{
    private const int MaxBaseDepth = 4;

    private static readonly HashSet<string> NonVisualBlockNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "if_mvm",
        "if_comp",
        "if_readymode",
        "if_halloween",
        "if_competitive",
        "if_casual",
        "if_large",
        "if_small",
        "if_specialday",
        "if_match"
    };

    private readonly VdfParser _parser;
    private readonly VguiLayoutResolver _layoutResolver;

    public HudScreenParser(VdfParser parser, VguiLayoutResolver layoutResolver)
    {
        _parser = parser;
        _layoutResolver = layoutResolver;
    }

    public HudScreenDocument ParseFile(HudScreenDefinition definition, string filePath)
    {
        var fullPath = Path.GetFullPath(filePath);
        var rawText = File.ReadAllText(fullPath);
        var document = _parser.Parse(rawText);
        var rootBlock = ResolveElementsRootBlock(document.FirstRootBlock);

        var screenDoc = new HudScreenDocument
        {
            ScreenId = definition.Id,
            DisplayName = definition.DisplayName,
            RelativePath = definition.RelativePath,
            FilePath = fullPath,
            VdfDocument = document,
            RootBlock = rootBlock
        };

        var mergedBlocks = new Dictionary<string, (VdfBlockNode Block, bool Inherited)>(StringComparer.OrdinalIgnoreCase);

        // Resolver #base en modo solo lectura para mostrar elementos heredados
        CollectBaseBlocks(document, Path.GetDirectoryName(fullPath), mergedBlocks, depth: 0);

        if (rootBlock is not null)
        {
            foreach (var child in rootBlock.Blocks)
            {
                if (IsVisualElementBlock(child))
                {
                    mergedBlocks[child.Key] = (child, false);
                }
            }
        }

        // Primera pasada: resolver posiciones directas
        var elementsByKey = new Dictionary<string, HudVisualElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, entry) in mergedBlocks)
        {
            var element = BuildElement(entry.Block, entry.Inherited);
            var rect = _layoutResolver.ResolveElement(
                element.XPosRaw,
                element.YPosRaw,
                element.WideRaw,
                element.TallRaw);

            element.CanvasX = rect.X;
            element.CanvasY = rect.Y;
            element.CanvasWidth = rect.Width;
            element.CanvasHeight = rect.Height;

            screenDoc.Elements.Add(element);
            elementsByKey[element.Id] = element;
            if (!string.IsNullOrWhiteSpace(element.FieldName))
            {
                elementsByKey[element.FieldName] = element;
            }
        }

        // Segunda pasada: resolver cadenas pin_to_sibling (C -> B -> A)
        var maxPasses = Math.Clamp(screenDoc.Elements.Count, 1, 10);
        for (var pass = 0; pass < maxPasses; pass++)
        {
            var changed = false;
            foreach (var element in screenDoc.Elements)
            {
                if (string.IsNullOrWhiteSpace(element.PinToSibling))
                {
                    continue;
                }

                if (elementsByKey.TryGetValue(element.PinToSibling.Trim(), out var sibling) &&
                    !ReferenceEquals(sibling, element))
                {
                    var siblingRect = new ResolvedRect(
                        sibling.CanvasX,
                        sibling.CanvasY,
                        sibling.CanvasWidth,
                        sibling.CanvasHeight);

                    var pinned = _layoutResolver.ResolvePinnedElement(
                        element.XPosRaw,
                        element.YPosRaw,
                        element.WideRaw,
                        element.TallRaw,
                        siblingRect,
                        element.PinToSiblingCorner,
                        element.PinCornerToSibling);

                    if (Math.Abs(element.CanvasX - pinned.X) > 0.01 ||
                        Math.Abs(element.CanvasY - pinned.Y) > 0.01 ||
                        Math.Abs(element.CanvasWidth - pinned.Width) > 0.01 ||
                        Math.Abs(element.CanvasHeight - pinned.Height) > 0.01)
                    {
                        element.CanvasX = pinned.X;
                        element.CanvasY = pinned.Y;
                        element.CanvasWidth = pinned.Width;
                        element.CanvasHeight = pinned.Height;
                        changed = true;
                    }
                }
            }

            if (!changed)
            {
                break;
            }
        }

        // Resolver subelementos respecto al tamaño final del elemento padre
        foreach (var element in screenDoc.Elements)
        {
            if (element.SourceBlock is not null)
            {
                PopulateSubElements(element, element.SourceBlock);
            }
        }

        return screenDoc;
    }

    public void SyncElementToVdf(HudScreenDocument screenDocument, HudVisualElement element)
    {
        var targetBlock = element.SourceBlock;
        if (targetBlock is null || element.IsInheritedFromBase)
        {
            var root = screenDocument.RootBlock;
            if (root is null)
            {
                return;
            }

            targetBlock = root.FindBlock(element.Id);
            if (targetBlock is null)
            {
                targetBlock = new VdfBlockNode(element.Id);
                root.AddBlock(targetBlock);
                targetBlock.SetProperty("ControlName", string.IsNullOrWhiteSpace(element.ControlName) ? "EditablePanel" : element.ControlName);
                targetBlock.SetProperty("fieldName", string.IsNullOrWhiteSpace(element.FieldName) ? element.Id : element.FieldName);
            }

            element.SourceBlock = targetBlock;
            element.IsInheritedFromBase = false;
        }

        if (!string.IsNullOrWhiteSpace(element.ControlName) && targetBlock.FindProperty("ControlName") is null)
        {
            targetBlock.SetProperty("ControlName", element.ControlName);
        }

        if (!string.IsNullOrWhiteSpace(element.FieldName) && targetBlock.FindProperty("fieldName") is null)
        {
            targetBlock.SetProperty("fieldName", element.FieldName);
        }

        targetBlock.SetProperty("xpos", element.XPosRaw);
        targetBlock.SetProperty("ypos", element.YPosRaw);
        targetBlock.SetProperty("wide", element.WideRaw);
        targetBlock.SetProperty("tall", element.TallRaw);
        targetBlock.SetProperty("visible", element.Visible ? "1" : "0");

        if (element.IsAddedByEditor || targetBlock.FindProperty("enabled") is not null || !element.Enabled)
        {
            targetBlock.SetProperty("enabled", element.Enabled ? "1" : "0");
        }

        if (element.IsAddedByEditor || targetBlock.FindProperty("zpos") is not null || element.ZPos != 0)
        {
            targetBlock.SetProperty("zpos", element.ZPos.ToString(CultureInfo.InvariantCulture));
        }

        if (element.FgColorRaw is not null)
        {
            targetBlock.SetProperty("fgcolor_override", element.FgColorRaw);
            if (targetBlock.FindProperty("fgcolor") is not null)
            {
                targetBlock.SetProperty("fgcolor", element.FgColorRaw);
            }

            if (targetBlock.FindProperty("defaultFgColor_override") is not null)
            {
                targetBlock.SetProperty("defaultFgColor_override", element.FgColorRaw);
            }
        }

        if (element.Kind == HudElementKind.Rectangle)
        {
            var bgValue = element.BgColorRaw ?? element.FillColorRaw ?? "59 130 246 255";
            targetBlock.SetProperty("ControlName", "Panel");
            targetBlock.SetProperty("PaintBackgroundType", "0");
            targetBlock.SetProperty("paintbackground", "1");
            targetBlock.SetProperty("bgcolor_override", bgValue);
            targetBlock.RemoveProperty("fillcolor");
            targetBlock.SetProperty("tf2studio_shape", "rectangle");
        }
        else if (element.Kind == HudElementKind.Circle)
        {
            var fillValue = element.FillColorRaw ?? element.BgColorRaw ?? "220 38 38 255";
            targetBlock.SetProperty("PaintBackgroundType", "2");
            targetBlock.SetProperty("paintbackground", "1");
            targetBlock.SetProperty("fillcolor", fillValue);
            targetBlock.SetProperty("bgcolor_override", element.BgColorRaw ?? fillValue);
        }
        else
        {
            var hasExistingBg = targetBlock.FindProperty("bgcolor_override") is not null ||
                                targetBlock.FindProperty("bgcolor") is not null ||
                                targetBlock.FindProperty("defaultBgColor_override") is not null;

            if (element.BgColorRaw is not null && (element.BgColorModifiedByUser || hasExistingBg || element.IsAddedByEditor))
            {
                targetBlock.SetProperty("bgcolor_override", element.BgColorRaw);

                if (targetBlock.FindProperty("defaultBgColor_override") is not null)
                {
                    targetBlock.SetProperty("defaultBgColor_override", element.BgColorRaw);
                }

                if (targetBlock.FindProperty("infocus_bgcolor_override") is not null)
                {
                    targetBlock.SetProperty("infocus_bgcolor_override", element.BgColorRaw);
                }

                if (targetBlock.FindProperty("outoffocus_bgcolor_override") is not null)
                {
                    targetBlock.SetProperty("outoffocus_bgcolor_override", element.BgColorRaw);
                }

                if (targetBlock.FindProperty("fillcolor") is not null && element.FillColorRaw is null)
                {
                    targetBlock.SetProperty("fillcolor", element.BgColorRaw);
                }

                if (element.BgColorModifiedByUser &&
                    HudColor.TryParseRgba(element.BgColorRaw, out var bgParsed) &&
                    bgParsed.A > 0)
                {
                    targetBlock.SetProperty("paintbackground", "1");
                }
            }

            SetOrClearOptionalProperty(targetBlock, "fillcolor", element.FillColorRaw);
        }

        if (element.BorderModifiedByUser)
        {
            var isButton = element.ControlName.Contains("Button", StringComparison.OrdinalIgnoreCase);
            if (element.PaintBorder == false)
            {
                targetBlock.SetProperty("paintborder", "0");
                targetBlock.SetProperty("border", "NoBorder");
                if (isButton || targetBlock.FindProperty("border_default") is not null)
                {
                    targetBlock.SetProperty("border_default", "NoBorder");
                }

                if (isButton || targetBlock.FindProperty("border_armed") is not null)
                {
                    targetBlock.SetProperty("border_armed", "NoBorder");
                }
            }
            else if (!string.IsNullOrWhiteSpace(element.BorderName))
            {
                targetBlock.SetProperty("paintborder", "1");
                targetBlock.SetProperty("border", element.BorderName);
                if (isButton || targetBlock.FindProperty("border_default") is not null)
                {
                    targetBlock.SetProperty("border_default", element.BorderName);
                }

                if (isButton || targetBlock.FindProperty("border_armed") is not null)
                {
                    targetBlock.SetProperty("border_armed", element.BorderName);
                }
            }
        }

        SetOrClearOptionalProperty(targetBlock, "font", element.Font);
        SetOrClearOptionalProperty(targetBlock, "labelText", element.LabelText);
        if (element.Kind == HudElementKind.Text && targetBlock.FindProperty("textAlignment") is null)
        {
            targetBlock.SetProperty("textAlignment", "center");
        }

        SetOrClearOptionalProperty(targetBlock, "image", element.Image);
        if (element.ScaleImage || element.Kind is HudElementKind.Image or HudElementKind.Gif)
        {
            targetBlock.SetProperty("scaleImage", "1");
        }

        if (element.Alpha < 255 ||
            targetBlock.FindProperty("alpha") is not null ||
            element.Kind is HudElementKind.Rectangle or HudElementKind.Circle)
        {
            targetBlock.SetProperty("alpha", Math.Clamp(element.Alpha, 0, 255).ToString(CultureInfo.InvariantCulture));
        }

        if (element.Kind == HudElementKind.Circle)
        {
            targetBlock.SetProperty("tf2studio_shape", "circle");
        }
        else if (element.Kind == HudElementKind.Gif)
        {
            targetBlock.SetProperty("tf2studio_shape", "gif");
        }
    }

    private void CollectBaseBlocks(
        VdfDocument document,
        string? directory,
        Dictionary<string, (VdfBlockNode Block, bool Inherited)> mergedBlocks,
        int depth)
    {
        if (depth >= MaxBaseDepth || string.IsNullOrEmpty(directory))
        {
            return;
        }

        foreach (var directive in document.Children.OfType<VdfDirectiveNode>())
        {
            var baseRelative = ExtractBaseDirectivePath(directive.RawDirective);
            if (string.IsNullOrWhiteSpace(baseRelative))
            {
                continue;
            }

            var candidatePath = Path.GetFullPath(Path.Combine(directory, baseRelative));
            if (!File.Exists(candidatePath))
            {
                continue;
            }

            var baseDoc = _parser.Parse(File.ReadAllText(candidatePath));
            CollectBaseBlocks(baseDoc, Path.GetDirectoryName(candidatePath), mergedBlocks, depth + 1);

            if (baseDoc.FirstRootBlock is not null)
            {
                var baseRoot = ResolveElementsRootBlock(baseDoc.FirstRootBlock);
                if (baseRoot is not null)
                {
                    foreach (var child in baseRoot.Blocks)
                    {
                        if (IsVisualElementBlock(child))
                        {
                            mergedBlocks[child.Key] = (child, true);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// En pantallas de menú (backpackpanel.res, storepanel.res, mainmenuoverride.res, etc.),
    /// el archivo tiene un único bloque contenedor ("backpack_panel", "MainMenuOverride", etc.)
    /// que envuelve a los controles reales. Si ocurre eso, descender a ese contenedor.
    /// </summary>
    private static VdfBlockNode? ResolveElementsRootBlock(VdfBlockNode? rootBlock)
    {
        if (rootBlock is null)
        {
            return null;
        }

        var directVisualBlocks = rootBlock.Blocks.Where(IsVisualElementBlock).ToList();
        if (directVisualBlocks.Count == 1 &&
            directVisualBlocks[0].Blocks.Any(IsVisualElementBlock))
        {
            var onlyControl = directVisualBlocks[0].GetPropertyValue("ControlName") ?? string.Empty;
            if (!onlyControl.Contains("Button", StringComparison.OrdinalIgnoreCase))
            {
                return directVisualBlocks[0];
            }
        }

        return rootBlock;
    }

    private static string? ExtractBaseDirectivePath(string rawDirective)
    {
        if (!rawDirective.StartsWith("#base", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var firstQuote = rawDirective.IndexOf('"');
        var lastQuote = rawDirective.LastIndexOf('"');
        if (firstQuote >= 0 && lastQuote > firstQuote)
        {
            return rawDirective[(firstQuote + 1)..lastQuote];
        }

        return null;
    }

    private static bool IsVisualElementBlock(VdfBlockNode block)
    {
        if (string.IsNullOrWhiteSpace(block.Key) ||
            NonVisualBlockNames.Contains(block.Key) ||
            block.Key.EndsWith("_kv", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return block.FindProperty("ControlName") is not null ||
               block.FindProperty("fieldName") is not null ||
               block.FindProperty("xpos") is not null ||
               block.FindProperty("wide") is not null;
    }

    private static HudVisualElement BuildElement(VdfBlockNode block, bool inherited)
    {
        var controlName = block.GetPropertyValue("ControlName") ?? "EditablePanel";
        var fieldName = block.GetPropertyValue("fieldName") ?? block.Key;
        var image = block.GetPropertyValue("image");
        var labelText = block.GetPropertyValue("labelText");
        var shapeHint = block.GetPropertyValue("tf2studio_shape");

        var kind = InferElementKind(controlName, image, labelText, shapeHint);
        var visible = ParseBoolFlag(block.GetPropertyValue("visible"), defaultValue: true);
        var enabled = ParseBoolFlag(block.GetPropertyValue("enabled"), defaultValue: true);
        var zpos = int.TryParse(block.GetPropertyValue("zpos"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var z)
            ? z
            : 0;
        var alpha = int.TryParse(block.GetPropertyValue("alpha"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var a)
            ? Math.Clamp(a, 0, 255)
            : 255;

        var borderName = block.GetPropertyValue("border");
        var borderDefault = block.GetPropertyValue("border_default");
        var borderArmed = block.GetPropertyValue("border_armed");
        var paintBorderProp = block.GetPropertyValue("paintborder");
        bool? paintBorder = paintBorderProp is null
            ? null
            : ParseBoolFlag(paintBorderProp, defaultValue: true);

        return new HudVisualElement
        {
            Id = block.Key,
            ControlName = controlName,
            FieldName = fieldName,
            FriendlyName = HudControlDisplayNames.GetFriendlyName(block.Key, fieldName),
            Kind = kind,
            XPosRaw = block.GetPropertyValue("xpos") ?? "0",
            YPosRaw = block.GetPropertyValue("ypos") ?? "0",
            WideRaw = block.GetPropertyValue("wide") ?? "80",
            TallRaw = block.GetPropertyValue("tall") ?? "32",
            Visible = visible,
            Enabled = enabled,
            ZPos = zpos,
            FgColorRaw = block.GetPropertyValue("fgcolor_override")
                ?? block.GetPropertyValue("fgcolor")
                ?? block.GetPropertyValue("defaultFgColor_override"),
            BgColorRaw = block.GetPropertyValue("bgcolor_override")
                ?? block.GetPropertyValue("bgcolor")
                ?? block.GetPropertyValue("defaultBgColor_override"),
            FillColorRaw = block.GetPropertyValue("fillcolor"),
            Font = block.GetPropertyValue("font"),
            LabelText = labelText,
            Image = image,
            ImageDrawColorRaw = block.GetPropertyValue("drawColor")
                ?? block.GetPropertyValue("image_drawcolor"),
            ScaleImage = ParseBoolFlag(block.GetPropertyValue("scaleImage"), defaultValue: false),
            Alpha = alpha,
            BorderName = borderName,
            BorderDefaultName = borderDefault,
            BorderArmedName = borderArmed,
            PaintBorder = paintBorder,
            PinToSibling = block.GetPropertyValue("pin_to_sibling"),
            PinToSiblingCorner = block.GetPropertyValue("pin_to_sibling_corner"),
            PinCornerToSibling = block.GetPropertyValue("pin_corner_to_sibling"),
            IsInheritedFromBase = inherited,
            IsAddedByEditor = block.Key.StartsWith("TF2Studio_", StringComparison.OrdinalIgnoreCase),
            SourceBlock = block
        };
    }

    private void PopulateSubElements(HudVisualElement parent, VdfBlockNode block)
    {
        parent.SubElements.Clear();
        CollectSubElementsRecursive(
            parent,
            block,
            offsetX: 0,
            offsetY: 0,
            containerWidth: parent.CanvasWidth,
            containerHeight: parent.CanvasHeight,
            inheritedDrawColor: parent.ImageDrawColorRaw,
            depth: 0);
    }

    private void CollectSubElementsRecursive(
        HudVisualElement parent,
        VdfBlockNode containerBlock,
        double offsetX,
        double offsetY,
        double containerWidth,
        double containerHeight,
        string? inheritedDrawColor,
        int depth)
    {
        if (depth > 3)
        {
            return;
        }

        foreach (var subBlock in containerBlock.Blocks)
        {
            if (!IsVisualElementBlock(subBlock))
            {
                continue;
            }

            var subControl = subBlock.GetPropertyValue("ControlName") ?? "EditablePanel";
            var subRect = _layoutResolver.ResolveElement(
                subBlock.GetPropertyValue("xpos") ?? "0",
                subBlock.GetPropertyValue("ypos") ?? "0",
                subBlock.GetPropertyValue("wide") ?? "16",
                subBlock.GetPropertyValue("tall") ?? "16",
                Math.Max(16, containerWidth),
                Math.Max(16, containerHeight));

            var subDrawColor = subBlock.GetPropertyValue("drawColor")
                ?? subBlock.GetPropertyValue("image_drawcolor")
                ?? (string.Equals(subBlock.Key, "SubImage", StringComparison.OrdinalIgnoreCase)
                    ? inheritedDrawColor
                    : null);

            var subVisible = ParseBoolFlag(subBlock.GetPropertyValue("visible"), defaultValue: true);
            var subZPos = int.TryParse(subBlock.GetPropertyValue("zpos"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var sz)
                ? sz
                : depth;

            var absX = offsetX + subRect.X;
            var absY = offsetY + subRect.Y;

            parent.SubElements.Add(new HudSubElementPreview
            {
                Id = subBlock.Key,
                ControlName = subControl,
                X = absX,
                Y = absY,
                Width = subRect.Width,
                Height = subRect.Height,
                ZPos = subZPos,
                Visible = subVisible,
                Font = subBlock.GetPropertyValue("font"),
                LabelText = subBlock.GetPropertyValue("labelText"),
                Image = subBlock.GetPropertyValue("image"),
                ScaleImage = ParseBoolFlag(subBlock.GetPropertyValue("scaleImage"), defaultValue: true),
                ImageDrawColorRaw = subDrawColor,
                BorderName = subBlock.GetPropertyValue("border")
                    ?? subBlock.GetPropertyValue("border_default"),
                FgColorRaw = subBlock.GetPropertyValue("fgcolor_override")
                    ?? subBlock.GetPropertyValue("fgcolor")
                    ?? subBlock.GetPropertyValue("defaultFgColor_override")
                    ?? subBlock.GetPropertyValue("image_drawcolor"),
                BgColorRaw = subBlock.GetPropertyValue("bgcolor_override")
                    ?? subBlock.GetPropertyValue("bgcolor")
                    ?? subBlock.GetPropertyValue("defaultBgColor_override")
                    ?? subBlock.GetPropertyValue("fillcolor")
            });

            if (subVisible && subBlock.Blocks.Any(IsVisualElementBlock))
            {
                CollectSubElementsRecursive(
                    parent,
                    subBlock,
                    absX,
                    absY,
                    subRect.Width,
                    subRect.Height,
                    subDrawColor,
                    depth + 1);
            }
        }
    }

    private static HudElementKind InferElementKind(
        string controlName,
        string? image,
        string? labelText,
        string? shapeHint)
    {
        if (string.Equals(shapeHint, "rectangle", StringComparison.OrdinalIgnoreCase))
        {
            return HudElementKind.Rectangle;
        }

        if (string.Equals(shapeHint, "circle", StringComparison.OrdinalIgnoreCase))
        {
            return HudElementKind.Circle;
        }

        if (string.Equals(shapeHint, "gif", StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(image) && image.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)))
        {
            return HudElementKind.Gif;
        }

        var isButton = controlName.Contains("Button", StringComparison.OrdinalIgnoreCase);
        if (!isButton &&
            (controlName.Contains("Label", StringComparison.OrdinalIgnoreCase) ||
             (!string.IsNullOrWhiteSpace(labelText) && string.IsNullOrWhiteSpace(image))))
        {
            return HudElementKind.Text;
        }

        if (!isButton &&
            controlName.Contains("Image", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(image))
        {
            return HudElementKind.Image;
        }

        return HudElementKind.Control;
    }

    private static bool ParseBoolFlag(string? value, bool defaultValue)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        return value.Trim() switch
        {
            "0" or "false" or "False" => false,
            "1" or "true" or "True" => true,
            _ => defaultValue
        };
    }

    private static void SetOrClearOptionalProperty(VdfBlockNode block, string key, string? value)
    {
        if (value is not null)
        {
            block.SetProperty(key, value);
        }
    }
}

