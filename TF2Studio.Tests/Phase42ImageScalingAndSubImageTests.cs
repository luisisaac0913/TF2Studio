using System.Buffers.Binary;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase42ImageScalingAndSubImageTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase42ImageScalingAndSubImageTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase42Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static string ResolveTemplateDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Templates", "DefaultTF2");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("No se encontró Templates/DefaultTF2.");
    }

    private static void WriteMinimalPngHeader(string filePath, int width, int height)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        var bytes = new byte[32];
        byte[] sig = [137, 80, 78, 71, 13, 10, 26, 10];
        sig.CopyTo(bytes, 0);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(8, 4), 13);
        bytes[12] = (byte)'I';
        bytes[13] = (byte)'H';
        bytes[14] = (byte)'D';
        bytes[15] = (byte)'R';
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20, 4), height);
        bytes[24] = 8;
        bytes[25] = 6;
        File.WriteAllBytes(filePath, bytes);
    }

    private StudioProject CreateProjectWithFiles(params string[] relativePaths)
    {
        var projectDir = Path.Combine(_tempRoot, $"Hud_{Guid.NewGuid():N}");
        Directory.CreateDirectory(projectDir);

        var templateRoot = ResolveTemplateDirectory();
        foreach (var rel in relativePaths)
        {
            var src = Path.Combine(templateRoot, rel.Replace('/', Path.DirectorySeparatorChar));
            var dst = Path.Combine(projectDir, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Copy(src, dst, overwrite: true);
        }

        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "Phase42TestHud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, ".tf2studio.json"),
            CopiedFromDefaultTemplate = true
        };
    }

    private static HudScreenService CreateScreenService(out VdfParser parser, out VguiLayoutResolver resolver)
    {
        parser = new VdfParser();
        resolver = new VguiLayoutResolver();
        var screenParser = new HudScreenParser(parser, resolver);
        return new HudScreenService(parser, new VdfSerializer(), screenParser);
    }

    [Fact]
    public async Task Scout_ClassSelection_Fill_FitAspectCentered_And_OriginalUnscaled_Persist_Lossless()
    {
        var project = CreateProjectWithFiles("resource/ui/classselection.res");
        var pngPath = Path.Combine(project.RootDirectory, "materials", "vgui", "tf2studio", "scout_wide.png");
        WriteMinimalPngHeader(pngPath, 128, 64);

        var screenService = CreateScreenService(out var parser, out _);
        var classSpec = HudScreenCatalog.FindById("class_select")!;
        var loadResult = await screenService.LoadScreenAsync(project, classSpec);
        Assert.True(loadResult.IsSuccess);

        var doc = loadResult.Value!;
        var scout = doc.Elements.First(e => string.Equals(e.Id, "scout", StringComparison.OrdinalIgnoreCase));
        Assert.True(scout.GetCapabilities(scout.NestedChildren.Count > 0).SupportsImage);

        var subImage = scout.NestedChildren.First(c => string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase));

        // 1. Llenar contenedor sobre imagen personalizada
        subImage.Image = "tf2studio/scout_wide";
        subImage.ImageModifiedByUser = true;
        scout.Image = "tf2studio/scout_wide";
        scout.ImageModifiedByUser = true;

        HudImageFitCalculator.ApplyImageFit(subImage, HudImageFitMode.FillContainer, scout);
        Assert.True(subImage.ScaleImage);
        Assert.Equal(0, Math.Round(subImage.CanvasX - scout.CanvasX));
        Assert.Equal(0, Math.Round(subImage.CanvasY - scout.CanvasY));
        Assert.Equal(Math.Round(scout.CanvasWidth), Math.Round(subImage.CanvasWidth));
        Assert.Equal(Math.Round(scout.CanvasHeight), Math.Round(subImage.CanvasHeight));

        var saveFill = await screenService.SaveScreenAsync(doc);
        Assert.True(saveFill.IsSuccess);

        var classSelectionPath = Path.Combine(project.RootDirectory, "resource", "ui", "classselection.res");
        var parsedFill = parser.Parse(await File.ReadAllTextAsync(classSelectionPath));
        var savedScoutFill = parsedFill.FirstRootBlock!.FindBlock("scout")!;
        var savedSubFill = savedScoutFill.FindBlock("SubImage")!;
        Assert.Equal("tf2studio/scout_wide", savedSubFill.GetPropertyValue("image"));
        Assert.Equal("1", savedSubFill.GetPropertyValue("scaleImage"));
        Assert.Equal("0", savedSubFill.GetPropertyValue("xpos"));
        Assert.Equal("0", savedSubFill.GetPropertyValue("ypos"));
        Assert.Equal("50", savedSubFill.GetPropertyValue("wide"));
        Assert.Equal("100", savedSubFill.GetPropertyValue("tall"));
        Assert.Equal("tf2studio/scout_wide", savedScoutFill.GetPropertyValue("image_default"));
        Assert.Equal("tf2studio/scout_wide", savedScoutFill.GetPropertyValue("image_armed"));

        // 2. Redimensionar botón a 100x200 y aplicar Ajustar manteniendo proporción (Centrado)
        scout.CanvasWidth = 100;
        scout.CanvasHeight = 200;
        scout.WideRaw = "100";
        scout.TallRaw = "200";
        scout.BoundsModifiedByUser = true;

        var dims = HudImageFitCalculator.TryReadNaturalDimensions(project.RootDirectory, subImage.Image);
        Assert.NotNull(dims);
        Assert.Equal((128, 64), dims.Value);

        HudImageFitCalculator.ApplyImageFit(subImage, HudImageFitMode.FitAspectCentered, scout, dims.Value.Width, dims.Value.Height);
        Assert.Equal("0", subImage.XPosRaw);
        Assert.Equal("75", subImage.YPosRaw);
        Assert.Equal("100", subImage.WideRaw);
        Assert.Equal("50", subImage.TallRaw);
        Assert.True(subImage.ScaleImage);

        var saveFit = await screenService.SaveScreenAsync(doc);
        Assert.True(saveFit.IsSuccess);

        var parsedFit = parser.Parse(await File.ReadAllTextAsync(classSelectionPath));
        var savedSubFit = parsedFit.FirstRootBlock!.FindBlock("scout")!.FindBlock("SubImage")!;
        Assert.Equal("0", savedSubFit.GetPropertyValue("xpos"));
        Assert.Equal("75", savedSubFit.GetPropertyValue("ypos"));
        Assert.Equal("100", savedSubFit.GetPropertyValue("wide"));
        Assert.Equal("50", savedSubFit.GetPropertyValue("tall"));
        Assert.Equal("1", savedSubFit.GetPropertyValue("scaleImage"));

        // 3. Reajuste automático al redimensionar el botón padre a 120x240
        scout.CanvasWidth = 120;
        scout.CanvasHeight = 240;
        HudImageFitCalculator.SyncSubImageWithParentButtonResize(scout, 100, 200, project.RootDirectory);
        Assert.Equal("0", subImage.XPosRaw);
        Assert.Equal("90", subImage.YPosRaw);
        Assert.Equal("120", subImage.WideRaw);
        Assert.Equal("60", subImage.TallRaw);

        // 4. Tamaño original (scaleImage "0") debe persistir sin sobrescribirse a "1"
        HudImageFitCalculator.ApplyImageFit(subImage, HudImageFitMode.OriginalUnscaled, scout, dims.Value.Width, dims.Value.Height);
        Assert.False(subImage.ScaleImage);

        var saveUnscaled = await screenService.SaveScreenAsync(doc);
        Assert.True(saveUnscaled.IsSuccess);

        var parsedUnscaled = parser.Parse(await File.ReadAllTextAsync(classSelectionPath));
        var savedScoutUnscaled = parsedUnscaled.FirstRootBlock!.FindBlock("scout")!;
        Assert.Equal("0", savedScoutUnscaled.FindBlock("SubImage")!.GetPropertyValue("scaleImage"));
        Assert.Equal("0", savedScoutUnscaled.GetPropertyValue("scaleImage"));
    }

    [Fact]
    public async Task Standalone_ImagePanel_FitAspectCentered_And_ScaleImageZero_Persist_Lossless()
    {
        var project = CreateProjectWithFiles("resource/ui/hudplayerhealth.res");
        var pngPath = Path.Combine(project.RootDirectory, "materials", "vgui", "tf2studio", "heart_wide.png");
        WriteMinimalPngHeader(pngPath, 64, 32);

        var screenService = CreateScreenService(out var parser, out _);
        var healthSpec = HudScreenCatalog.FindById("health")!;
        var doc = (await screenService.LoadScreenAsync(project, healthSpec)).Value!;

        var healthImg = doc.Elements.First(e => string.Equals(e.Id, "PlayerStatusHealthImage", StringComparison.OrdinalIgnoreCase));
        healthImg.Image = "tf2studio/heart_wide";
        healthImg.ImageModifiedByUser = true;
        healthImg.CanvasX = 100;
        healthImg.CanvasY = 100;
        healthImg.CanvasWidth = 60;
        healthImg.CanvasHeight = 60;
        healthImg.XPosRaw = (100 - healthImg.ParentOffsetX).ToString();
        healthImg.YPosRaw = (100 - healthImg.ParentOffsetY).ToString();
        healthImg.WideRaw = "60";
        healthImg.TallRaw = "60";
        healthImg.BoundsModifiedByUser = true;

        var dims = HudImageFitCalculator.TryReadNaturalDimensions(project.RootDirectory, healthImg.Image);
        Assert.Equal((64, 32), dims);

        HudImageFitCalculator.ApplyImageFit(healthImg, HudImageFitMode.FitAspectCentered, parentButton: null, dims!.Value.Width, dims.Value.Height);
        Assert.Equal(60, Math.Round(healthImg.CanvasWidth));
        Assert.Equal(30, Math.Round(healthImg.CanvasHeight));
        Assert.Equal(115, Math.Round(healthImg.CanvasY));
        Assert.True(healthImg.ScaleImage);

        var healthPath = Path.Combine(project.RootDirectory, "resource", "ui", "hudplayerhealth.res");
        Assert.True((await screenService.SaveScreenAsync(doc)).IsSuccess);
        var parsedFit = parser.Parse(await File.ReadAllTextAsync(healthPath));
        var savedBlock = parsedFit.FirstRootBlock!.FindBlock("PlayerStatusHealthImage")!;
        Assert.Equal("tf2studio/heart_wide", savedBlock.GetPropertyValue("image"));
        Assert.Equal("60", savedBlock.GetPropertyValue("wide"));
        Assert.Equal("30", savedBlock.GetPropertyValue("tall"));
        Assert.Equal("1", savedBlock.GetPropertyValue("scaleImage"));

        // Cambiar a Tamaño original (scaleImage "0") y validar persistencia real
        HudImageFitCalculator.ApplyImageFit(healthImg, HudImageFitMode.OriginalUnscaled, parentButton: null, dims.Value.Width, dims.Value.Height);
        Assert.False(healthImg.ScaleImage);
        Assert.True((await screenService.SaveScreenAsync(doc)).IsSuccess);

        var parsedZero = parser.Parse(await File.ReadAllTextAsync(healthPath));
        var savedZero = parsedZero.FirstRootBlock!.FindBlock("PlayerStatusHealthImage")!;
        Assert.Equal("0", savedZero.GetPropertyValue("scaleImage"));
    }

    [Fact]
    public async Task PopulateSubElements_Overlays_InMemory_SubImage_Bounds_And_ScaleImage()
    {
        var project = CreateProjectWithFiles("resource/ui/classselection.res");
        var pngPath = Path.Combine(project.RootDirectory, "materials", "vgui", "tf2studio", "scout_badge.png");
        WriteMinimalPngHeader(pngPath, 64, 32);

        var screenService = CreateScreenService(out _, out var resolver);
        var classSpec = HudScreenCatalog.FindById("class_select")!;
        var doc = (await screenService.LoadScreenAsync(project, classSpec)).Value!;

        var scout = doc.Elements.First(e => string.Equals(e.Id, "scout", StringComparison.OrdinalIgnoreCase));
        var subImage = scout.NestedChildren.First(c => string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase));
        subImage.Image = "tf2studio/scout_badge";
        subImage.ImageModifiedByUser = true;
        HudImageFitCalculator.ApplyImageFit(subImage, HudImageFitMode.FitAspectCentered, scout, 64, 32);

        HudScreenParser.PopulateSubElements(resolver, scout, scout.SourceBlock!, scout.CanvasWidth, scout.CanvasHeight);
        var subRender = Assert.Single(scout.SubElements);
        Assert.Equal("tf2studio/scout_badge", subRender.Image);
        Assert.True(subRender.ScaleImage);
        Assert.Equal(50, Math.Round(subRender.Width));
        Assert.Equal(25, Math.Round(subRender.Height));
        Assert.Equal(38, Math.Round(subRender.Y));

        HudImageFitCalculator.ApplyImageFit(subImage, HudImageFitMode.OriginalUnscaled, scout, 64, 32);
        HudScreenParser.PopulateSubElements(resolver, scout, scout.SourceBlock!, scout.CanvasWidth, scout.CanvasHeight);
        var unscaledSubRender = Assert.Single(scout.SubElements);
        Assert.False(unscaledSubRender.ScaleImage);
    }

    [Fact]
    public async Task CustomActionButton_In_MainMenu_Image_And_Resize_FillContainer_With_ScaleImage1()
    {
        var project = CreateProjectWithFiles("resource/ui/mainmenuoverride.res");
        var pngPath = Path.Combine(project.RootDirectory, "materials", "vgui", "tf2studio", "custom_banner.png");
        WriteMinimalPngHeader(pngPath, 256, 64);

        var screenService = CreateScreenService(out var parser, out var resolver);
        var mainMenuSpec = HudScreenCatalog.FindById("main_menu")!;
        var loadResult = await screenService.LoadScreenAsync(project, mainMenuSpec);
        Assert.True(loadResult.IsSuccess);

        var doc = loadResult.Value!;

        // 1. Botón de acción TF2 con SubImage asignado y redimensionado a un ancho mayor (180x34 -> 320x64)
        var actionBtn = new HudVisualElement
        {
            Id = "TF2Studio_ActionButton_1",
            FieldName = "TF2Studio_ActionButton_1",
            ControlName = "CExButton",
            Kind = HudElementKind.ActionButton,
            XPosRaw = "c-90",
            YPosRaw = "c-17",
            WideRaw = "180",
            TallRaw = "34",
            CanvasX = 337,
            CanvasY = 223,
            CanvasWidth = 180,
            CanvasHeight = 34,
            Visible = true,
            Enabled = true,
            ZPos = 20,
            LabelText = "Inventario",
            Font = "HudFontSmallBold",
            FgColorRaw = "235 226 202 255",
            BgColorRaw = "46 43 42 230",
            BgColorModifiedByUser = true,
            CommandRaw = "engine open_charinfo",
            Alpha = 255,
            IsAddedByEditor = true
        };

        Assert.True(actionBtn.GetCapabilities().SupportsImage);
        doc.Elements.Add(actionBtn);

        var subImage = screenService.MaterializeChildSubBlock(doc, actionBtn, "SubImage", "ImagePanel");
        Assert.NotNull(subImage);
        subImage!.Image = "tf2studio/custom_banner";
        subImage.ImageModifiedByUser = true;
        actionBtn.Image = "tf2studio/custom_banner";
        actionBtn.ImageModifiedByUser = true;
        HudImageFitCalculator.ApplyImageFit(subImage, HudImageFitMode.FillContainer, actionBtn);

        // Redimensionar botón padre a un ancho mayor (320x64)
        actionBtn.CanvasWidth = 320;
        actionBtn.CanvasHeight = 64;
        actionBtn.WideRaw = "320";
        actionBtn.TallRaw = "64";
        actionBtn.BoundsModifiedByUser = true;
        HudImageFitCalculator.SyncSubImageWithParentButtonResize(actionBtn, 180, 34, project.RootDirectory);

        Assert.Equal("0", subImage.XPosRaw);
        Assert.Equal("0", subImage.YPosRaw);
        Assert.Equal("320", subImage.WideRaw);
        Assert.Equal("64", subImage.TallRaw);
        Assert.True(subImage.ScaleImage);

        // 2. Segundo Botón de acción TF2 al que solo se le asignó Image directo antes de guardar
        var actionBtnDirect = new HudVisualElement
        {
            Id = "TF2Studio_ActionButton_2",
            FieldName = "TF2Studio_ActionButton_2",
            ControlName = "CExButton",
            Kind = HudElementKind.ActionButton,
            XPosRaw = "c-150",
            YPosRaw = "c-60",
            WideRaw = "300",
            TallRaw = "50",
            CanvasX = 277,
            CanvasY = 180,
            CanvasWidth = 300,
            CanvasHeight = 50,
            Visible = true,
            Enabled = true,
            ZPos = 21,
            LabelText = "Tienda",
            Font = "HudFontSmallBold",
            CommandRaw = "engine open_store",
            Image = "tf2studio/custom_banner",
            ImageModifiedByUser = true,
            ScaleImage = true,
            ScaleImageModifiedByUser = true,
            Alpha = 255,
            IsAddedByEditor = true
        };
        doc.Elements.Add(actionBtnDirect);

        var saveResult = await screenService.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess);

        var mainMenuPath = Path.Combine(project.RootDirectory, "resource", "ui", "mainmenuoverride.res");
        var savedVdf = parser.Parse(await File.ReadAllTextAsync(mainMenuPath));
        var rootBlock = savedVdf.FirstRootBlock!;

        var savedBtn1 = rootBlock.FindBlock("TF2Studio_ActionButton_1")!;
        Assert.Equal("CExImageButton", savedBtn1.GetPropertyValue("ControlName"));
        Assert.Equal("1", savedBtn1.GetPropertyValue("scaleImage"));
        var savedSub1 = savedBtn1.FindBlock("SubImage")!;
        Assert.Equal("0", savedSub1.GetPropertyValue("xpos"));
        Assert.Equal("0", savedSub1.GetPropertyValue("ypos"));
        Assert.Equal("320", savedSub1.GetPropertyValue("wide"));
        Assert.Equal("64", savedSub1.GetPropertyValue("tall"));
        Assert.Equal("1", savedSub1.GetPropertyValue("scaleImage"));
        Assert.Equal("tf2studio/custom_banner", savedSub1.GetPropertyValue("image"));

        var savedBtn2 = rootBlock.FindBlock("TF2Studio_ActionButton_2")!;
        Assert.Equal("CExImageButton", savedBtn2.GetPropertyValue("ControlName"));
        var savedSub2 = savedBtn2.FindBlock("SubImage")!;
        Assert.Equal("0", savedSub2.GetPropertyValue("xpos"));
        Assert.Equal("0", savedSub2.GetPropertyValue("ypos"));
        Assert.Equal("300", savedSub2.GetPropertyValue("wide"));
        Assert.Equal("50", savedSub2.GetPropertyValue("tall"));
        Assert.Equal("1", savedSub2.GetPropertyValue("scaleImage"));
        Assert.Equal("tf2studio/custom_banner", savedSub2.GetPropertyValue("image"));

        // Verificar recarga y vista previa en subelementos
        var reloadedDoc = (await screenService.LoadScreenAsync(project, mainMenuSpec)).Value!;
        var reloadedBtn1 = reloadedDoc.Elements.First(e => string.Equals(e.Id, "TF2Studio_ActionButton_1", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HudElementKind.ActionButton, reloadedBtn1.Kind);
        Assert.Equal("CExImageButton", reloadedBtn1.ControlName);
        HudScreenParser.PopulateSubElements(resolver, reloadedBtn1, reloadedBtn1.SourceBlock!, reloadedBtn1.CanvasWidth, reloadedBtn1.CanvasHeight);
        var renderedSub = Assert.Single(reloadedBtn1.SubElements);
        Assert.Equal(0, Math.Round(renderedSub.X));
        Assert.Equal(0, Math.Round(renderedSub.Y));
        Assert.Equal(320, Math.Round(renderedSub.Width));
        Assert.Equal(64, Math.Round(renderedSub.Height));
        Assert.True(renderedSub.ScaleImage);
    }
}
