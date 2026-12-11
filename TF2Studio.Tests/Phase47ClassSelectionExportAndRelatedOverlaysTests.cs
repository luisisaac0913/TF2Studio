using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Materials;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase47ClassSelectionExportAndRelatedOverlaysTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase47ClassSelectionExportAndRelatedOverlaysTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase47Tests_{Guid.NewGuid():N}");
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
            "\"HudPhase47\"\r\n{\r\n\t\"ui_version\"\t\"3\"\r\n}\r\n");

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
            Name = "HudPhase47",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "HudPhase47.tf2studio.json"),
            CopiedFromDefaultTemplate = true
        };
    }

    private static HudScreenService CreateScreenService(out VdfParser parser, out VdfSerializer serializer)
    {
        parser = new VdfParser();
        serializer = new VdfSerializer();
        return new HudScreenService(parser, serializer, new HudScreenParser(parser, new VguiLayoutResolver()));
    }

    private static async Task WriteDummyVtfMaterialAsync(string projectDir, string assetName)
    {
        var dir = Path.Combine(projectDir, "materials", "vgui", "replay", "thumbnails");
        Directory.CreateDirectory(dir);

        var rgba = new byte[4 * 4 * 4];
        for (var i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = 240;
            rgba[i + 1] = 80;
            rgba[i + 2] = 80;
            rgba[i + 3] = 255;
        }

        var vtf = VtfGenerator.CreateVtfFromRgba(new RgbaImage(4, 4, rgba));
        var vmt = VtfGenerator.BuildVmtContent($"vgui/replay/thumbnails/{assetName}");
        await File.WriteAllBytesAsync(Path.Combine(dir, $"{assetName}.vtf"), vtf);
        await File.WriteAllTextAsync(Path.Combine(dir, $"{assetName}.vmt"), vmt);
    }

    [Fact]
    public async Task ClassSelection_ImagePanelAndCExImageButtonSubImage_PreservePaintBackgroundAndSyncAllStatesAndMaterials()
    {
        var project = CreateProjectWithTemplateFiles("resource/ui/classselection.res");
        await WriteDummyVtfMaterialAsync(project.RootDirectory, "custom_scout");
        await WriteDummyVtfMaterialAsync(project.RootDirectory, "custom_soldier");
        await WriteDummyVtfMaterialAsync(project.RootDirectory, "custom_shield");

        var classPath = Path.Combine(project.RootDirectory, "resource", "ui", "classselection.res");
        var service = CreateScreenService(out var parser, out var serializer);

        // Simular estado roto previo en scout (SubImage con paintbackground "0" e image_default viejo)
        // + ImagePanel añadido con paintbackground "0"
        var seedVdf = parser.Parse(await File.ReadAllTextAsync(classPath));
        var rootBlock = seedVdf.FirstRootBlock!;
        var seedScout = rootBlock.FindBlock("scout")!;
        var seedSub = seedScout.FindBlock("SubImage");
        if (seedSub is null)
        {
            seedSub = new VdfBlockNode("SubImage");
            seedSub.SetProperty("ControlName", "ImagePanel");
            seedSub.SetProperty("fieldName", "SubImage");
            seedSub.SetProperty("xpos", "0");
            seedSub.SetProperty("ypos", "0");
            seedSub.SetProperty("zpos", "7");
            seedSub.SetProperty("wide", "99");
            seedSub.SetProperty("tall", "99");
            seedScout.AddBlock(seedSub);
        }
        seedSub.SetProperty("visible", "1");
        seedSub.SetProperty("enabled", "1");
        seedSub.SetProperty("image", "replay/thumbnails/custom_scout");
        seedSub.SetProperty("scaleImage", "1");
        seedSub.SetProperty("paintbackground", "0");

        var shieldBlock = new VdfBlockNode("TF2Studio_ImagenPng_4");
        shieldBlock.SetProperty("ControlName", "ImagePanel");
        shieldBlock.SetProperty("fieldName", "TF2Studio_ImagenPng_4");
        shieldBlock.SetProperty("xpos", "c-19");
        shieldBlock.SetProperty("ypos", "c-203");
        shieldBlock.SetProperty("zpos", "22");
        shieldBlock.SetProperty("wide", "38");
        shieldBlock.SetProperty("tall", "37");
        shieldBlock.SetProperty("visible", "1");
        shieldBlock.SetProperty("enabled", "1");
        shieldBlock.SetProperty("image", "replay/thumbnails/custom_shield");
        shieldBlock.SetProperty("scaleImage", "1");
        shieldBlock.SetProperty("paintbackground", "0");
        rootBlock.AddBlock(shieldBlock);
        await File.WriteAllTextAsync(classPath, serializer.Serialize(seedVdf));

        var spec = HudScreenCatalog.FindById("class_select")!;
        var doc = (await service.LoadScreenAsync(project, spec)).Value!;

        // Editar también soldier como ocurre al reemplazar un ícono desde TF2 Studio
        var soldier = Assert.Single(doc.Elements, e => e.Id == "soldier");
        soldier.Image = "replay/thumbnails/custom_soldier";
        soldier.ImageModifiedByUser = true;
        soldier.ScaleImage = true;
        soldier.ScaleImageModifiedByUser = true;

        var shield = Assert.Single(doc.Elements, e => e.Id == "TF2Studio_ImagenPng_4");
        shield.Image = "replay/thumbnails/custom_shield";
        shield.ImageModifiedByUser = true;

        var saveRes = await service.SaveScreenAsync(doc);
        Assert.True(saveRes.IsSuccess);

        var savedVdf = parser.Parse(await File.ReadAllTextAsync(classPath));
        var savedRoot = savedVdf.FirstRootBlock!;

        // 1. scout debe haber sanado image_default / image_armed / image_selected / image_depressed y quitado paintbackground "0" de SubImage
        var savedScout = savedRoot.FindBlock("scout")!;
        Assert.Equal("replay/thumbnails/custom_scout", savedScout.GetPropertyValue("image_default"));
        Assert.Equal("replay/thumbnails/custom_scout", savedScout.GetPropertyValue("image_armed"));
        Assert.Equal("replay/thumbnails/custom_scout", savedScout.GetPropertyValue("image_selected"));
        Assert.Equal("replay/thumbnails/custom_scout", savedScout.GetPropertyValue("image_depressed"));
        var savedScoutSub = savedScout.FindBlock("SubImage")!;
        Assert.Equal("replay/thumbnails/custom_scout", savedScoutSub.GetPropertyValue("image"));
        Assert.Equal("1", savedScoutSub.GetPropertyValue("visible"));
        Assert.Equal("1", savedScoutSub.GetPropertyValue("enabled"));
        Assert.NotEqual("0", savedScoutSub.GetPropertyValue("paintbackground"));

        // 2. soldier debe mantener sincronizados botón (todos sus estados) y SubImage sin paintbackground "0" en SubImage
        var savedSoldier = savedRoot.FindBlock("soldier")!;
        Assert.Equal("replay/thumbnails/custom_soldier", savedSoldier.GetPropertyValue("image_default"));
        Assert.Equal("replay/thumbnails/custom_soldier", savedSoldier.GetPropertyValue("image_armed"));
        Assert.Equal("replay/thumbnails/custom_soldier", savedSoldier.GetPropertyValue("image_selected"));
        Assert.Equal("replay/thumbnails/custom_soldier", savedSoldier.GetPropertyValue("image_depressed"));
        if (savedSoldier.FindBlock("SubImage") is { } savedSoldierSub)
        {
            Assert.Equal("replay/thumbnails/custom_soldier", savedSoldierSub.GetPropertyValue("image"));
            Assert.NotEqual("0", savedSoldierSub.GetPropertyValue("paintbackground"));
        }

        // 3. Shield ImagePanel NO debe conservar paintbackground "0" (en TF2 ocultaría la textura)
        var savedShield = savedRoot.FindBlock("TF2Studio_ImagenPng_4")!;
        Assert.NotEqual("0", savedShield.GetPropertyValue("paintbackground"));
        Assert.Equal("1", savedShield.GetPropertyValue("scaleImage"));

        // 4. Exportación diferencial a tf/custom debe incluir classselection.res y todos los VTF/VMT
        var customDir = Path.Combine(_tempRoot, "tf", "custom");
        Directory.CreateDirectory(customDir);
        var install = await service.InstallToCustomAsync(project, customDir, differentialOnly: true);
        Assert.True(install.IsSuccess);

        var exportedRoot = Path.Combine(customDir, project.Name);
        Assert.True(File.Exists(Path.Combine(exportedRoot, "resource", "ui", "classselection.res")));
        Assert.True(File.Exists(Path.Combine(exportedRoot, "materials", "vgui", "replay", "thumbnails", "custom_scout.vtf")));
        Assert.True(File.Exists(Path.Combine(exportedRoot, "materials", "vgui", "replay", "thumbnails", "custom_soldier.vtf")));
        Assert.True(File.Exists(Path.Combine(exportedRoot, "materials", "vgui", "replay", "thumbnails", "custom_shield.vtf")));
    }

    [Fact]
    public async Task RelatedScreensOverlay_MenuGroup_IsBidirectional()
    {
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/mainmenuoverride.res",
            "resource/ui/matchmakingdashboard.res");
        var service = CreateScreenService(out _, out _);

        var menuRelated = HudRelatedScreensOverlayService.GetRelatedScreenDefinitions("resource/ui/mainmenuoverride.res");
        Assert.Single(menuRelated);
        Assert.Equal("mode_selector", menuRelated[0].Id);

        var mmRelated = HudRelatedScreensOverlayService.GetRelatedScreenDefinitions("resource/ui/matchmakingdashboard.res");
        Assert.Single(mmRelated);
        Assert.Equal("main_menu", mmRelated[0].Id);

        var outlinesOnMenu = await HudRelatedScreensOverlayService.BuildRelatedOutlinesAsync(
            project, service, "resource/ui/mainmenuoverride.res", 854, 480);
        Assert.NotEmpty(outlinesOnMenu);
        Assert.Contains(outlinesOnMenu, o => o.ScreenId == "mode_selector");

        var outlinesOnMm = await HudRelatedScreensOverlayService.BuildRelatedOutlinesAsync(
            project, service, "resource/ui/matchmakingdashboard.res", 854, 480);
        Assert.NotEmpty(outlinesOnMm);
        Assert.Contains(outlinesOnMm, o => o.ScreenId == "main_menu" && o.ElementId == "RankPanel");
    }

    [Fact]
    public async Task RelatedScreensOverlay_InGameGroup_UsesRealHudLayoutCoordinates_AcrossAllFiveScreens()
    {
        var project = CreateProjectWithTemplateFiles(
            "scripts/hudlayout.res",
            "resource/ui/hudplayerhealth.res",
            "resource/ui/hudammoweapons.res",
            "resource/ui/hudplayerclass.res",
            "resource/ui/hudmediccharge.res",
            "resource/ui/targetid.res");
        var service = CreateScreenService(out _, out _);

        // Mover HudWeaponAmmo en hudlayout.res y guardar para verificar que los contornos cruzados reflejen la posición real
        var ammoDoc = (await service.LoadScreenAsync(project, HudScreenCatalog.FindById("ammo")!)).Value!;
        Assert.NotNull(ammoDoc.HudLayoutContainer);
        ammoDoc.HudLayoutContainer!.CanvasX = 640;
        ammoDoc.HudLayoutContainer.XPosRaw = "r214";
        ammoDoc.HudLayoutContainer.BoundsModifiedByUser = true;
        Assert.True((await service.SaveScreenAsync(ammoDoc)).IsSuccess);

        var healthRelated = HudRelatedScreensOverlayService.GetRelatedScreenDefinitions("resource/ui/hudplayerhealth.res");
        Assert.Equal(4, healthRelated.Count);
        Assert.Contains(healthRelated, r => r.RelativePath == "resource/ui/hudammoweapons.res");
        Assert.Contains(healthRelated, r => r.RelativePath == "resource/ui/hudplayerclass.res");
        Assert.Contains(healthRelated, r => r.RelativePath == "resource/ui/hudmediccharge.res");
        Assert.Contains(healthRelated, r => r.RelativePath == "resource/ui/targetid.res");

        var outlinesOnHealth = await HudRelatedScreensOverlayService.BuildRelatedOutlinesAsync(
            project, service, "resource/ui/hudplayerhealth.res", 854, 480);

        var ammoOutline = Assert.Single(outlinesOnHealth, o => o.ScreenId == "ammo");
        Assert.Equal(640.0, ammoOutline.X, 1);
        Assert.Contains(outlinesOnHealth, o => o.ScreenId == "medic_charge");
        Assert.Contains(outlinesOnHealth, o => o.ScreenId == "target_id");
        Assert.Contains(outlinesOnHealth, o => o.ScreenId == "player_class");
    }

    [Fact]
    public async Task RelatedScreensOverlay_InventoryGroup_IsBidirectionalAroundCharInfoPanel()
    {
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/charinfopanel.res",
            "resource/ui/charinfoloadoutsubpanel.res",
            "resource/ui/classloadoutpanel.res",
            "resource/ui/statsummary_embedded.res");
        var service = CreateScreenService(out _, out _);

        var charInfoRelated = HudRelatedScreensOverlayService.GetRelatedScreenDefinitions("resource/ui/charinfopanel.res");
        Assert.Equal(3, charInfoRelated.Count);
        Assert.Contains(charInfoRelated, r => r.Id == "inventory_menu");
        Assert.Contains(charInfoRelated, r => r.Id == "loadout");
        Assert.Contains(charInfoRelated, r => r.Id == "stats_menu");

        var loadoutRelated = HudRelatedScreensOverlayService.GetRelatedScreenDefinitions("resource/ui/classloadoutpanel.res");
        Assert.Single(loadoutRelated);
        Assert.Equal("charinfo_frame", loadoutRelated[0].Id);

        var outlinesOnLoadout = await HudRelatedScreensOverlayService.BuildRelatedOutlinesAsync(
            project, service, "resource/ui/classloadoutpanel.res", 854, 480);
        Assert.Contains(outlinesOnLoadout, o => o.ScreenId == "charinfo_frame" && o.Label == "Pestaña Equipamiento");
        Assert.Contains(outlinesOnLoadout, o => o.ScreenId == "charinfo_frame" && o.Label == "Atrás");

        var outlinesOnCharInfo = await HudRelatedScreensOverlayService.BuildRelatedOutlinesAsync(
            project, service, "resource/ui/charinfopanel.res", 854, 480);
        Assert.Contains(outlinesOnCharInfo, o => o.ScreenId == "inventory_menu");
        Assert.Contains(outlinesOnCharInfo, o => o.ScreenId == "loadout");
        Assert.Contains(outlinesOnCharInfo, o => o.ScreenId == "stats_menu");
    }

    [Fact]
    public async Task ClassSelection_MenuBackgroundAnd3DModel_HaveNaturalSpanishNames_DoNotBlockButtons_AndHideCleanly()
    {
        var project = CreateProjectWithTemplateFiles("resource/ui/classselection.res");
        var service = CreateScreenService(out var parser, out _);
        var spec = HudScreenCatalog.FindById("class_select")!;

        var doc = (await service.LoadScreenAsync(project, spec)).Value!;
        var menuBg = Assert.Single(doc.Elements, e => e.Id == "MenuBG");
        var playerModel = Assert.Single(doc.Elements, e => e.Id == "TFPlayerModel");
        var shadedBar = Assert.Single(doc.Elements, e => e.Id == "ShadedBar");
        var scout = Assert.Single(doc.Elements, e => e.Id == "scout");

        Assert.Equal("Fondo de selección de clase", menuBg.FriendlyName);
        Assert.Equal("Modelo 3D", playerModel.FriendlyName);
        Assert.Equal("Fondo de selección de clase", HudControlDisplayNames.GetFriendlyName("ClassMenuBG"));
        Assert.Equal("Modelo 3D", HudControlDisplayNames.GetFriendlyName("TFPlayerModel"));

        Assert.True(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(menuBg));
        Assert.True(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(playerModel));
        Assert.True(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(shadedBar));

        // Fondo y modelo 3D deben quedar detrás de los botones de clase en el lienzo
        Assert.True(HudPreviewVisibilityPolicy.ResolveCanvasZPos(menuBg, menuBg.ZPos) < scout.ZPos);
        Assert.True(HudPreviewVisibilityPolicy.ResolveCanvasZPos(playerModel, playerModel.ZPos) < scout.ZPos);
        Assert.True(HudPreviewVisibilityPolicy.ResolveCanvasZPos(shadedBar, shadedBar.ZPos) < scout.ZPos);

        // Ocultar fondo, modelo 3D y barra sombreada y guardar
        menuBg.Visible = false;
        menuBg.IsHiddenByUser = true;
        playerModel.Visible = false;
        playerModel.IsHiddenByUser = true;
        shadedBar.Visible = false;
        shadedBar.IsHiddenByUser = true;

        var saveResult = await service.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess);

        var savedVdf = parser.Parse(await File.ReadAllTextAsync(doc.FilePath));
        var root = savedVdf.FirstRootBlock!;

        foreach (var modelId in new[] { "MenuBG", "TFPlayerModel" })
        {
            var block = root.FindBlock(modelId)!;
            Assert.Equal("0", block.GetPropertyValue("visible"));
            Assert.Equal("0", block.GetPropertyValue("enabled"));
            Assert.Equal("0", block.GetPropertyValue("alpha"));
            Assert.Equal("1", block.GetPropertyValue("wide"));
            Assert.Equal("1", block.GetPropertyValue("tall"));
            Assert.Equal("9999", block.GetPropertyValue("xpos"));
            Assert.Equal("9999", block.GetPropertyValue("ypos"));
        }

        var savedShadedBar = root.FindBlock("ShadedBar")!;
        Assert.Equal("0", savedShadedBar.GetPropertyValue("visible"));
        Assert.Equal("0", savedShadedBar.GetPropertyValue("paintbackground"));

        // scout permanece activo
        Assert.Equal("1", root.FindBlock("scout")!.GetPropertyValue("visible"));
    }

    [Fact]
    public async Task DeletePolicy_DeletesAddedElementsAndChildren_HidesNatives_AndProtectsStructuralContainers()
    {
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/classselection.res",
            "resource/ui/mainmenuoverride.res");
        var service = CreateScreenService(out var parser, out _);

        // 1. Cargar classselection.res con un elemento personalizado añadido y un hijo añadido
        var classDoc = (await service.LoadScreenAsync(project, HudScreenCatalog.FindById("class_select")!)).Value!;
        var addedElement = new HudVisualElement
        {
            Id = "TF2Studio_EtiquetaCustom_1",
            FieldName = "TF2Studio_EtiquetaCustom_1",
            ControlName = "CExLabel",
            FriendlyName = "Texto personalizado",
            Kind = HudElementKind.Text,
            IsAddedByEditor = true,
            Visible = true
        };
        var addedVdf = new VdfBlockNode("TF2Studio_EtiquetaCustom_1");
        addedVdf.SetProperty("ControlName", "CExLabel");
        addedElement.SourceBlock = addedVdf;
        classDoc.Elements.Add(addedElement);
        classDoc.RootBlock!.AddBlock(addedVdf);

        var scout = Assert.Single(classDoc.Elements, e => e.Id == "scout");
        var scoutSub = Assert.Single(scout.NestedChildren, c => c.Id == "SubImage");

        var addedChild = new HudVisualElement
        {
            Id = "TF2Studio_AdornoHijo_1",
            FieldName = "TF2Studio_AdornoHijo_1",
            ControlName = "ImagePanel",
            FriendlyName = "Imagen personalizada",
            Kind = HudElementKind.Image,
            IsAddedByEditor = true,
            IsNestedChild = true,
            ParentContainerId = scout.Id,
            ParentContainerElement = scout,
            Visible = true
        };
        var addedChildVdf = new VdfBlockNode("TF2Studio_AdornoHijo_1");
        addedChild.SourceBlock = addedChildVdf;
        scout.NestedChildren.Add(addedChild);
        scout.SourceBlock!.AddBlock(addedChildVdf);

        // 1a. Suprimir sobre elemento añadido lo elimina del documento y VDF
        var delAdded = HudElementDeletePolicy.ExecuteDeleteOrHide(classDoc, addedElement);
        Assert.Equal(HudDeleteDisposition.RemoveAddedElement, delAdded.Disposition);
        Assert.True(delAdded.Modified);
        Assert.DoesNotContain(addedElement, classDoc.Elements);
        Assert.Null(classDoc.RootBlock.FindBlock("TF2Studio_EtiquetaCustom_1"));

        // 1b. Suprimir sobre hijo añadido lo elimina de NestedChildren y del VDF padre
        var delAddedChild = HudElementDeletePolicy.ExecuteDeleteOrHide(classDoc, addedChild);
        Assert.Equal(HudDeleteDisposition.RemoveAddedNestedChild, delAddedChild.Disposition);
        Assert.True(delAddedChild.Modified);
        Assert.DoesNotContain(addedChild, scout.NestedChildren);
        Assert.Null(scout.SourceBlock.FindBlock("TF2Studio_AdornoHijo_1"));

        // 1c. Suprimir sobre hijo nativo (SubImage) lo oculta (visible "0")
        var delNativeChild = HudElementDeletePolicy.ExecuteDeleteOrHide(classDoc, scoutSub);
        Assert.Equal(HudDeleteDisposition.HideNativeNestedChild, delNativeChild.Disposition);
        Assert.True(delNativeChild.Modified);
        Assert.False(scoutSub.Visible);
        Assert.True(scoutSub.IsHiddenByUser);

        // 1d. Suprimir sobre elemento nativo (TFPlayerModel) lo oculta limpiamente
        var playerModel = Assert.Single(classDoc.Elements, e => e.Id == "TFPlayerModel");
        var delNative = HudElementDeletePolicy.ExecuteDeleteOrHide(classDoc, playerModel);
        Assert.Equal(HudDeleteDisposition.HideNativeElement, delNative.Disposition);
        Assert.True(delNative.Modified);
        Assert.False(playerModel.Visible);
        Assert.True(playerModel.IsHiddenByUser);

        Assert.True((await service.SaveScreenAsync(classDoc)).IsSuccess);
        var reparsedClass = parser.Parse(await File.ReadAllTextAsync(classDoc.FilePath));
        Assert.Equal("0", reparsedClass.FirstRootBlock!.FindBlock("TFPlayerModel")!.GetPropertyValue("visible"));
        Assert.Equal("0", reparsedClass.FirstRootBlock.FindBlock("scout")!.FindBlock("SubImage")!.GetPropertyValue("visible"));

        // 2. Contenedor estructural protegido (e.g. root frame / Sheet / HudLayoutContainer): no debe eliminarse ni ocultarse y debe informar aviso
        var protectedContainer = new HudVisualElement
        {
            Id = "HudPlayerHealth",
            FriendlyName = "Contenedor Salud",
            IsParentContainer = true,
            IsHudLayoutContainer = true,
            Visible = true
        };
        var delProtected = HudElementDeletePolicy.ExecuteDeleteOrHide(classDoc, protectedContainer);
        Assert.Equal(HudDeleteDisposition.ProtectedContainer, delProtected.Disposition);
        Assert.False(delProtected.Modified);
        Assert.True(protectedContainer.Visible);
        Assert.NotEmpty(delProtected.StatusMessage);

        // 3. Verificar cableado en XAML / Behaviors (ContextMenu compartido en overlays de hijos y right-click en Thumb + Delete en Window)
        var repoRoot = Path.GetFullPath(Path.Combine(ResolveTemplateDirectory(), "..", ".."));
        var xaml = File.ReadAllText(Path.Combine(repoRoot, "TF2Studio.App", "Views", "HudWorkspaceView.xaml"));
        var deleteBehavior = File.ReadAllText(Path.Combine(repoRoot, "TF2Studio.App", "Behaviors", "DeleteKeyCommandBehavior.cs"));
        var hitboxBehavior = File.ReadAllText(Path.Combine(repoRoot, "TF2Studio.App", "Behaviors", "HitboxInteractionBehavior.cs"));

        Assert.Contains("x:Key=\"CanvasElementContextMenu\"", xaml);
        Assert.Contains("ContextMenu=\"{StaticResource CanvasElementContextMenu}\"", xaml);
        Assert.Contains("Window.GetWindow", deleteBehavior);
        Assert.Contains("PreviewMouseRightButtonDown", hitboxBehavior);
    }
}

