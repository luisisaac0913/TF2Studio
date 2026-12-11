using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Materials;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase45NaturalNamesAndChildClampingTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase45NaturalNamesAndChildClampingTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase45Tests_{Guid.NewGuid():N}");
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

    private StudioProject CreateProjectWithTemplateFiles(params string[] relativePaths)
    {
        var projectDir = Path.Combine(_tempRoot, $"Hud_{Guid.NewGuid():N}");
        Directory.CreateDirectory(projectDir);

        var templateRoot = ResolveTemplateDirectory();
        File.WriteAllText(
            Path.Combine(projectDir, "info.vdf"),
            "\"HudPhase45\"\r\n{\r\n\t\"ui_version\"\t\"3\"\r\n}\r\n");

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
            Name = "HudPhase45",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "HudPhase45.tf2studio.json"),
            CopiedFromDefaultTemplate = true
        };
    }

    private static HudScreenService CreateScreenService(out VdfParser parser, out VdfSerializer serializer)
    {
        parser = new VdfParser();
        serializer = new VdfSerializer();
        return new HudScreenService(parser, serializer, new HudScreenParser(parser, new VguiLayoutResolver()));
    }

    [Fact]
    public void ChildClamping_StrictlyPreventsChildLeavingParentUntilParentGrows()
    {
        var parent = new HudVisualElement
        {
            Id = "ParentButton",
            FriendlyName = "Botón padre",
            CanvasX = 100,
            CanvasY = 200,
            CanvasWidth = 140,
            CanvasHeight = 40
        };
        var child = new HudVisualElement
        {
            Id = "SubImage",
            FriendlyName = "Ícono",
            IsNestedChild = true,
            ParentContainerElement = parent,
            ParentOffsetX = 100,
            ParentOffsetY = 200,
            ParentContainerWidth = 140,
            ParentContainerHeight = 40,
            CanvasX = 108,
            CanvasY = 208,
            CanvasWidth = 24,
            CanvasHeight = 24
        };

        // Intentar arrastrar fuera por derecha y abajo (parent es 100..240, 200..240)
        var movedOutBottomRight = HudChildBoundaryClamp.ClampCanvasMove(
            child, candidateCanvasX: 250, candidateCanvasY: 260, width: 24, height: 24, canvasWidth: 854, canvasHeight: 480);
        Assert.Equal(216.0, movedOutBottomRight.X, 1); // 240 - 24
        Assert.Equal(216.0, movedOutBottomRight.Y, 1); // 240 - 24
        Assert.Equal(24.0, movedOutBottomRight.Width, 1);
        Assert.Equal(24.0, movedOutBottomRight.Height, 1);

        // Intentar arrastrar fuera por izquierda y arriba
        var movedOutTopLeft = HudChildBoundaryClamp.ClampCanvasMove(
            child, candidateCanvasX: 50, candidateCanvasY: 150, width: 24, height: 24, canvasWidth: 854, canvasHeight: 480);
        Assert.Equal(100.0, movedOutTopLeft.X, 1);
        Assert.Equal(200.0, movedOutTopLeft.Y, 1);

        // Intentar agrandar hijo más allá del padre (desde x=108 -> máximo ancho restante es 132)
        var resizedTooBig = HudChildBoundaryClamp.ClampCanvasResize(
            child, candidateCanvasX: 108, candidateCanvasY: 208, candidateWidth: 300, candidateHeight: 100, canvasWidth: 854, canvasHeight: 480);
        Assert.Equal(132.0, resizedTooBig.Width, 1);
        Assert.Equal(32.0, resizedTooBig.Height, 1);

        // Agrandar primero el padre y verificar que ahora el hijo sí puede crecer
        parent.CanvasWidth = 300;
        parent.CanvasHeight = 90;
        child.ParentContainerWidth = 300;
        child.ParentContainerHeight = 90;

        var resizedAfterParentGrow = HudChildBoundaryClamp.ClampCanvasResize(
            child, candidateCanvasX: 108, candidateCanvasY: 208, candidateWidth: 260, candidateHeight: 70, canvasWidth: 854, canvasHeight: 480);
        Assert.Equal(260.0, resizedAfterParentGrow.Width, 1);
        Assert.Equal(70.0, resizedAfterParentGrow.Height, 1);
    }

    [Fact]
    public async Task NaturalDisplayNames_NeverExposeRawTechnicalIdsAcrossUiScreens()
    {
        // 1. Verificar casos explícitos mencionados y controles sin mapeo manual
        var explicitIds = new[]
        {
            "PlayerStatusHealthValue",
            "Notifications_ShowButtonPanel_SB",
            "LoadoutPresetPanel",
            "TF2Studio_ImagenPng_1",
            "ClassBarLabel9A",
            "UnknownMysteryButton",
            "UnmappedFancyLabel"
        };

        foreach (var id in explicitIds)
        {
            var friendly = HudControlDisplayNames.GetFriendlyName(id, id);
            Assert.False(
                HudControlDisplayNames.IsLikelyRawTechnicalIdentifier(friendly),
                $"El nombre '{friendly}' derivado de '{id}' sigue pareciendo un identificador técnico.");
        }

        // 2. Verificar pantallas reales de Menú y En partida (incluidas Equipamiento, Estadísticas e Inventario)
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/classloadoutpanel.res",
            "resource/ui/charinfopanel.res",
            "resource/ui/charinfoloadoutsubpanel.res",
            "resource/ui/statsummary.res",
            "resource/ui/econ/backpackpanel.res",
            "resource/ui/mainmenuoverride.res",
            "resource/ui/matchmakingdashboard.res",
            "resource/ui/hudplayerhealth.res");

        var screenService = CreateScreenService(out _, out _);
        var screenIds = new[]
        {
            "loadout",
            "charinfo_frame",
            "inventory_menu",
            "loading_stats",
            "inventory",
            "main_menu",
            "mode_selector",
            "health"
        };

        foreach (var screenId in screenIds)
        {
            var spec = HudScreenCatalog.FindById(screenId)!;
            var doc = (await screenService.LoadScreenAsync(project, spec)).Value!;

            foreach (var element in doc.Elements)
            {
                AssertNoRawTechnicalFriendlyNamesRecursive(element, spec.RelativePath);
            }
        }

        // 3. Verificar nombres clave pedidos y guías de Equipamiento / Estadísticas / Inventario
        Assert.Equal("Fondo superior", HudControlDisplayNames.GetFriendlyName("BackgroundHeader"));
        Assert.Equal("Fondo inferior", HudControlDisplayNames.GetFriendlyName("BackgroundFooter"));
        Assert.Equal("Fondo del inventario", HudControlDisplayNames.GetFriendlyName("MainBackground"));
        Assert.Equal("Equipamientos (A, B, C, D)", HudControlDisplayNames.GetFriendlyName("loadout_preset_panel"));
        Assert.Equal("Modelo del personaje", HudControlDisplayNames.GetFriendlyName("classmodelpanel"));
        Assert.Equal("Título (Tu informe)", HudControlDisplayNames.GetFriendlyName("AveragesLabel"));
        Assert.Equal("Selector de estadística 1", HudControlDisplayNames.GetFriendlyName("BarChartComboA"));
        Assert.Equal("Selector de estadística 2", HudControlDisplayNames.GetFriendlyName("BarChartComboB"));
        Assert.Equal("Tabla de estadísticas por clase", HudControlDisplayNames.GetFriendlyName("AveragesBG"));
        Assert.Equal("Retrato", HudControlDisplayNames.GetFriendlyName("TipImage"));
        Assert.Equal("Selector de clase", HudControlDisplayNames.GetFriendlyName("ClassCombo"));
        Assert.Equal("Estadísticas", HudControlDisplayNames.GetFriendlyName("RecordsSubBG1"));
        Assert.Equal("Imagen de Scout", HudControlDisplayNames.GetFriendlyName("scout"));
        Assert.Equal("Imagen de Spy", HudControlDisplayNames.GetFriendlyName("spy"));
        Assert.Equal("Pinturas de guerra", HudControlDisplayNames.GetFriendlyName("ShowPaintkitsButton"));
    }

    private static void AssertNoRawTechnicalFriendlyNamesRecursive(HudVisualElement element, string screenPath)
    {
        var label = HudOverlayGeometry.ResolveCompactLabel(element);
        Assert.False(
            HudControlDisplayNames.IsLikelyRawTechnicalIdentifier(element.FriendlyName),
            $"{screenPath}: elemento '{element.Id}' tiene FriendlyName técnico '{element.FriendlyName}'.");
        Assert.False(
            HudControlDisplayNames.IsLikelyRawTechnicalIdentifier(label),
            $"{screenPath}: elemento '{element.Id}' produjo etiqueta técnica '{label}'.");

        foreach (var child in element.NestedChildren)
        {
            AssertNoRawTechnicalFriendlyNamesRecursive(child, screenPath);
        }
    }

    [Fact]
    public async Task DifferentialExport_AndBackgroundProtection_PreserveMenuBackgroundAndMatchmakingTopBar()
    {
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/mainmenuoverride.res",
            "resource/ui/matchmakingdashboard.res",
            "resource/ui/hudplayerhealth.res");

        var screenService = CreateScreenService(out var parser, out var serializer);
        var bgService = new MenuBackgroundService(parser, serializer);

        // 1. Aplicar fondo personalizado en materials/console/ + verificar inclusión diferencial
        var solidPixels = new byte[4 * 4 * 4];
        for (var i = 0; i < solidPixels.Length; i += 4)
        {
            solidPixels[i] = 40;
            solidPixels[i + 1] = 120;
            solidPixels[i + 2] = 200;
            solidPixels[i + 3] = 255;
        }

        var media = new TF2Studio.Core.Entities.MenuMediaSettings { OverrideSeasonalBackgrounds = true };
        var bgApply = await bgService.ApplyAsync(project, media, new RgbaImage(4, 4, solidPixels));
        Assert.True(bgApply.IsSuccess);

        // 2. Simular edición directa en Background y bloqueo seguro en TopBar (matchmakingdashboard.res)
        var mainMenuDoc = (await screenService.LoadScreenAsync(project, HudScreenCatalog.FindById("main_menu")!)).Value!;
        var bgElement = mainMenuDoc.Elements.First(e => e.Id.Equals("Background", StringComparison.OrdinalIgnoreCase));
        bgElement.Image = "replay/thumbnails/custom_bg";
        bgElement.ImageModifiedByUser = true;
        bgElement.Visible = true;
        Assert.True((await screenService.SaveScreenAsync(mainMenuDoc)).IsSuccess);

        var savedMenuVdf = await File.ReadAllTextAsync(mainMenuDoc.FilePath);
        var parsedSavedMenu = parser.Parse(savedMenuVdf);
        var savedBg = parsedSavedMenu.FirstRootBlock!.FindBlock("Background")!;
        Assert.Equal("1", savedBg.GetPropertyValue("visible"));
        Assert.Equal("replay/thumbnails/custom_bg", savedBg.FindBlock("if_christmas_1")!.GetPropertyValue("image"));

        // Intentar ocultar TopBar no debe colapsarlo ni ocultar FindAGameButton
        var mmDoc = (await screenService.LoadScreenAsync(project, HudScreenCatalog.FindById("mode_selector")!)).Value!;
        var topBar = mmDoc.Elements.First(e => e.Id.Equals("TopBar", StringComparison.OrdinalIgnoreCase));
        topBar.Visible = false;
        topBar.IsHiddenByUser = true;
        Assert.True((await screenService.SaveScreenAsync(mmDoc)).IsSuccess);

        var savedMm = parser.Parse(await File.ReadAllTextAsync(mmDoc.FilePath));
        var savedTopBar = savedMm.FirstRootBlock!.FindBlock("TopBar")!;
        Assert.Null(savedTopBar.FindProperty("tf2studio_hidden"));
        Assert.NotEqual("9999", savedTopBar.GetPropertyValue("xpos"));
        Assert.Equal("1", savedTopBar.FindBlock("FindAGameButton")!.GetPropertyValue("visible"));

        // Exportación diferencial debe incluir info.vdf, materials/console/*, mainmenuoverride.res y matchmakingdashboard.res
        var customDir = Path.Combine(_tempRoot, "tf_custom");
        Directory.CreateDirectory(customDir);
        var installRes = await screenService.InstallToCustomAsync(project, customDir, differentialOnly: true);
        Assert.True(installRes.IsSuccess);

        var installedRoot = Path.Combine(customDir, project.Name);
        Assert.True(File.Exists(Path.Combine(installedRoot, "info.vdf")));
        Assert.True(File.Exists(Path.Combine(installedRoot, "materials", "console", "background01_widescreen.vtf")));
        Assert.True(File.Exists(Path.Combine(installedRoot, "resource", "ui", "mainmenuoverride.res")));
        Assert.True(File.Exists(Path.Combine(installedRoot, "resource", "ui", "matchmakingdashboard.res")));
        Assert.False(File.Exists(Path.Combine(installedRoot, "resource", "ui", "hudplayerhealth.res")));
    }

    [Fact]
    public async Task LoadoutCharInfoAndInventoryMenu_LoadSaveLosslessly_AndProtectBackgrounds()
    {
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/classloadoutpanel.res",
            "resource/ui/charinfopanel.res",
            "resource/ui/charinfoloadoutsubpanel.res");

        var screenService = CreateScreenService(out var parser, out _);

        // 1. Equipamiento + guías de ranuras y marco
        var loadoutDoc = (await screenService.LoadScreenAsync(project, HudScreenCatalog.FindById("loadout")!)).Value!;
        var charInfoDoc = (await screenService.LoadScreenAsync(project, HudScreenCatalog.FindById("charinfo_frame")!)).Value!;
        var guides = HudOverlayGeometry.BuildScreenContextualGuides(loadoutDoc, new VguiLayoutResolver(), 854, 480, charInfoDoc);
        Assert.Contains(guides, g => g.Label == "Arma 1");
        Assert.Contains(guides, g => g.Label == "Cosmético 3");
        Assert.Contains(guides, g => g.Label == "Equipamiento extra");
        Assert.Contains(guides, g => g.Label == "Pestaña Equipamiento");
        Assert.Contains(guides, g => g.Label == "Atrás");

        var classLabel = loadoutDoc.Elements.First(e => e.Id.Equals("ClassLabel", StringComparison.OrdinalIgnoreCase));
        classLabel.CanvasX = 200;
        classLabel.BoundsModifiedByUser = true;
        Assert.True((await screenService.SaveScreenAsync(loadoutDoc)).IsSuccess);
        var reparsedLoadout = parser.Parse(await File.ReadAllTextAsync(loadoutDoc.FilePath));
        Assert.NotNull(reparsedLoadout.FirstRootBlock!.FindBlock("class_loadout_panel")!.FindBlock("modelpanels_kv"));

        // 2. Marco CharInfo: ocultar Fondo superior no colapsa bounds ni rompe Atrás
        var bgHeader = charInfoDoc.Elements.First(e => e.Id.Equals("BackgroundHeader", StringComparison.OrdinalIgnoreCase));
        var backBtn = charInfoDoc.Elements.First(e => e.Id.Equals("BackButton", StringComparison.OrdinalIgnoreCase));
        Assert.True(HudPreviewVisibilityPolicy.IsProtectedBackground(bgHeader));
        Assert.True(HudPreviewVisibilityPolicy.ResolveCanvasZPos(bgHeader, bgHeader.ZPos) <
                    HudPreviewVisibilityPolicy.ResolveCanvasZPos(backBtn, backBtn.ZPos));

        bgHeader.Visible = false;
        bgHeader.IsHiddenByUser = true;
        Assert.True((await screenService.SaveScreenAsync(charInfoDoc)).IsSuccess);
        var reparsedCharInfo = parser.Parse(await File.ReadAllTextAsync(charInfoDoc.FilePath));
        var savedHeader = reparsedCharInfo.FirstRootBlock!.FindBlock("BackgroundHeader")!;
        Assert.Equal("0", savedHeader.GetPropertyValue("visible"));
        Assert.NotEqual("9999", savedHeader.GetPropertyValue("xpos"));
        Assert.Equal("1", reparsedCharInfo.FirstRootBlock.FindBlock("BackButton")!.GetPropertyValue("visible"));
        Assert.NotNull(reparsedCharInfo.FirstRootBlock.FindBlock("Sheet")!.FindBlock("tabskv"));

        // 3. Menú de Inventario: miniaturas activeimage de Scout..Spy
        var invMenuDoc = (await screenService.LoadScreenAsync(project, HudScreenCatalog.FindById("inventory_menu")!)).Value!;
        var scoutCard = invMenuDoc.Elements.First(e => e.Id.Equals("scout", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Imagen de Scout", scoutCard.FriendlyName);
        Assert.Equal("class_sel_sm_scout_red", scoutCard.Image);

        // 4. Placeholders internos ocultos de Menú de Inventario no se dibujan con Mostrar ocultos = false
        //    y exponen nombres descriptivos claros al activar Mostrar ocultos.
        var rootSubPanel = Assert.Single(invMenuDoc.Elements, e => e.Id == "CharInfoLoadoutSubPanel");
        var armoryPanel = Assert.Single(invMenuDoc.Elements, e => e.Id == "armory_panel");
        var inspectionPanel = Assert.Single(invMenuDoc.Elements, e => e.Id == "InspectionPanel");
        var backpackPlaceholder = Assert.Single(invMenuDoc.Elements, e => e.Id == "backpack_panel");
        var loadoutPlaceholder = Assert.Single(invMenuDoc.Elements, e => e.Id == "class_loadout_panel");
        var hiddenItemsLabel = Assert.Single(invMenuDoc.Elements, e => e.Id == "ItemsLabel");

        Assert.False(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(rootSubPanel));
        Assert.False(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(backpackPlaceholder));
        Assert.False(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(loadoutPlaceholder));

        Assert.True(HudPreviewVisibilityPolicy.IsInventoryInternalPlaceholder(armoryPanel));
        Assert.True(HudPreviewVisibilityPolicy.IsInventoryInternalPlaceholder(inspectionPanel));
        Assert.True(HudPreviewVisibilityPolicy.IsInventoryInternalPlaceholder(hiddenItemsLabel));

        Assert.False(HudPreviewVisibilityPolicy.ShouldAutoPreview(invMenuDoc.Elements, armoryPanel));
        Assert.False(HudPreviewVisibilityPolicy.ShouldAutoPreview(invMenuDoc.Elements, inspectionPanel));
        Assert.False(HudPreviewVisibilityPolicy.ShouldAutoPreview(invMenuDoc.Elements, hiddenItemsLabel));

        Assert.False(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(armoryPanel, showStockHiddenElements: false, showUserHiddenElements: false));
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(inspectionPanel, showStockHiddenElements: false, showUserHiddenElements: false));
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(hiddenItemsLabel, showStockHiddenElements: false, showUserHiddenElements: false));

        Assert.True(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(armoryPanel, showStockHiddenElements: true, showUserHiddenElements: false));
        Assert.True(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(inspectionPanel, showStockHiddenElements: true, showUserHiddenElements: false));

        Assert.Equal("Contenedor interno (Armería)", HudControlDisplayNames.GetFriendlyName("armory_panel"));
        Assert.Equal("Contenedor interno (Armería)", HudControlDisplayNames.GetFriendlyName("ArmoryPanel"));
        Assert.Equal("Contenedor interno (Mochila)", HudControlDisplayNames.GetFriendlyName("backpack_panel"));
        Assert.Equal("Contenedor interno (Mochila)", HudControlDisplayNames.GetFriendlyName("BackpackPanel"));
        Assert.Equal("Contenedor auxiliar", HudControlDisplayNames.GetFriendlyName("InspectionPanel"));
        Assert.Equal("Contenedor interno (Equipamiento)", HudControlDisplayNames.GetFriendlyName("class_loadout_panel"));
        Assert.True(HudPreviewVisibilityPolicy.ResolveCanvasZPos(armoryPanel, armoryPanel.ZPos) < scoutCard.ZPos);
        Assert.True(HudPreviewVisibilityPolicy.ResolveCanvasZPos(inspectionPanel, inspectionPanel.ZPos) < scoutCard.ZPos);
    }
}
