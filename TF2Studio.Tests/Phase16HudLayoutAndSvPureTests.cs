using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.Templates;

namespace TF2Studio.Tests;

public sealed class Phase16HudLayoutAndSvPureTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase16HudLayoutAndSvPureTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase16Tests_{Guid.NewGuid():N}");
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
    public async Task SaveScreenAsync_WhenAmmoMovedToCenter_ExpandsHudWeaponAmmoInHudLayoutWithoutAddingMissingMinmode()
    {
        var projectDir = Path.Combine(_tempRoot, "AmmoLayoutHud");
        var scriptsDir = Path.Combine(projectDir, "scripts");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        Directory.CreateDirectory(scriptsDir);
        Directory.CreateDirectory(uiDir);

        // Sin xpos_minmode ni ypos_minmode en HudWeaponAmmo: no deben crearse claves nuevas *_minmode
        var hudLayoutPath = Path.Combine(scriptsDir, "hudlayout.res");
        await File.WriteAllTextAsync(hudLayoutPath, """
            "Resource/HudLayout.res"
            {
                HudWeaponAmmo
                {
                    "fieldName" "HudWeaponAmmo"
                    "visible" "1"
                    "enabled" "1"
                    "xpos" "r95"
                    "ypos" "r55"
                    "wide" "94"
                    "tall" "45"
                }
            }
            """, Encoding.UTF8);

        var ammoPath = Path.Combine(uiDir, "hudammoweapons.res");
        await File.WriteAllTextAsync(ammoPath, """
            "Resource/UI/HudAmmoWeapons.res"
            {
                "HudWeaponAmmoBG"
                {
                    "ControlName" "CTFImagePanel"
                    "fieldName" "HudWeaponAmmoBG"
                    "xpos" "4"
                    "ypos" "0"
                    "wide" "90"
                    "tall" "45"
                    "visible" "1"
                }
            }
            """, Encoding.UTF8);

        var vdfParser = new VdfParser();
        var layoutResolver = new VguiLayoutResolver();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, layoutResolver));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "AmmoLayoutHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "AmmoLayoutHud.tf2studio.json")
        };

        var def = HudScreenCatalog.FindById("ammo")!;
        var loadResult = await hudService.LoadScreenAsync(project, def);
        Assert.True(loadResult.IsSuccess, loadResult.ErrorMessage);
        var doc = loadResult.Value!;

        Assert.NotNull(doc.HudLayoutContainer);
        var bg = doc.Elements.Single(e => e.Id == "HudWeaponAmmoBG");
        Assert.Equal("HudWeaponAmmo", bg.ParentContainerId);

        // Simular que el usuario movió HudWeaponAmmoBG al centro del lienzo
        bg.CanvasX = 382;
        bg.CanvasY = 217;
        bg.BoundsModifiedByUser = true;

        var saveResult = await hudService.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var savedLayoutText = await File.ReadAllTextAsync(hudLayoutPath);
        Assert.DoesNotContain("xpos_minmode", savedLayoutText);
        Assert.DoesNotContain("ypos_minmode", savedLayoutText);

        // Recargar y comprobar que en TF2 HudWeaponAmmoBG queda dentro de [0..wide, 0..tall] sin recorte
        var reloaded = (await hudService.LoadScreenAsync(project, def)).Value!;
        var container = reloaded.HudLayoutContainer!;
        var reloadedBg = reloaded.Elements.Single(e => e.Id == "HudWeaponAmmoBG");

        Assert.Equal(382, container.CanvasX);
        Assert.Equal(217, container.CanvasY);
        Assert.True(container.CanvasWidth >= 90);
        Assert.True(container.CanvasHeight >= 45);
        Assert.Equal(382, reloadedBg.CanvasX);
        Assert.Equal(217, reloadedBg.CanvasY);
        Assert.True(reloadedBg.CanvasX - container.CanvasX >= 0);
        Assert.True(reloadedBg.CanvasY - container.CanvasY >= 0);
    }

    [Fact]
    public void SyncHudLayoutContainer_ShiftsExistingMinmodeByDelta_OnlyWhenPresent()
    {
        var projectDir = Path.Combine(_tempRoot, "MedicMinmodeHud");
        var scriptsDir = Path.Combine(projectDir, "scripts");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        Directory.CreateDirectory(scriptsDir);
        Directory.CreateDirectory(uiDir);

        File.WriteAllText(Path.Combine(scriptsDir, "hudlayout.res"), """
            "Resource/HudLayout.res"
            {
                HudMedicCharge
                {
                    "fieldName" "HudMedicCharge"
                    "xpos" "r138"
                    "xpos_minmode" "r100"
                    "ypos" "r69"
                    "ypos_minmode" "r34"
                    "wide" "200"
                    "tall" "100"
                }
            }
            """, Encoding.UTF8);

        var medicPath = Path.Combine(uiDir, "hudmediccharge.res");
        File.WriteAllText(medicPath, """
            "Resource/UI/HudMedicCharge.res"
            {
                "Background"
                {
                    "ControlName" "CTFImagePanel"
                    "fieldName" "Background"
                    "xpos" "0"
                    "ypos" "0"
                    "wide" "130"
                    "tall" "65"
                }
            }
            """, Encoding.UTF8);

        var vdfParser = new VdfParser();
        var resolver = new VguiLayoutResolver();
        var parser = new HudScreenParser(vdfParser, resolver);
        var doc = parser.ParseFile(HudScreenCatalog.FindById("medic_charge")!, medicPath);

        // Mover contenedor padre de (716, 411) a (516, 311) -> delta (-200, -100)
        var container = doc.HudLayoutContainer!;
        container.CanvasX = 516;
        container.CanvasY = 311;
        container.XPosRaw = resolver.ToVguiCoordinate(516, 854, container.CanvasWidth, container.XPosRaw);
        container.YPosRaw = resolver.ToVguiCoordinate(311, 480, container.CanvasHeight, container.YPosRaw);
        container.BoundsModifiedByUser = true;

        Assert.True(parser.SyncHudLayoutContainer(doc));

        var block = doc.HudLayoutDocument!.FirstRootBlock!.FindBlock("HudMedicCharge")!;
        Assert.Equal("r338", block.GetPropertyValue("xpos"));
        Assert.Equal("r169", block.GetPropertyValue("ypos"));
        Assert.Equal("r300", block.GetPropertyValue("xpos_minmode"));
        Assert.Equal("r134", block.GetPropertyValue("ypos_minmode"));
    }

    [Fact]
    public void ReadOnlyLoad_PreservesOutOfBoundsCoordinates_WhileClampBoundsToCanvasRestrictsTo854x480()
    {
        var scriptsDir = Path.Combine(_tempRoot, "ReadOnlyHud", "scripts");
        var uiDir = Path.Combine(_tempRoot, "ReadOnlyHud", "resource", "ui");
        Directory.CreateDirectory(scriptsDir);
        Directory.CreateDirectory(uiDir);

        File.WriteAllText(Path.Combine(scriptsDir, "hudlayout.res"), """
            "Resource/HudLayout.res"
            {
                HudWeaponAmmo
                {
                    "fieldName" "HudWeaponAmmo"
                    "xpos" "r95"
                    "ypos" "r55"
                    "wide" "94"
                    "tall" "45"
                }
            }
            """, Encoding.UTF8);

        var ammoPath = Path.Combine(uiDir, "hudammoweapons.res");
        File.WriteAllText(ammoPath, """
            "Resource/UI/HudAmmoWeapons.res"
            {
                "HudWeaponAmmoBG"
                {
                    "ControlName" "CTFImagePanel"
                    "fieldName" "HudWeaponAmmoBG"
                    "xpos" "73"
                    "ypos" "111"
                    "wide" "90"
                    "tall" "45"
                }
            }
            """, Encoding.UTF8);

        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var doc = parser.ParseFile(HudScreenCatalog.FindById("ammo")!, ammoPath);

        // Candado 2: la carga de solo lectura conserva intacto (832, 536)
        var bg = doc.Elements.Single(e => e.Id == "HudWeaponAmmoBG");
        Assert.Equal(832, bg.CanvasX);
        Assert.Equal(536, bg.CanvasY);

        // Al confirmar edición en el lienzo (CommitBoundsToModel), sí se acota a 854x480
        var clamped = VguiLayoutResolver.ClampBoundsToCanvas(832, 536, 90, 45);
        Assert.Equal(854 - 90, clamped.X);
        Assert.Equal(480 - 45, clamped.Y);
    }

    [Fact]
    public async Task InstallToCustomAsync_MigratesLegacyTf2StudioMaterialsAndResToReplayThumbnails_AndDeduplicatesFieldName()
    {
        var projectDir = Path.Combine(_tempRoot, "LegacySvPureHud");
        var templateProvider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [AppContext.BaseDirectory]);
        Assert.True((await templateProvider.PopulateHudTemplateAsync(projectDir, "LegacySvPureHud")).IsSuccess);

        var legacyDir = Path.Combine(projectDir, "materials", "vgui", "tf2studio");
        Directory.CreateDirectory(legacyDir);
        await File.WriteAllBytesAsync(Path.Combine(legacyDir, "logo.vtf"), [86, 84, 70, 0]);
        await File.WriteAllTextAsync(Path.Combine(legacyDir, "logo.vmt"), """
            "UnlitGeneric"
            {
                "$basetexture"		"vgui/tf2studio/logo"
            }
            """, Encoding.UTF8);

        var scoreboardPath = Path.Combine(projectDir, "resource", "ui", "scoreboard.res");
        await File.WriteAllTextAsync(scoreboardPath, """
            "Resource/UI/Scoreboard.res"
            {
                "RedTeamImage"
                {
                    "ControlName" "ImagePanel"
                    "fieldName" "RedTeamImage"
                    "fieldName" "BlueTeamImage"
                    "xpos" "577"
                    "ypos" "-1"
                    "wide" "80"
                    "tall" "80"
                    "image" "tf2studio/logo"
                    "scaleImage" "1"
                }
            }
            """, Encoding.UTF8);

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "LegacySvPureHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "LegacySvPureHud.tf2studio.json")
        };

        // Guardar desde parser elimina fieldName duplicado ("BlueTeamImage")
        var loaded = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("scoreboard")!)).Value!;
        Assert.True((await hudService.SaveScreenAsync(loaded)).IsSuccess);

        var customDir = Path.Combine(_tempRoot, "tf", "custom");
        var install = await hudService.InstallToCustomAsync(project, customDir);
        Assert.True(install.IsSuccess, install.ErrorMessage);

        var installedRoot = Path.Combine(customDir, "LegacySvPureHud");
        Assert.False(Directory.Exists(Path.Combine(installedRoot, "materials", "vgui", "tf2studio")));
        Assert.True(File.Exists(Path.Combine(installedRoot, "materials", "vgui", "replay", "thumbnails", "logo.vtf")));

        var migratedVmt = await File.ReadAllTextAsync(
            Path.Combine(installedRoot, "materials", "vgui", "replay", "thumbnails", "logo.vmt"));
        Assert.Contains("\"vgui/replay/thumbnails/logo\"", migratedVmt);

        var migratedScoreboard = await File.ReadAllTextAsync(
            Path.Combine(installedRoot, "resource", "ui", "scoreboard.res"));
        Assert.Contains("\"replay/thumbnails/logo\"", migratedScoreboard);
        Assert.DoesNotContain("\"BlueTeamImage\"", migratedScoreboard);
    }

    [Fact]
    public async Task AmmoControlsMovedToCenter_StayInsideHudWeaponAmmo_InBothNormalAndMinmode()
    {
        var projectDir = Path.Combine(_tempRoot, "PruebaMinmodeHud");
        var templateProvider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [AppContext.BaseDirectory]);
        Assert.True((await templateProvider.PopulateHudTemplateAsync(projectDir, "PruebaMinmodeHud")).IsSuccess);

        var vdfParser = new VdfParser();
        var layoutResolver = new VguiLayoutResolver();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, layoutResolver));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "PruebaMinmodeHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "PruebaMinmodeHud.tf2studio.json")
        };

        var def = HudScreenCatalog.FindById("ammo")!;
        var doc = (await hudService.LoadScreenAsync(project, def)).Value!;

        var bg = doc.Elements.Single(e => e.Id == "HudWeaponAmmoBG");
        var clip = doc.Elements.Single(e => e.Id == "AmmoInClip");
        var reserve = doc.Elements.Single(e => e.Id == "AmmoInReserve");
        var noClip = doc.Elements.Single(e => e.Id == "AmmoNoClip");

        // Simular el escenario exacto de Prueba: mover fondo y munición hacia el centro-izquierda
        bg.CanvasX = 438;
        bg.CanvasY = 210;
        bg.CanvasWidth = 163;
        bg.CanvasHeight = 47;
        bg.WideRaw = "163";
        bg.TallRaw = "47";
        bg.BoundsModifiedByUser = true;

        clip.CanvasX = 467;
        clip.CanvasY = 210;
        clip.BoundsModifiedByUser = true;

        reserve.CanvasX = 541;
        reserve.CanvasY = 226;
        reserve.BoundsModifiedByUser = true;

        noClip.CanvasX = 441;
        noClip.CanvasY = 210;
        noClip.BoundsModifiedByUser = true;

        Assert.True((await hudService.SaveScreenAsync(doc)).IsSuccess);

        var reloaded = (await hudService.LoadScreenAsync(project, def)).Value!;
        var container = reloaded.HudLayoutContainer!;

        foreach (var id in new[] { "HudWeaponAmmoBG", "AmmoInClip", "AmmoInReserve", "AmmoNoClip" })
        {
            var el = reloaded.Elements.Single(e => e.Id == id);
            var block = el.SourceBlock!;

            // Modo normal dentro de [0..wide, 0..tall]
            var localX = el.CanvasX - container.CanvasX;
            var localY = el.CanvasY - container.CanvasY;
            Assert.True(localX >= 0, $"{id} localX={localX}");
            Assert.True(localY >= 0, $"{id} localY={localY}");
            Assert.True(localX + el.CanvasWidth <= container.CanvasWidth, $"{id} normal right > container.CanvasWidth");
            Assert.True(localY + el.CanvasHeight <= container.CanvasHeight, $"{id} normal bottom > container.CanvasHeight");

            // *_minmode dentro de [0..wide, 0..tall]
            var minW = layoutResolver.ResolveSize(block.GetPropertyValue("wide_minmode") ?? el.WideRaw, container.CanvasWidth, el.CanvasWidth);
            var minH = layoutResolver.ResolveSize(block.GetPropertyValue("tall_minmode") ?? el.TallRaw, container.CanvasHeight, el.TallRaw is null ? el.CanvasHeight : layoutResolver.ResolveSize(el.TallRaw, container.CanvasHeight));
            var minX = block.FindProperty("xpos_minmode") is { } mx
                ? layoutResolver.ResolveCoordinate(mx.Value, container.CanvasWidth, minW)
                : localX;
            var minY = block.FindProperty("ypos_minmode") is { } my
                ? layoutResolver.ResolveCoordinate(my.Value, container.CanvasHeight, minH)
                : localY;

            Assert.True(minX >= 0, $"{id} minX={minX}");
            Assert.True(minY >= 0, $"{id} minY={minY}");
            Assert.True(minX + minW <= container.CanvasWidth, $"{id} minRight={minX + minW} > {container.CanvasWidth}");
            Assert.True(minY + minH <= container.CanvasHeight, $"{id} minBottom={minY + minH} > {container.CanvasHeight}");
        }

        // Candado 1: no se crearon claves *_minmode nuevas donde no existían
        var reloadedReserveBlock = reloaded.Elements.Single(e => e.Id == "AmmoInReserve").SourceBlock!;
        Assert.NotNull(reloadedReserveBlock.FindProperty("xpos_minmode"));
        Assert.Null(reloadedReserveBlock.FindProperty("ypos_minmode"));

        var reloadedNoClipBlock = reloaded.Elements.Single(e => e.Id == "AmmoNoClip").SourceBlock!;
        Assert.Null(reloadedNoClipBlock.FindProperty("xpos_minmode"));
        Assert.Null(reloadedNoClipBlock.FindProperty("ypos_minmode"));
    }

    [Fact]
    public void SyncHudLayoutContainer_ExpandsForMinmodeAndUpdatesExistingWideMinmodeTallMinmode()
    {
        var scriptsDir = Path.Combine(_tempRoot, "MinmodeSizeHud", "scripts");
        var uiDir = Path.Combine(_tempRoot, "MinmodeSizeHud", "resource", "ui");
        Directory.CreateDirectory(scriptsDir);
        Directory.CreateDirectory(uiDir);

        File.WriteAllText(Path.Combine(scriptsDir, "hudlayout.res"), """
            "Resource/HudLayout.res"
            {
                HudWeaponAmmo
                {
                    "fieldName" "HudWeaponAmmo"
                    "xpos" "r95"
                    "ypos" "r55"
                    "wide" "94"
                    "wide_minmode" "80"
                    "tall" "45"
                    "tall_minmode" "40"
                }
            }
            """, Encoding.UTF8);

        var ammoPath = Path.Combine(uiDir, "hudammoweapons.res");
        File.WriteAllText(ammoPath, """
            "Resource/UI/HudAmmoWeapons.res"
            {
                "AmmoInClip"
                {
                    "ControlName" "CExLabel"
                    "fieldName" "AmmoInClip"
                    "xpos" "20"
                    "xpos_minmode" "0"
                    "ypos" "0"
                    "ypos_minmode" "10"
                    "wide" "55"
                    "tall" "40"
                    "tall_minmode" "38"
                    "visible" "1"
                }
            }
            """, Encoding.UTF8);

        var vdfParser = new VdfParser();
        var resolver = new VguiLayoutResolver();
        var parser = new HudScreenParser(vdfParser, resolver);
        var doc = parser.ParseFile(HudScreenCatalog.FindById("ammo")!, ammoPath);

        // Mover AmmoInClip 20px a la izquierda en modo normal (xpos 20 -> 0 => xpos_minmode 0 -> -20)
        // y exigir wide_minmode >= 55 y tall_minmode >= 48 (10 + 38)
        var clip = doc.Elements.Single(e => e.Id == "AmmoInClip");
        clip.CanvasX -= 20;
        clip.XPosRaw = "0";
        clip.BoundsModifiedByUser = true;

        Assert.True(parser.SyncHudLayoutContainer(doc));

        var layoutBlock = doc.HudLayoutDocument!.FirstRootBlock!.FindBlock("HudWeaponAmmo")!;
        var clipBlock = clip.SourceBlock!;
        var minX = resolver.ResolveCoordinate(clipBlock.GetPropertyValue("xpos_minmode"), doc.HudLayoutContainer!.CanvasWidth, 55);
        var minY = resolver.ResolveCoordinate(clipBlock.GetPropertyValue("ypos_minmode"), doc.HudLayoutContainer.CanvasHeight, 38);
        var wideMinmode = resolver.ResolveSize(layoutBlock.GetPropertyValue("wide_minmode"), VguiLayoutResolver.DefaultCanvasWidth);
        var tallMinmode = resolver.ResolveSize(layoutBlock.GetPropertyValue("tall_minmode"), VguiLayoutResolver.DefaultCanvasHeight);

        Assert.True(minX >= 0, $"Expected minX >= 0, actual {minX}");
        Assert.True(wideMinmode >= minX + 55, $"wide_minmode {wideMinmode} < {minX + 55}");
        Assert.True(tallMinmode >= minY + 38, $"tall_minmode {tallMinmode} < {minY + 38}");
    }

    [Fact]
    public void PopulateSubElements_OnRealMatchmakingDashboardTopBar_RecomputesProportionalChildrenOnResize()
    {
        var dashboardPath = ResolveTemplateFile(Path.Combine("resource", "ui", "matchmakingdashboard.res"));
        var resolver = new VguiLayoutResolver();
        var parser = new HudScreenParser(new VdfParser(), resolver);
        var def = new HudScreenDefinition("mode_selector", "Menús", "Selector de modo", "resource/ui/matchmakingdashboard.res");
        var doc = parser.ParseFile(def, dashboardPath);

        var topBar = doc.Elements.Single(e => e.Id == "TopBar");
        HudScreenParser.PopulateSubElements(resolver, topBar, topBar.SourceBlock!, containerWidth: 854, containerHeight: 35);
        var initialGradient = topBar.SubElements.First(s => s.Id == "Gradient");
        Assert.Equal(427, initialGradient.Width, precision: 1);
        Assert.Equal(29, initialGradient.Height, precision: 1);

        // Simular redimensionado en vivo de TopBar (854x35 -> 500x80)
        HudScreenParser.PopulateSubElements(resolver, topBar, topBar.SourceBlock!, containerWidth: 500, containerHeight: 80);

        var resizedGradient = topBar.SubElements.First(s => s.Id == "Gradient");
        var resizedBg = topBar.SubElements.First(s => s.Id == "BGPanel");
        var resizedOuterShadow = topBar.SubElements.First(s => s.Id == "OuterShadow");

        Assert.Equal(250, resizedGradient.Width, precision: 1);
        Assert.Equal(74, resizedGradient.Height, precision: 1);
        Assert.Equal(550, resizedBg.Width, precision: 1);
        Assert.Equal(75, resizedBg.Height, precision: 1);
        Assert.Equal(80, resizedOuterShadow.Height, precision: 1);
    }
}

