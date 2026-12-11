using System.Buffers.Binary;
using System.Globalization;
using TF2Studio.HUD.Models;

namespace TF2Studio.HUD.Layout;

public enum HudImageFitMode
{
    FillContainer = 0,
    FitAspectCentered = 1,
    OriginalUnscaled = 2
}

public readonly record struct HudImageFitResult(
    int X,
    int Y,
    int Wide,
    int Tall,
    bool ScaleImage);

/// <summary>
/// Calcula ajustes de imagen (llenar contenedor, proporción centrada y tamaño original)
/// para ImagePanel y SubImage dentro de CExImageButton, leyendo dimensiones PNG/VTF sin dependencias externas.
/// </summary>
public static class HudImageFitCalculator
{
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    public static bool IsImageCapableButton(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        return element.Kind == HudElementKind.ActionButton ||
               element.ControlName.Contains("ImageButton", StringComparison.OrdinalIgnoreCase) ||
               (element.ControlName.Contains("Button", StringComparison.OrdinalIgnoreCase) &&
                (element.HasSubImageBlock || !string.IsNullOrWhiteSpace(element.Image)));
    }

    public static HudImageFitMode InferFitMode(HudVisualElement imageElement, HudVisualElement? parentButton = null)
    {
        ArgumentNullException.ThrowIfNull(imageElement);

        if (!imageElement.ScaleImage)
        {
            return HudImageFitMode.OriginalUnscaled;
        }

        if (parentButton is not null)
        {
            var localX = imageElement.CanvasX - parentButton.CanvasX;
            var localY = imageElement.CanvasY - parentButton.CanvasY;
            var fillsParent = Math.Abs(localX) <= 1.5 &&
                              Math.Abs(localY) <= 1.5 &&
                              Math.Abs(imageElement.CanvasWidth - parentButton.CanvasWidth) <= 1.5 &&
                              Math.Abs(imageElement.CanvasHeight - parentButton.CanvasHeight) <= 1.5;
            return fillsParent ? HudImageFitMode.FillContainer : HudImageFitMode.FitAspectCentered;
        }

        return HudImageFitMode.FillContainer;
    }

