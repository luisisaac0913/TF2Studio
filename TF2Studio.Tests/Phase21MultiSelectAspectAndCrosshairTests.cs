using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.FileSystem;
using TF2Studio.Infrastructure.Persistence;

namespace TF2Studio.Tests;

public sealed class Phase21MultiSelectAspectAndCrosshairTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase21MultiSelectAspectAndCrosshairTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase21Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static string ResolveTemplateFile(string relativePath)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Templates", "DefaultTF2", relativePath);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new FileNotFoundException($"No se encontró '{relativePath}' en Templates/DefaultTF2.");
    }

    [Fact]
    public void CanvasAlignmentCalculator_ComputesAll6AlignmentsAccurately()
    {
        var rects = new[]
        {
            new ResolvedRect(100, 50, 40, 20),
            new ResolvedRect(220, 130, 80, 40)
        };

        // bounding box: X=[100..300], Y=[50..170]
        var left = CanvasAlignmentCalculator.ComputeAlignedPositions(rects, CanvasAlignmentKind.Left);
        Assert.Equal(100, left[0].X);
        Assert.Equal(100, left[1].X);

        var centerH = CanvasAlignmentCalculator.ComputeAlignedPositions(rects, CanvasAlignmentKind.CenterHorizontal);
        Assert.Equal(180, centerH[0].X); // 100 + (200 - 40)/2
        Assert.Equal(160, centerH[1].X); // 100 + (200 - 80)/2

        var right = CanvasAlignmentCalculator.ComputeAlignedPositions(rects, CanvasAlignmentKind.Right);
        Assert.Equal(260, right[0].X); // 300 - 40
        Assert.Equal(220, right[1].X); // 300 - 80

        var top = CanvasAlignmentCalculator.ComputeAlignedPositions(rects, CanvasAlignmentKind.Top);
        Assert.Equal(50, top[0].Y);
        Assert.Equal(50, top[1].Y);

        var centerV = CanvasAlignmentCalculator.ComputeAlignedPositions(rects, CanvasAlignmentKind.CenterVertical);
        Assert.Equal(100, centerV[0].Y); // 50 + (120 - 20)/2
        Assert.Equal(90, centerV[1].Y);  // 50 + (120 - 40)/2

        var bottom = CanvasAlignmentCalculator.ComputeAlignedPositions(rects, CanvasAlignmentKind.Bottom);
        Assert.Equal(150, bottom[0].Y); // 170 - 20
        Assert.Equal(130, bottom[1].Y); // 170 - 40
    }

    [Fact]
    public async Task AspectRatioResolver_RecalculatesAnchorsAndSnapCenterAcross16x9_16x10_4x3()
    {
        var projectDir = Path.Combine(_tempRoot, "AspectHud");
        Directory.CreateDirectory(Path.Combine(projectDir, "scripts"));
        Directory.CreateDirectory(Path.Combine(projectDir, "resource", "ui"));
        File.Copy(ResolveTemplateFile("scripts/hudlayout.res"), Path.Combine(projectDir, "scripts", "hudlayout.res"));
        File.Copy(ResolveTemplateFile("resource/ui/hudammoweapons.res"), Path.Combine(projectDir, "resource", "ui", "hudammoweapons.res"));

        var resolver = new VguiLayoutResolver();
        var parser = new VdfParser();
        var screenParser = new HudScreenParser(parser, resolver);
        var hudService = new HudScreenService(parser, new VdfSerializer(), screenParser);

        var project = new StudioProject
        {
            Name = "AspectHud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "AspectHud.tf2studio.json")
        };

        var ammoDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("ammo")!)).Value!;
        var container = ammoDoc.HudLayoutContainer!;
        Assert.Equal(854.0, resolver.CanvasWidth);
        Assert.Equal(854.0 - 95.0, container.CanvasX);

        // Cambiar a 16:10 (768x480)
        resolver.SetAspectRatio(HudAspectRatio.Ratio16x10);
        hudService.ResolveLayoutForMode(ammoDoc, useMinmode: false);
        Assert.Equal(768.0, resolver.CanvasWidth);
        Assert.Equal(768.0 - 95.0, container.CanvasX);

        // Cambiar a 4:3 (640x480)
        resolver.SetAspectRatio(HudAspectRatio.Ratio4x3);
        hudService.ResolveLayoutForMode(ammoDoc, useMinmode: false);
        Assert.Equal(640.0, resolver.CanvasWidth);
        Assert.Equal(640.0 - 95.0, container.CanvasX);

        // El centro de guías magnéticas en 4:3 es X=320 (en lugar de 427)
        var centerSnap = SnapGuideCalculator.ComputeSnap(
            new SnapBoundsRect(298, 200, 40, 20),
            [],
            canvasWidth: resolver.CanvasWidth,
            canvasHeight: resolver.CanvasHeight);
        Assert.True(centerSnap.SnappedX);
        Assert.Equal(300.0, centerSnap.X);
        Assert.Contains(centerSnap.Guides, g => g.IsCenterCanvas && Math.Abs(g.X1 - 320.0) < 0.01);
    }

    [Fact]
    public async Task HudCrosshairService_InjectsAndRemovesCrosshair_PreservingOtherBlocks()
    {
        var projectDir = Path.Combine(_tempRoot, "CrosshairHud");
        Directory.CreateDirectory(Path.Combine(projectDir, "scripts"));
        var hudLayoutPath = Path.Combine(projectDir, "scripts", "hudlayout.res");
        File.Copy(ResolveTemplateFile("scripts/hudlayout.res"), hudLayoutPath);

        var parser = new VdfParser();
        var serializer = new VdfSerializer();
        var vmService = new TransparentViewmodelService(parser, serializer);
        var crosshairService = new HudCrosshairService(parser, serializer);

        var project = new StudioProject
        {
            Name = "CrosshairHud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "CrosshairHud.tf2studio.json")
        };

        // Activar viewmodels transparentes primero
        Assert.True((await vmService.ApplyAsync(project, new ViewmodelExtrasSettings { TransparentViewmodelsEnabled = true })).IsSuccess);

        // Activar mira HUD centrada
        var crosshair = new CrosshairSettings
        {
            UseHudCrosshair = true,
            CrosshairGlyph = "+",
            FontName = "HudFontBig",
            Size = 36,
            ColorRgba = "255 200 0 255",
            OpacityPercent = 80
        };
        Assert.True((await crosshairService.ApplyAsync(project, crosshair)).IsSuccess);

        var layoutWithBoth = parser.Parse(await File.ReadAllTextAsync(hudLayoutPath));
        Assert.NotNull(layoutWithBoth.FirstRootBlock!.FindBlock(TransparentViewmodelService.HudLayoutBlockName));
        var chBlock = layoutWithBoth.FirstRootBlock.FindBlock(HudCrosshairService.HudLayoutBlockName)!;
        Assert.Equal("CExLabel", chBlock.GetPropertyValue("ControlName"));
        Assert.Equal("c-30", chBlock.GetPropertyValue("xpos"));
        Assert.Equal("c-30", chBlock.GetPropertyValue("ypos"));
        Assert.Equal("10", chBlock.GetPropertyValue("zpos"));
        Assert.Null(chBlock.FindProperty("proportionaltoparent"));
        Assert.Equal("center", chBlock.GetPropertyValue("textAlignment"));
        Assert.Equal("+", chBlock.GetPropertyValue("labelText"));
        Assert.Equal("60", chBlock.GetPropertyValue("wide"));
        Assert.Equal("60", chBlock.GetPropertyValue("tall"));
        Assert.Equal("255 200 0 255", chBlock.GetPropertyValue("fgcolor"));
        Assert.Equal("204", chBlock.GetPropertyValue("alpha"));

        // Desactivar mira HUD debe limpiar solo TF2StudioCrosshair sin tocar TF2StudioTransparentViewmodel
        crosshair.UseHudCrosshair = false;
        Assert.True((await crosshairService.ApplyAsync(project, crosshair)).IsSuccess);
        var layoutAfterDisable = parser.Parse(await File.ReadAllTextAsync(hudLayoutPath));
        Assert.Null(layoutAfterDisable.FirstRootBlock!.FindBlock(HudCrosshairService.HudLayoutBlockName));
        Assert.NotNull(layoutAfterDisable.FirstRootBlock.FindBlock(TransparentViewmodelService.HudLayoutBlockName));
        Assert.NotNull(layoutAfterDisable.FirstRootBlock.FindBlock("HudWeaponAmmo"));
    }

    [Fact]
    public async Task CfgGeneratorAndJsonPersistence_HandleStandardAndHudCrosshairSettings()
    {
        var projectDir = Path.Combine(_tempRoot, "CfgCrosshairHud");
        Directory.CreateDirectory(projectDir);
        var projectFile = Path.Combine(projectDir, "CfgCrosshairHud.tf2studio.json");

        var cfgService = new Tf2CfgGeneratorService();

        // 1. Mira estándar TF2
        var config = new ProjectExtrasConfig
        {
            Crosshair = new CrosshairSettings
            {
                UseHudCrosshair = false,
                GameCrosshairFile = "crosshair3",
                GameCrosshairScale = 28.0,
                GameCrosshairColor = "50 255 180 220"
            }
        };
        var stdCfg = cfgService.BuildBaseCfg(config);
        Assert.Contains("crosshair \"1\"", stdCfg);
        Assert.Contains("cl_crosshair_scale \"28\"", stdCfg);
        Assert.Contains("cl_crosshair_file \"crosshair3\"", stdCfg);
        Assert.Contains("cl_crosshair_red \"50\"", stdCfg);
        Assert.Contains("cl_crosshair_green \"255\"", stdCfg);
        Assert.Contains("cl_crosshair_blue \"180\"", stdCfg);
        Assert.Contains("cl_crosshairalpha \"220\"", stdCfg);

        // 2. Mira HUD centrada ocultando mira del juego
        config.Crosshair.UseHudCrosshair = true;
        config.Crosshair.HideGameCrosshairWhenHudActive = true;
        var hudCfg = cfgService.BuildBaseCfg(config);
        Assert.Contains("crosshair \"0\"", hudCfg);

        // 3. Persistencia JSON
        var repo = new JsonProjectRepository(new AtomicFileWriter());
        var project = new StudioProject
        {
            Name = "CfgCrosshairHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = projectFile,
            Extras = config
        };
        Assert.True((await repo.SaveAsync(project)).IsSuccess);
        var reloaded = (await repo.LoadAsync(projectFile)).Value!;
        Assert.True(reloaded.Extras!.Crosshair.UseHudCrosshair);
        Assert.Equal("crosshair3", reloaded.Extras.Crosshair.GameCrosshairFile);
        Assert.Equal(28.0, reloaded.Extras.Crosshair.GameCrosshairScale);
    }
}

