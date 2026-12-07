using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Localization;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase24ClassMenusAndObjectivesTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase24ClassMenusAndObjectivesTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase24Tests_{Guid.NewGuid():N}");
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
            var candidate = Path.Combine(current.FullName, "Templates", "DefaultTF2", relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new FileNotFoundException($"No se encontró '{relativePath}' en Templates/DefaultTF2.");
    }

    private static void CopyTemplateDirectory(string relativeDir, string destinationProjectDir)
    {
        var sampleFile = ResolveTemplateFile(relativeDir);
        var sourceDir = Path.GetDirectoryName(sampleFile)!;
        var targetDir = Path.Combine(destinationProjectDir, Path.GetDirectoryName(relativeDir.Replace('/', Path.DirectorySeparatorChar))!);
        Directory.CreateDirectory(targetDir);

        foreach (var file in Directory.EnumerateFiles(sourceDir, "*.res", SearchOption.TopDirectoryOnly))
        {
            File.Copy(file, Path.Combine(targetDir, Path.GetFileName(file)), overwrite: true);
        }
    }

    private static StudioProject CreateHudProject(string projectDir, string name) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Type = ProjectType.Hud,
        RootDirectory = projectDir,
        ProjectFilePath = Path.Combine(projectDir, $"{name}.tf2studio.json")
    };

    [Fact]
    public void Catalog_ContainsAllFiveRama6ScreensUnderInGame_WithSpanishNamesAndPreviewTokens()
    {
        var expected = new[]
        {
            ("engy_build", "Construir (Engineer)", "resource/ui/build_menu/hudmenuengybuild.res"),
            ("engy_destroy", "Destruir (Engineer)", "resource/ui/destroy_menu/hudmenuengydestroy.res"),
            ("spy_disguise", "Disfraz (Spy)", "resource/ui/disguise_menu/hudmenuspydisguise.res"),
            ("koth_timer", "Cronómetro KOTH", "resource/ui/hudobjectivekothtimepanel.res"),
            ("payload_cart", "Carreta (Payload)", "resource/ui/objectivestatusescort.res")
        };

        foreach (var (id, displayName, relativePath) in expected)
        {
            var def = HudScreenCatalog.FindById(id);
            Assert.NotNull(def);
            Assert.Equal(HudScreenCatalog.InGameCategory, def.Category);
            Assert.Equal(displayName, def.DisplayName);
            Assert.Equal(relativePath, def.RelativePath);
            Assert.True(File.Exists(ResolveTemplateFile(relativePath)), $"Falta plantilla '{relativePath}'.");
        }

        Assert.Equal("Menú de construcción", HudControlDisplayNames.GetFriendlyName("HudMenuEngyBuild"));
        Assert.Equal("Menú de demolición", HudControlDisplayNames.GetFriendlyName("HudMenuEngyDestroy"));
        Assert.Equal("Menú de disfraz", HudControlDisplayNames.GetFriendlyName("HudMenuSpyDisguise"));
        Assert.Equal("Contenedor reloj KOTH", HudControlDisplayNames.GetFriendlyName("HudKothTimeStatus"));
        Assert.Equal("Contenedor carreta (Payload)", HudControlDisplayNames.GetFriendlyName("ObjectiveStatusEscort"));
        Assert.Equal("Cronómetro equipo BLU", HudControlDisplayNames.GetFriendlyName("BlueTimer"));

        var loc = new Tf2LocalizationService();
        Assert.Equal("12", loc.ResolveText("%recede%"));
        Assert.Equal("200", loc.ResolveText("%metal%"));
    }

    [Fact]
    public async Task EngineerAndSpyMenus_ResolveCardSubElements_MoveHudLayoutContainers_AndPreserveOtherBlocks()
    {
        var projectDir = Path.Combine(_tempRoot, "ClassMenusHud");
        var scriptsDir = Path.Combine(projectDir, "scripts");
        Directory.CreateDirectory(scriptsDir);

        CopyTemplateDirectory("resource/ui/build_menu/hudmenuengybuild.res", projectDir);
        CopyTemplateDirectory("resource/ui/destroy_menu/hudmenuengydestroy.res", projectDir);
        CopyTemplateDirectory("resource/ui/disguise_menu/hudmenuspydisguise.res", projectDir);

        var hudLayoutPath = Path.Combine(scriptsDir, "hudlayout.res");
        var layoutText = await File.ReadAllTextAsync(ResolveTemplateFile("scripts/hudlayout.res"));
        layoutText = "// Comentario personalizado TF2Studio\n" + layoutText.Replace(
            "HudWeaponAmmo",
            "TF2StudioCrosshair\n\t{\n\t\t\"fieldName\"\t\"TF2StudioCrosshair\"\n\t\t\"visible\"\t\"1\"\n\t}\n\n\tHudWeaponAmmo");
        await File.WriteAllTextAsync(hudLayoutPath, layoutText, Encoding.UTF8);

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));
        var project = CreateHudProject(projectDir, "ClassMenusHud");

        // 1. Construir (Engineer) + tarjetas externas sentry_active.res/#base
        var buildDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("engy_build")!)).Value!;
        var buildContainer = buildDoc.HudLayoutContainer!;
        Assert.Equal("HudMenuEngyBuild", buildContainer.Id);
        Assert.Equal(202, buildContainer.CanvasX, precision: 1);
        Assert.Equal(185, buildContainer.CanvasY, precision: 1);
        Assert.Equal(450, buildContainer.CanvasWidth, precision: 1);
        Assert.Equal(195, buildContainer.CanvasHeight, precision: 1);

        var sentryBuildCard = buildDoc.Elements.Single(e => e.Id == "active_item_1");
        Assert.Contains(sentryBuildCard.SubElements, s => s.Id == "ItemNameLabel" && s.LabelText == "#TF_Object_Sentry");
        Assert.Contains(sentryBuildCard.SubElements, s => s.Id == "BuildingIcon" && s.Image == "hud_menu_sentry_build");
        Assert.Contains(sentryBuildCard.SubElements, s => s.Id == "CostLabel" && s.LabelText == "%metal%");
        Assert.Contains(sentryBuildCard.SubElements, s => s.Id == "NumberLabel" && s.LabelText == "1");

        buildContainer.CanvasX = 120;
        buildContainer.CanvasY = 80;
        buildContainer.XPosRaw = "120";
        buildContainer.YPosRaw = "80";
        buildContainer.BoundsModifiedByUser = true;

        hudService.SyncContainerLayout(buildDoc);
        Assert.True((await hudService.SaveScreenAsync(buildDoc)).IsSuccess);

        var savedBuildText = await File.ReadAllTextAsync(Path.Combine(projectDir, "resource", "ui", "build_menu", "hudmenuengybuild.res"));
        var savedBuildVdf = vdfParser.Parse(savedBuildText);
        // Al guardar no debe inyectar subbloques de vista previa dentro de active_item_1
        Assert.Empty(savedBuildVdf.FirstRootBlock!.FindBlock("active_item_1")!.Blocks);

        // 2. Destruir (Engineer) + tarjetas base_inactive
        var destroyDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("engy_destroy")!)).Value!;
        Assert.Equal("HudMenuEngyDestroy", destroyDoc.HudLayoutContainer!.Id);
        var inactiveCard1 = destroyDoc.Elements.Single(e => e.Id == "inactive_item_1");
        Assert.Contains(inactiveCard1.SubElements, s => s.Id == "NotBuiltLabel");
        destroyDoc.HudLayoutContainer.CanvasX = 90;
        destroyDoc.HudLayoutContainer.XPosRaw = "90";
        destroyDoc.HudLayoutContainer.BoundsModifiedByUser = true;
        hudService.SyncContainerLayout(destroyDoc);
        Assert.True((await hudService.SaveScreenAsync(destroyDoc)).IsSuccess);

        // 3. Disfraz (Spy) + tarjetas scout_red.res y condicional tall [$WIN32]
        var spyDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("spy_disguise")!)).Value!;
        var spyContainer = spyDoc.HudLayoutContainer!;
        Assert.Equal("HudMenuSpyDisguise", spyContainer.Id);
        Assert.Equal(200, spyContainer.CanvasHeight, precision: 1);
        var scoutCard = spyDoc.Elements.Single(e => e.Id == "class_item_red_1");
        Assert.Contains(scoutCard.SubElements, s => s.Id == "ClassIcon" && s.Image == "hud_menu_scout_red");
        Assert.Contains(scoutCard.SubElements, s => s.Id == "NumberLabel" && s.LabelText == "1");

        spyContainer.CanvasY = 60;
        spyContainer.YPosRaw = "60";
        spyContainer.BoundsModifiedByUser = true;
        hudService.SyncContainerLayout(spyDoc);
        Assert.True((await hudService.SaveScreenAsync(spyDoc)).IsSuccess);

        // Verificar que scripts/hudlayout.res conserva comentarios, TF2StudioCrosshair, HudWeaponAmmo y HudDeathNotice
        var finalLayoutText = await File.ReadAllTextAsync(hudLayoutPath);
        Assert.Contains("// Comentario personalizado TF2Studio", finalLayoutText);
        var finalLayoutRoot = vdfParser.Parse(finalLayoutText).FirstRootBlock!;
        Assert.NotNull(finalLayoutRoot.FindBlock("TF2StudioCrosshair"));
        Assert.NotNull(finalLayoutRoot.FindBlock("HudWeaponAmmo"));
        Assert.NotNull(finalLayoutRoot.FindBlock("HudDeathNotice"));
        Assert.Equal("120", finalLayoutRoot.FindBlock("HudMenuEngyBuild")!.GetPropertyValue("xpos"));
        Assert.Equal("80", finalLayoutRoot.FindBlock("HudMenuEngyBuild")!.GetPropertyValue("ypos"));
        Assert.Equal("90", finalLayoutRoot.FindBlock("HudMenuEngyDestroy")!.GetPropertyValue("xpos"));
        Assert.Equal("60", finalLayoutRoot.FindBlock("HudMenuSpyDisguise")!.GetPropertyValue("ypos"));
    }

    [Fact]
    public async Task KothTimePanel_ResolvesSubElementsInNormalAndMinmode_AndPreservesNegativeMinmodeOnContainerMove()
    {
        var projectDir = Path.Combine(_tempRoot, "KothHud");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        var scriptsDir = Path.Combine(projectDir, "scripts");
        Directory.CreateDirectory(uiDir);
        Directory.CreateDirectory(scriptsDir);

        var kothPath = Path.Combine(uiDir, "hudobjectivekothtimepanel.res");
        var hudLayoutPath = Path.Combine(scriptsDir, "hudlayout.res");
        File.Copy(ResolveTemplateFile("resource/ui/hudobjectivekothtimepanel.res"), kothPath, overwrite: true);
        File.Copy(ResolveTemplateFile("scripts/hudlayout.res"), hudLayoutPath, overwrite: true);

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));
        var project = CreateHudProject(projectDir, "KothHud");

        var doc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("koth_timer")!)).Value!;
        var container = doc.HudLayoutContainer!;
        Assert.Equal("HudKothTimeStatus", container.Id);
        var blueTimer = Assert.Single(doc.Elements, e => e.Id == "BlueTimer");
        var redTimer = Assert.Single(doc.Elements, e => e.Id == "RedTimer");
        Assert.DoesNotContain(doc.Elements, e => e.Id == "HudKothTimeStatus");

        // Modo normal: TimePanelValue usa xpos 23, ypos 11, wide 45, font HudFontMediumSmall
        var blueNormalValue = blueTimer.SubElements.Single(s => s.Id == "TimePanelValue");
        Assert.Equal(23, blueNormalValue.X, precision: 1);
        Assert.Equal(11, blueNormalValue.Y, precision: 1);
        Assert.Equal(45, blueNormalValue.Width, precision: 1);
        Assert.Equal("HudFontMediumSmall", blueNormalValue.Font);

        // Modo compacto (cl_hud_minmode 1): BlueTimer/RedTimer pasan a xpos_minmode 20/70, ypos_minmode -14
        // y TimePanelValue cambia a xpos_minmode 39, ypos_minmode 6, wide_minmode 30, font_minmode HudFontSmall
        hudService.ResolveLayoutForMode(doc, useMinmode: true);
        Assert.Equal(347, blueTimer.CanvasX, precision: 1);
        Assert.Equal(-14, blueTimer.CanvasY, precision: 1);
        Assert.Equal(397, redTimer.CanvasX, precision: 1);

        var blueMinValue = blueTimer.SubElements.Single(s => s.Id == "TimePanelValue");
        var redMinValue = redTimer.SubElements.Single(s => s.Id == "TimePanelValue");
        Assert.Equal(39, blueMinValue.X, precision: 1);
        Assert.Equal(6, blueMinValue.Y, precision: 1);
        Assert.Equal(30, blueMinValue.Width, precision: 1);
        Assert.Equal("HudFontSmall", blueMinValue.Font);
        Assert.Equal("HudFontSmall", redMinValue.Font);

        // Volver a modo normal y mover HudKothTimeStatus a (180, 90) propagando el offset del contenedor a sus hijos:
        // no debe deformar xpos/ypos ni *_minmode (-14)
        hudService.ResolveLayoutForMode(doc, useMinmode: false);
        var dx = 180.0 - container.CanvasX;
        var dy = 90.0 - container.CanvasY;
        container.CanvasX = 180;
        container.CanvasY = 90;
        container.XPosRaw = "180";
        container.YPosRaw = "90";
        container.BoundsModifiedByUser = true;
        foreach (var child in doc.Elements.Where(e => string.Equals(e.ParentContainerId, "HudKothTimeStatus", StringComparison.OrdinalIgnoreCase)))
        {
            child.ParentOffsetX = container.CanvasX;
            child.ParentOffsetY = container.CanvasY;
            child.CanvasX += dx;
            child.CanvasY += dy;
        }

        hudService.SyncContainerLayout(doc);
        Assert.True((await hudService.SaveScreenAsync(doc)).IsSuccess);

        var savedLayout = vdfParser.Parse(await File.ReadAllTextAsync(hudLayoutPath)).FirstRootBlock!;
        var savedContainer = savedLayout.FindBlock("HudKothTimeStatus")!;
        Assert.Equal("180", savedContainer.GetPropertyValue("xpos"));
        Assert.Equal("90", savedContainer.GetPropertyValue("ypos"));
        Assert.Equal("200", savedContainer.GetPropertyValue("wide"));
        Assert.Equal("160", savedContainer.GetPropertyValue("tall"));

        var savedKoth = vdfParser.Parse(await File.ReadAllTextAsync(kothPath)).FirstRootBlock!;
        var savedBlue = savedKoth.FindBlock("BlueTimer")!;
        var savedRed = savedKoth.FindBlock("RedTimer")!;
        Assert.Equal("0", savedBlue.GetPropertyValue("xpos"));
        Assert.Equal("0", savedBlue.GetPropertyValue("ypos"));
        Assert.Equal("20", savedBlue.GetPropertyValue("xpos_minmode"));
        Assert.Equal("-14", savedBlue.GetPropertyValue("ypos_minmode"));
        Assert.Equal("90", savedRed.GetPropertyValue("xpos"));
        Assert.Equal("-14", savedRed.GetPropertyValue("ypos_minmode"));
        Assert.NotNull(savedKoth.FindBlock("HudKothTimeStatus")!.FindBlock("if_match"));
    }

    [Fact]
    public async Task PayloadObjectiveStatusEscort_LoadsContainerAndChildren_FiltersIfBlocks_AndSavesLosslessly()
    {
        var projectDir = Path.Combine(_tempRoot, "PayloadHud");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        Directory.CreateDirectory(uiDir);

        var escortPath = Path.Combine(uiDir, "objectivestatusescort.res");
        File.Copy(ResolveTemplateFile("resource/ui/objectivestatusescort.res"), escortPath, overwrite: true);

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));
        var project = CreateHudProject(projectDir, "PayloadHud");

        var doc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("payload_cart")!)).Value!;
        var container = doc.Elements.Single(e => e.Id == "ObjectiveStatusEscort");
        Assert.True(container.IsParentContainer);
        Assert.False(container.IsRootScreenLocked);
        Assert.Equal(227, container.CanvasX, precision: 1);
        Assert.Equal(330, container.CanvasY, precision: 1);
        Assert.Equal(400, container.CanvasWidth, precision: 1);
        Assert.Equal(150, container.CanvasHeight, precision: 1);

        Assert.DoesNotContain(doc.Elements, e => e.Id.StartsWith("if_", StringComparison.OrdinalIgnoreCase));

        var escortPanel = doc.Elements.Single(e => e.Id == "EscortItemPanel");
        Assert.Equal("ObjectiveStatusEscort", escortPanel.ParentContainerId);
        Assert.Contains(escortPanel.SubElements, s => s.Id == "RecedeTime" && s.LabelText == "%recede%");
        Assert.Contains(escortPanel.SubElements, s => s.Id == "EscortItemImage");
        Assert.DoesNotContain(escortPanel.SubElements, s => s.Id.StartsWith("if_", StringComparison.OrdinalIgnoreCase));

        // Mover contenedor completo de Payload y verificar preservación de bloques condicionales if_*
        var dx = 160.0 - container.CanvasX;
        var dy = 290.0 - container.CanvasY;
        container.CanvasX = 160;
        container.CanvasY = 290;
        container.XPosRaw = "160";
        container.YPosRaw = "290";
        container.BoundsModifiedByUser = true;
        foreach (var child in doc.Elements.Where(e => string.Equals(e.ParentContainerId, "ObjectiveStatusEscort", StringComparison.OrdinalIgnoreCase)))
        {
            child.ParentOffsetX = container.CanvasX;
            child.ParentOffsetY = container.CanvasY;
            child.CanvasX += dx;
            child.CanvasY += dy;
        }

        hudService.SyncContainerLayout(doc);
        Assert.True((await hudService.SaveScreenAsync(doc)).IsSuccess);

        var savedDoc = vdfParser.Parse(await File.ReadAllTextAsync(escortPath)).FirstRootBlock!;
        var savedContainer = savedDoc.FindBlock("ObjectiveStatusEscort")!;
        Assert.Equal("160", savedContainer.GetPropertyValue("xpos"));
        Assert.Equal("290", savedContainer.GetPropertyValue("ypos"));
        Assert.Equal("400", savedContainer.GetPropertyValue("wide"));
        Assert.Equal("150", savedContainer.GetPropertyValue("tall"));
        Assert.NotNull(savedContainer.FindBlock("if_multiple_trains"));
        Assert.NotNull(savedDoc.FindBlock("HomeCPIcon")!.FindBlock("if_team_red"));
        Assert.NotNull(savedDoc.FindBlock("LevelBar")!.FindBlock("if_single_with_hills"));
    }
}