    public static (int Width, int Height)? TryReadNaturalDimensions(
        string? projectRootDirectory,
        string? vguiImageValue,
        Func<string, (int Width, int Height)?>? fallbackTextureLookup = null)
    {
        if (string.IsNullOrWhiteSpace(vguiImageValue))
        {
            return null;
        }

        var trimmed = vguiImageValue.Trim();
        if (!string.IsNullOrWhiteSpace(projectRootDirectory) && Directory.Exists(projectRootDirectory))
        {
            var normalized = trimmed.Replace('/', Path.DirectorySeparatorChar);
            var cleanRel = normalized.TrimStart('.', Path.DirectorySeparatorChar);
            if (cleanRel.StartsWith($"vgui{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                cleanRel = cleanRel[5..];
            }

            string[] candidates =
            [
                Path.Combine(projectRootDirectory, "materials", "vgui", $"{cleanRel}.png"),
                Path.Combine(projectRootDirectory, "materials", "vgui", $"{cleanRel}.vtf"),
                Path.Combine(projectRootDirectory, "materials", "vgui", normalized),
                Path.Combine(projectRootDirectory, "materials", $"{cleanRel}.vtf"),
                Path.Combine(projectRootDirectory, "materials", cleanRel),
                Path.Combine(projectRootDirectory, normalized)
            ];

            foreach (var candidate in candidates)
            {
                if (!File.Exists(candidate))
                {
                    continue;
                }

                if (candidate.EndsWith(".png", StringComparison.OrdinalIgnoreCase) &&
                    TryReadPngDimensionsFromFile(candidate, out var pngDims))
                {
                    return pngDims;
                }

                if (candidate.EndsWith(".vtf", StringComparison.OrdinalIgnoreCase) &&
                    TryReadVtfDimensionsFromFile(candidate, out var vtfDims))
                {
                    return vtfDims;
                }
            }
        }

        return fallbackTextureLookup?.Invoke(trimmed);
    }

    public static bool TryReadPngDimensionsFromFile(string filePath, out (int Width, int Height) dimensions)
    {
        dimensions = default;
        try
        {
            Span<byte> header = stackalloc byte[24];
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (fs.Read(header) < 24 || !header[..8].SequenceEqual(PngSignature))
            {
                return false;
            }

            if (header[12] != (byte)'I' || header[13] != (byte)'H' || header[14] != (byte)'D' || header[15] != (byte)'R')
            {
                return false;
            }

            var w = BinaryPrimitives.ReadInt32BigEndian(header[16..20]);
            var h = BinaryPrimitives.ReadInt32BigEndian(header[20..24]);
            if (w <= 0 || h <= 0)
            {
                return false;
            }

            dimensions = (w, h);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryReadVtfDimensionsFromFile(string filePath, out (int Width, int Height) dimensions)
    {
        dimensions = default;
        try
        {
            Span<byte> header = stackalloc byte[20];
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (fs.Read(header) < 20 ||
                header[0] != (byte)'V' || header[1] != (byte)'T' || header[2] != (byte)'F' || header[3] != 0)
            {
                return false;
            }

            var w = (int)BinaryPrimitives.ReadUInt16LittleEndian(header[16..18]);
            var h = (int)BinaryPrimitives.ReadUInt16LittleEndian(header[18..20]);
            if (w <= 0 || h <= 0)
            {
                return false;
            }

            dimensions = (w, h);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static HudImageFitResult CalculateSubImageFit(
        double containerWidth,
        double containerHeight,
        HudImageFitMode mode,
        int naturalWidth = 0,
        int naturalHeight = 0)
    {
        var boxW = Math.Max(1, (int)Math.Round(Math.Max(1.0, containerWidth)));
        var boxH = Math.Max(1, (int)Math.Round(Math.Max(1.0, containerHeight)));

        switch (mode)
        {
            case HudImageFitMode.FitAspectCentered:
            {
                int fitW;
                int fitH;
                if (naturalWidth > 0 && naturalHeight > 0)
                {
                    var scale = Math.Min(boxW / (double)naturalWidth, boxH / (double)naturalHeight);
                    fitW = Math.Clamp((int)Math.Round(naturalWidth * scale), 1, boxW);
                    fitH = Math.Clamp((int)Math.Round(naturalHeight * scale), 1, boxH);
                }
                else
                {
                    var side = Math.Max(1, Math.Min(boxW, boxH));
                    fitW = side;
                    fitH = side;
                }

                var x = (int)Math.Round((boxW - fitW) / 2.0);
                var y = (int)Math.Round((boxH - fitH) / 2.0);
                return new HudImageFitResult(x, y, fitW, fitH, ScaleImage: true);
            }

            case HudImageFitMode.OriginalUnscaled:
            {
                if (naturalWidth > 0 && naturalHeight > 0 && naturalWidth <= boxW && naturalHeight <= boxH)
                {
                    var x = (int)Math.Round((boxW - naturalWidth) / 2.0);
                    var y = (int)Math.Round((boxH - naturalHeight) / 2.0);
                    return new HudImageFitResult(x, y, naturalWidth, naturalHeight, ScaleImage: false);
                }

                return new HudImageFitResult(0, 0, boxW, boxH, ScaleImage: false);
            }

            default:
                return new HudImageFitResult(0, 0, boxW, boxH, ScaleImage: true);
        }
    }

    public static void ApplyImageFit(
        HudVisualElement targetElement,
        HudImageFitMode mode,
        HudVisualElement? parentButton = null,
        int naturalWidth = 0,
        int naturalHeight = 0,
        VguiLayoutResolver? layoutResolver = null,
        bool allowRelativeTokens = true)
    {
        ArgumentNullException.ThrowIfNull(targetElement);

        if (parentButton is not null)
        {
            var fit = CalculateSubImageFit(
                parentButton.CanvasWidth,
                parentButton.CanvasHeight,
                mode,
                naturalWidth,
                naturalHeight);

            targetElement.XPosRaw = fit.X.ToString(CultureInfo.InvariantCulture);
            targetElement.YPosRaw = fit.Y.ToString(CultureInfo.InvariantCulture);
            targetElement.WideRaw = fit.Wide.ToString(CultureInfo.InvariantCulture);
            targetElement.TallRaw = fit.Tall.ToString(CultureInfo.InvariantCulture);
            targetElement.ParentOffsetX = parentButton.CanvasX;
            targetElement.ParentOffsetY = parentButton.CanvasY;
            targetElement.ParentContainerWidth = parentButton.CanvasWidth;
            targetElement.ParentContainerHeight = parentButton.CanvasHeight;
            targetElement.CanvasX = Math.Round(parentButton.CanvasX + fit.X, 1);
            targetElement.CanvasY = Math.Round(parentButton.CanvasY + fit.Y, 1);
            targetElement.CanvasWidth = fit.Wide;
            targetElement.CanvasHeight = fit.Tall;
            targetElement.BoundsModifiedByUser = true;
            targetElement.ScaleImage = fit.ScaleImage;
            targetElement.ScaleImageModifiedByUser = true;

            if (IsImageCapableButton(parentButton))
            {
                parentButton.ScaleImage = fit.ScaleImage;
                parentButton.ScaleImageModifiedByUser = true;
            }

            return;
        }

        if (mode == HudImageFitMode.FitAspectCentered && naturalWidth > 0 && naturalHeight > 0)
        {
            var boxW = Math.Max(1.0, targetElement.CanvasWidth);
            var boxH = Math.Max(1.0, targetElement.CanvasHeight);
            var scale = Math.Min(boxW / naturalWidth, boxH / naturalHeight);
            var fitW = Math.Clamp(Math.Round(naturalWidth * scale), 1.0, boxW);
            var fitH = Math.Clamp(Math.Round(naturalHeight * scale), 1.0, boxH);
            var nextCanvasX = Math.Round(targetElement.CanvasX + (boxW - fitW) / 2.0, 1);
            var nextCanvasY = Math.Round(targetElement.CanvasY + (boxH - fitH) / 2.0, 1);
            var resolver = layoutResolver ?? new VguiLayoutResolver();
            var containerW = targetElement.ParentContainerWidth ?? resolver.CanvasWidth;
            var containerH = targetElement.ParentContainerHeight ?? resolver.CanvasHeight;
            var localX = nextCanvasX - targetElement.ParentOffsetX;
            var localY = nextCanvasY - targetElement.ParentOffsetY;
            var canRelative = allowRelativeTokens &&
                              HudAnchorCalculator.CanChildUseRelativeAnchors(targetElement, resolver.CanvasWidth, resolver.CanvasHeight);

            targetElement.CanvasX = nextCanvasX;
            targetElement.CanvasY = nextCanvasY;
            targetElement.CanvasWidth = fitW;
            targetElement.CanvasHeight = fitH;
            targetElement.XPosRaw = resolver.ToVguiCoordinate(
                localX, containerW, fitW, targetElement.XPosRaw, autoAnchorByZone: false, isHorizontal: true, allowRelativeTokens: canRelative);
            targetElement.YPosRaw = resolver.ToVguiCoordinate(
                localY, containerH, fitH, targetElement.YPosRaw, autoAnchorByZone: false, isHorizontal: false, allowRelativeTokens: canRelative);
            targetElement.WideRaw = resolver.ToVguiSize(fitW, containerW, canRelative ? targetElement.WideRaw : null);
            targetElement.TallRaw = resolver.ToVguiSize(fitH, containerH, canRelative ? targetElement.TallRaw : null);
            targetElement.BoundsModifiedByUser = true;
        }

        targetElement.ScaleImage = mode != HudImageFitMode.OriginalUnscaled;
        targetElement.ScaleImageModifiedByUser = true;
    }

    public static void SyncSubImageWithParentButtonResize(
        HudVisualElement buttonElement,
        double oldWidth,
        double oldHeight,
        string? projectRootDirectory = null,
        Func<string, (int Width, int Height)?>? fallbackTextureLookup = null)
    {
        ArgumentNullException.ThrowIfNull(buttonElement);

        if (buttonElement.NestedChildren.FirstOrDefault(c =>
                string.Equals(c.Id, "SubButton", StringComparison.OrdinalIgnoreCase)) is { } subButton)
        {
            var sbOldW = Math.Max(1.0, oldWidth);
            var sbOldH = Math.Max(1.0, oldHeight);
            var sbLocalX = subButton.CanvasX - buttonElement.CanvasX;
            var sbLocalY = subButton.CanvasY - buttonElement.CanvasY;
            var sbWasFilling = Math.Abs(sbLocalX) <= 1.5 &&
                               Math.Abs(sbLocalY) <= 1.5 &&
                               Math.Abs(subButton.CanvasWidth - sbOldW) <= 1.5 &&
                               Math.Abs(subButton.CanvasHeight - sbOldH) <= 1.5;
            if (sbWasFilling)
            {
                var nextW = Math.Max(1, (int)Math.Round(Math.Max(1.0, buttonElement.CanvasWidth)));
                var nextH = Math.Max(1, (int)Math.Round(Math.Max(1.0, buttonElement.CanvasHeight)));
                subButton.XPosRaw = "0";
                subButton.YPosRaw = "0";
                subButton.WideRaw = nextW.ToString(CultureInfo.InvariantCulture);
                subButton.TallRaw = nextH.ToString(CultureInfo.InvariantCulture);
                subButton.ParentOffsetX = buttonElement.CanvasX;
                subButton.ParentOffsetY = buttonElement.CanvasY;
                subButton.ParentContainerWidth = buttonElement.CanvasWidth;
                subButton.ParentContainerHeight = buttonElement.CanvasHeight;
                subButton.CanvasX = buttonElement.CanvasX;
                subButton.CanvasY = buttonElement.CanvasY;
                subButton.CanvasWidth = nextW;
                subButton.CanvasHeight = nextH;
                subButton.BoundsModifiedByUser = true;
            }

            SyncSubImageWithParentButtonResize(subButton, oldWidth, oldHeight, projectRootDirectory, fallbackTextureLookup);
        }

        var subImage = buttonElement.NestedChildren.FirstOrDefault(c =>
            string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase));
        if (subImage is null)
        {
            return;
        }

        var prevW = Math.Max(1.0, oldWidth);
        var prevH = Math.Max(1.0, oldHeight);
        var localX = subImage.CanvasX - buttonElement.CanvasX;
        var localY = subImage.CanvasY - buttonElement.CanvasY;
        var wasFilling = subImage.ScaleImage &&
                         Math.Abs(localX) <= 1.5 &&
                         Math.Abs(localY) <= 1.5 &&
                         Math.Abs(subImage.CanvasWidth - prevW) <= 1.5 &&
                         Math.Abs(subImage.CanvasHeight - prevH) <= 1.5;

        if (!subImage.ScaleImage)
        {
            var dims = TryReadNaturalDimensions(projectRootDirectory, subImage.Image, fallbackTextureLookup);
            ApplyImageFit(
                subImage,
                HudImageFitMode.OriginalUnscaled,
                buttonElement,
                dims?.Width ?? 0,
                dims?.Height ?? 0);
            return;
        }

        if (wasFilling)
        {
            ApplyImageFit(subImage, HudImageFitMode.FillContainer, buttonElement);
            return;
        }

        var currentDims = TryReadNaturalDimensions(projectRootDirectory, subImage.Image, fallbackTextureLookup);
        var ratioW = currentDims?.Width ?? Math.Max(1, (int)Math.Round(subImage.CanvasWidth));
        var ratioH = currentDims?.Height ?? Math.Max(1, (int)Math.Round(subImage.CanvasHeight));
        ApplyImageFit(subImage, HudImageFitMode.FitAspectCentered, buttonElement, ratioW, ratioH);
    }
}

