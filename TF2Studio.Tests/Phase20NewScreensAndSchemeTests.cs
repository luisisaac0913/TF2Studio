using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Localization;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase20NewScreensAndSchemeTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase20NewScreensAndSchemeTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase20Tests_{Guid.NewGuid():N}");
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

    private StudioProject CreateProjectCopyWithTemplates(params string[] relativePaths)
    {
        var projectDir = Path.Combine(_tempRoot, $"Hud_{Guid.NewGuid():N}");
        Directory.CreateDirectory(projectDir);

        foreach (var rel in relativePaths)
        {
            var src = ResolveTemplateFile(rel.Replace('/', Path.DirectorySeparatorChar));
            var dst = Path.Combine(projectDir, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Copy(src, dst, overwrite: true);
        }

        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "Phase20Hud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, ".tf2studio.json"),
            CopiedFromDefaultTemplate = true
        };
    }

    private static HudScreenService CreateScreenService(out VdfParser vdfParser, out HudScreenParser screenParser)
    {
        vdfParser = new VdfParser();
        var serializer = new VdfSerializer();
        screenParser = new HudScreenParser(vdfParser, new VguiLayoutResolver());
        return new HudScreenService(vdfParser, serializer, screenParser);
    }

    [Fact]
    public void HudScreenCatalog_ContainsAllRama2Screens_WithExistingTemplates()
    {
        var expectedIds = new[]
        {
            "damage_numbers",
            "item_effect_meter",
            "target_id",
            "killfeed",
            "freeze_panel",
            "spectator_health"
        };

        foreach (var id in expectedIds)
        {
            var def = HudScreenCatalog.FindById(id);
            Assert.NotNull(def);
            Assert.Equal(HudScreenCatalog.InGameCategory, def!.Category);
            var templatePath = ResolveTemplateFile(def.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(templatePath));
        }
    }

    [Fact]
    public async Task DamageAccountScreen_LoadsPreviewAndSavesWithoutSpuriousBoundsOrLabel()
    {
        var project = CreateProjectCopyWithTemplates("resource/ui/huddamageaccount.res");
        var service = CreateScreenService(out var parser, out _);
        var def = HudScreenCatalog.FindById("damage_numbers")!;

        var loadResult = await service.LoadScreenAsync(project, def);
        Assert.True(loadResult.IsSuccess);
        var doc = loadResult.Value!;

        var damagePanel = Assert.Single(doc.Elements, e => e.IsDamageAccountPanel);
        Assert.Equal("-90", damagePanel.LabelText);
        Assert.Contains(damagePanel.SubElements, s => s.LabelText == "+25");

        damagePanel.PositiveColorRaw = "0 255 180 255";
        damagePanel.NegativeColorRaw = "255 80 80 255";
        damagePanel.DeltaItemFontBig = "HudFontBig";
        damagePanel.DeltaLifetimeRaw = "2.5";

        var saveResult = await service.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess);

        var savedText = await File.ReadAllTextAsync(doc.FilePath);
        var reparsed = parser.Parse(savedText);
        var block = reparsed.FirstRootBlock!.FindBlock("CDamageAccountPanel")!;
        Assert.Equal("0 255 180 255", block.GetPropertyValue("PositiveColor"));
        Assert.Equal("255 80 80 255", block.GetPropertyValue("NegativeColor"));
        Assert.Equal("HudFontBig", block.GetPropertyValue("delta_item_font_big"));
        Assert.Equal("2.5", block.GetPropertyValue("delta_lifetime"));
        Assert.Null(block.FindProperty("xpos"));
        Assert.Null(block.FindProperty("labelText"));
    }

    [Fact]
    public async Task ItemEffectMeterAndTargetId_LoadHudLayoutContainersCleanly()
    {
        var project = CreateProjectCopyWithTemplates(
            "resource/ui/huditemeffectmeter.res",
            "resource/ui/targetid.res",
            "scripts/hudlayout.res");
        var service = CreateScreenService(out var parser, out _);

        // 1. Medidor de ítem / clase
        var meterLoad = await service.LoadScreenAsync(project, HudScreenCatalog.FindById("item_effect_meter")!);
        Assert.True(meterLoad.IsSuccess);
        var meterDoc = meterLoad.Value!;
        Assert.NotNull(meterDoc.HudLayoutContainer);
        Assert.Equal("HudItemEffectMeter", meterDoc.HudLayoutContainer!.Id);
        // No duplicar HudItemEffectMeter en Elements cuando ya viene como HudLayoutContainer
        Assert.DoesNotContain(meterDoc.Elements, e => string.Equals(e.Id, "HudItemEffectMeter", StringComparison.OrdinalIgnoreCase));

        meterDoc.HudLayoutContainer.CanvasX = 320;
        meterDoc.HudLayoutContainer.XPosRaw = "320";
        meterDoc.HudLayoutContainer.BoundsModifiedByUser = true;
        var meterSave = await service.SaveScreenAsync(meterDoc);
        Assert.True(meterSave.IsSuccess);

        // 2. Target ID
        var targetLoad = await service.LoadScreenAsync(project, HudScreenCatalog.FindById("target_id")!);
        Assert.True(targetLoad.IsSuccess);
        var targetDoc = targetLoad.Value!;
        Assert.NotNull(targetDoc.HudLayoutContainer);
        Assert.Equal("CMainTargetID", targetDoc.HudLayoutContainer!.Id);
        Assert.True(HudPreviewVisibilityPolicy.ShouldAutoPreview(targetDoc.Elements, targetDoc.HudLayoutContainer));
        Assert.Contains(targetDoc.Elements, e => string.Equals(e.Id, "TargetNameLabel", StringComparison.OrdinalIgnoreCase));

        // Verificar que HudItemEffectMeter en hudlayout.res siga intacto y con nuestro cambio
        var layoutText = await File.ReadAllTextAsync(Path.Combine(project.RootDirectory, "scripts", "hudlayout.res"));
        var layoutDoc = parser.Parse(layoutText);
        Assert.Equal("320", layoutDoc.FirstRootBlock!.FindBlock("HudItemEffectMeter")!.GetPropertyValue("xpos"));
        Assert.Equal("0", layoutDoc.FirstRootBlock!.FindBlock("CMainTargetID")!.GetPropertyValue("visible"));
    }

    [Fact]
    public async Task KillfeedVirtualScreen_AndSharedHudLayoutSave_DoNotOverwriteConcurrentDiskChanges()
    {
        var project = CreateProjectCopyWithTemplates("scripts/hudlayout.res");
        var service = CreateScreenService(out var parser, out _);
        var killfeedDef = HudScreenCatalog.FindById("killfeed")!;

        var loadResult = await service.LoadScreenAsync(project, killfeedDef);
        Assert.True(loadResult.IsSuccess);
        var doc = loadResult.Value!;
        Assert.True(doc.IsVirtualHudLayoutScreen);

        var killfeed = Assert.Single(doc.Elements);
        Assert.Equal("HudDeathNotice", killfeed.Id);
        Assert.Equal(4, killfeed.SubElements.Count);

        killfeed.MaxDeathNotices = 6;
        killfeed.LineHeight = 20;
        killfeed.CornerGap = 5;
        killfeed.BaseBackgroundColorRaw = "20 20 20 230";
        HudScreenParser.PopulateSpecialPreviewSubElements(killfeed);
        Assert.Equal(6, killfeed.SubElements.Count);

        // Simular que Proyecto y otra pantalla actualizaron scripts/hudlayout.res en disco mientras Killfeed estaba abierto
        var hudLayoutPath = Path.Combine(project.RootDirectory, "scripts", "hudlayout.res");
        var diskDoc = parser.Parse(await File.ReadAllTextAsync(hudLayoutPath));
        diskDoc.FirstRootBlock!.FindBlock("HudWeaponAmmo")!.SetProperty("xpos", "c-50");
        var refractBlock = new VdfBlockNode("TF2StudioTransparentViewmodel");
        refractBlock.SetProperty("ControlName", "ImagePanel");
        refractBlock.SetProperty("visible", "1");
        diskDoc.FirstRootBlock.AddBlock(refractBlock);
        await File.WriteAllTextAsync(hudLayoutPath, new VdfSerializer().Serialize(diskDoc));

        // Al guardar Killfeed, NO debe pisar TF2StudioTransparentViewmodel ni HudWeaponAmmo
        var saveResult = await service.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess);

        var mergedDoc = parser.Parse(await File.ReadAllTextAsync(hudLayoutPath));
        var root = mergedDoc.FirstRootBlock!;
        var savedNotice = root.FindBlock("HudDeathNotice")!;
        Assert.Equal("6", savedNotice.GetPropertyValue("MaxDeathNotices"));
        Assert.Equal("20", savedNotice.GetPropertyValue("LineHeight"));
        Assert.Equal("5", savedNotice.GetPropertyValue("CornerRadius"));
        Assert.Equal("20 20 20 230", savedNotice.GetPropertyValue("BaseBackgroundColor"));

        // Cambios concurrentes preservados
        Assert.NotNull(root.FindBlock("TF2StudioTransparentViewmodel"));
        Assert.Equal("c-50", root.FindBlock("HudWeaponAmmo")!.GetPropertyValue("xpos"));
    }

    [Fact]
    public async Task FreezePanelAndSpectatorHealth_PrioritizeWin32AndPromoteChildren()
    {
        var project = CreateProjectCopyWithTemplates(
            "resource/ui/freezepanel_basic.res",
            "resource/ui/spectatorguihealth.res");
        var service = CreateScreenService(out var parser, out _);

        var freezeLoad = await service.LoadScreenAsync(project, HudScreenCatalog.FindById("freeze_panel")!);
        Assert.True(freezeLoad.IsSuccess);
        var freezeDoc = freezeLoad.Value!;

        var lockedRoot = Assert.Single(freezeDoc.Elements, e => string.Equals(e.Id, "FreezePanel", StringComparison.OrdinalIgnoreCase));
        Assert.True(lockedRoot.IsRootScreenLocked);
        Assert.False(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(lockedRoot));

        var freezeBase = Assert.Single(freezeDoc.Elements, e => string.Equals(e.Id, "FreezePanelBase", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("[$WIN32]", freezeBase.SourceBlock?.Condition);
        Assert.Contains(freezeDoc.Elements, e => string.Equals(e.Id, "FreezeLabelKiller", StringComparison.OrdinalIgnoreCase) && e.ParentContainerId == "FreezePanelBase");
        Assert.Contains(freezeDoc.Elements, e => string.Equals(e.Id, "NemesisSubPanel", StringComparison.OrdinalIgnoreCase) && e.ParentContainerId == "FreezePanelBase");

        freezeBase.XPosRaw = "r300";
        Assert.True((await service.SaveScreenAsync(freezeDoc)).IsSuccess);

        var reparsedFreeze = parser.Parse(await File.ReadAllTextAsync(freezeDoc.FilePath));
        var win32Block = reparsedFreeze.FirstRootBlock!.FindBlock("FreezePanelBase")!;
        Assert.Equal("[$WIN32]", win32Block.Condition);
        Assert.Equal("r300", win32Block.GetPropertyValue("xpos"));

        // Salud de espectador
        var specLoad = await service.LoadScreenAsync(project, HudScreenCatalog.FindById("spectator_health")!);
        Assert.True(specLoad.IsSuccess);
        var specDoc = specLoad.Value!;
        Assert.Contains(specDoc.Elements, e => string.Equals(e.Id, "PlayerStatusHealthImage", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(specDoc.Elements, e => string.Equals(e.Id, "PlayerStatusHealthValue", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ClientSchemeService_ListsAndUpdatesColorsAndFonts_Losslessly()
    {
        var raw = File.ReadAllText(ResolveTemplateFile("resource/clientscheme.res"));
        var parser = new VdfParser();
        var serializer = new VdfSerializer();
        var service = new ClientSchemeService();
        var doc = parser.Parse(raw);

        var colors = service.ListNamedColors(doc);
        Assert.Contains(colors, c => string.Equals(c.Key, "TanLight", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(colors, c => string.Equals(c.Key, "Orange", StringComparison.OrdinalIgnoreCase));

        var primaryColors = colors.Where(c => c.IsPrimaryStyle).ToList();
        Assert.InRange(primaryColors.Count, 12, 20);
        Assert.Contains(primaryColors, c => c.Category == "Textos" && c.DisplayName == "Texto principal claro");
        Assert.Contains(primaryColors, c => c.Category == "Equipos" && c.DisplayName == "Color equipo BLU");

        Assert.True(service.UpdateNamedColor(doc, "TanLight", new HudColor(255, 240, 190, 255)));
        Assert.Equal(new HudColor(255, 240, 190, 255), service.ResolveColor(doc, "TanLight"));

        var fonts = service.ListFonts(doc);
        var primaryFonts = fonts.Where(f => f.IsPrimaryStyle).ToList();
        Assert.InRange(primaryFonts.Count, 10, 15);
        Assert.Contains(primaryFonts, f => f.Category == "Salud y Munición" && f.DisplayName.Contains("salud y munición", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(primaryFonts, f => f.Category == "Marcador y detalles" && f.DisplayName.Contains("marcador", StringComparison.OrdinalIgnoreCase));

        var defaultFont = Assert.Single(fonts, f => string.Equals(f.Name, "Default", StringComparison.OrdinalIgnoreCase));
        Assert.True(defaultFont.ResolutionBlockCount >= 5);

        Assert.True(service.UpdateFontTallAndWeight(doc, "Default", 18, 700));
        var defaultBlock = doc.FirstRootBlock!.FindBlock("Fonts")!.FindBlock("Default")!;
        var block1 = defaultBlock.FindBlock("1")!;
        var block4 = defaultBlock.FindBlock("4")!;
        Assert.Equal("18", block1.GetPropertyValue("tall"));
        Assert.Equal("700", block1.GetPropertyValue("weight"));
        // Conserva atributos de resolución sin borrar yres / range
        Assert.Equal("480 599", block1.GetPropertyValue("yres"));
        Assert.NotNull(block4.GetPropertyValue("yres"));
        Assert.True(int.Parse(block4.GetPropertyValue("tall")!) > 18);

        // Round-trip VDF sin pérdida
        var reparsed = parser.Parse(serializer.Serialize(doc));
        Assert.Equal("255 240 190 255", reparsed.FirstRootBlock!.FindBlock("Colors")!.GetPropertyValue("TanLight"));
        Assert.Equal("18", reparsed.FirstRootBlock.FindBlock("Fonts")!.FindBlock("Default")!.FindBlock("1")!.GetPropertyValue("tall"));
    }

    [Fact]
    public void LocalizationAndDisplayNames_CoverNewRama2ControlsAndTokens()
    {
        var loc = new Tf2LocalizationService();
        Assert.Equal("Jugador Objetivo", loc.ResolveText("%targetname%"));
        Assert.Equal("125 / 125", loc.ResolveText("%targetdata%"));
        Assert.Equal("Jugador Enemigo", loc.ResolveText("%killername%"));
        Assert.Equal("Némesis", loc.ResolveText("%nemesisname%"));

        Assert.Equal("Números de daño", HudControlDisplayNames.GetFriendlyName("CDamageAccountPanel"));
        Assert.Equal("Killfeed (Registro de bajas)", HudControlDisplayNames.GetFriendlyName("HudDeathNotice"));
        Assert.Equal("Contenedor medidor de ítem", HudControlDisplayNames.GetFriendlyName("HudItemEffectMeter"));
        Assert.Equal("Contenedor Target ID", HudControlDisplayNames.GetFriendlyName("CMainTargetID"));
        Assert.Equal("Contenedor panel de muerte", HudControlDisplayNames.GetFriendlyName("FreezePanelBase"));
    }

    [Fact]
    public async Task ClassSelection_IgnoresX360Blocks_AndHidesModelPanelWithSafeNonZeroBounds()
    {
        var project = CreateProjectCopyWithTemplates("resource/ui/classselection.res");
        var service = CreateScreenService(out var parser, out _);
        var classDef = HudScreenCatalog.FindById("class_select")!;

        var loadResult = await service.LoadScreenAsync(project, classDef);
        Assert.True(loadResult.IsSuccess);
        var doc = loadResult.Value!;

        // Bloque Footer [$X360] no debe cargarse ni contaminarse con xpos/wide por defecto
        Assert.DoesNotContain(doc.Elements, e => string.Equals(e.Id, "Footer", StringComparison.OrdinalIgnoreCase));

        var menuBg = Assert.Single(doc.Elements, e => string.Equals(e.Id, "MenuBG", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("ModelPanel", menuBg.ControlName, StringComparison.OrdinalIgnoreCase);

        menuBg.Visible = false;
        menuBg.IsHiddenByUser = true;

        var saveResult = await service.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess);

        var reparsed = parser.Parse(await File.ReadAllTextAsync(doc.FilePath));
        var footerX360 = reparsed.FirstRootBlock!.Blocks.First(b => string.Equals(b.Key, "Footer", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("[$X360]", footerX360.Condition);
        Assert.Null(footerX360.FindProperty("xpos"));
        Assert.Null(footerX360.FindProperty("wide"));

        var savedMenuBg = reparsed.FirstRootBlock.FindBlock("MenuBG")!;
        Assert.Equal("0", savedMenuBg.GetPropertyValue("visible"));
        Assert.Equal("0", savedMenuBg.GetPropertyValue("enabled"));
        Assert.Equal("1", savedMenuBg.GetPropertyValue("wide"));
        Assert.Equal("1", savedMenuBg.GetPropertyValue("tall"));
    }

    [Fact]
    public void HudColor_HsvRoundTrip_ConvertsBidirectionally()
    {
        var samples = new[]
        {
            new HudColor(235, 226, 202, 255),
            new HudColor(207, 106, 50, 200),
            new HudColor(104, 124, 155, 255),
            new HudColor(76, 107, 34, 180)
        };

        foreach (var original in samples)
        {
            var (h, s, v) = original.ToHsv();
            var roundTrip = HudColor.FromHsv(h, s, v, original.A);
            Assert.InRange(Math.Abs(roundTrip.R - original.R), 0, 1);
            Assert.InRange(Math.Abs(roundTrip.G - original.G), 0, 1);
            Assert.InRange(Math.Abs(roundTrip.B - original.B), 0, 1);
            Assert.Equal(original.A, roundTrip.A);
        }
    }
}

