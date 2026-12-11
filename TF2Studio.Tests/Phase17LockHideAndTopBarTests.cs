using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase17LockHideAndTopBarTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase17LockHideAndTopBarTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase17Tests_{Guid.NewGuid():N}");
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

    [Theory]
    [InlineData("class_select", "resource/ui/classselection.res", "class")]
    [InlineData("store", "resource/ui/econ/store/v2/storepanel.res", "store_panel")]
    [InlineData("inventory", "resource/ui/econ/backpackpanel.res", "backpack_panel")]
    [InlineData("loadout", "resource/ui/classloadoutpanel.res", "class_loadout_panel")]
    [InlineData("mode_selector", "resource/ui/matchmakingdashboard.res", "MMDashboard")]
    public void RootScreenContainers_AreLockedAgainstMoveAndResize(string screenId, string relativePath, string containerId)
    {
        var path = ResolveTemplateFile(relativePath.Replace('/', Path.DirectorySeparatorChar));
        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var def = HudScreenCatalog.FindById(screenId) ?? new HudScreenDefinition(screenId, "Menú", screenId, relativePath);
        var doc = parser.ParseFile(def, path);

        var rootContainer = doc.Elements.Single(e => e.Id == containerId);
        Assert.True(rootContainer.IsRootScreenLocked);
    }

    [Fact]
    public void SubContainers_AreNotRootLocked_AndRemainMovable()
    {
        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());

        var healthDoc = parser.ParseFile(HudScreenCatalog.FindById("health")!, ResolveTemplateFile(Path.Combine("resource", "ui", "hudplayerhealth.res")));
        Assert.False(healthDoc.Elements.Single(e => e.Id == "HudPlayerHealth").IsRootScreenLocked);

        var scoreDoc = parser.ParseFile(HudScreenCatalog.FindById("scoreboard")!, ResolveTemplateFile(Path.Combine("resource", "ui", "scoreboard.res")));
        Assert.False(scoreDoc.Elements.Single(e => e.Id == "scores").IsRootScreenLocked);

        var dashDoc = parser.ParseFile(HudScreenCatalog.FindById("mode_selector")!, ResolveTemplateFile(Path.Combine("resource", "ui", "matchmakingdashboard.res")));
        var topBar = dashDoc.Elements.Single(e => e.Id == "TopBar");
        Assert.True(topBar.IsParentContainer);
        Assert.False(topBar.IsRootScreenLocked);
    }

    [Fact]
    public void UserHiddenNativeControl_WritesAggressiveHideInVdf_RestoresCleanly_AndSkipsAutoPreview()
    {
        var resPath = Path.Combine(_tempRoot, "mainmenuoverride.res");
        File.WriteAllText(resPath, """
            "Resource/UI/MainMenuOverride.res"
            {
                "TFCharacterImage"
                {
                    "ControlName" "ImagePanel"
                    "fieldName" "TFCharacterImage"
                    "xpos" "c-250"
                    "ypos" "80"
                    "wide" "220"
                    "tall" "340"
                    "visible" "1"
                    "enabled" "1"
                    "alpha" "255"
                }
                "AmmoInClip"
                {
                    "ControlName" "CExLabel"
                    "fieldName" "AmmoInClip"
                    "xpos" "4"
                    "ypos" "0"
                    "wide" "55"
                    "tall" "40"
                    "visible" "0"
                    "enabled" "1"
                }
            }
            """, Encoding.UTF8);

        var vdfParser = new VdfParser();
        var serializer = new VdfSerializer();
        var parser = new HudScreenParser(vdfParser, new VguiLayoutResolver());
        var def = HudScreenCatalog.FindById("main_menu")!;
        var doc = parser.ParseFile(def, resPath);

        var tfChar = doc.Elements.Single(e => e.Id == "TFCharacterImage");
        var stockHidden = doc.Elements.Single(e => e.Id == "AmmoInClip");

        // Ocultar control nativo por acción de usuario (manteniendo dimensiones originales en memoria)
        tfChar.Visible = false;
        tfChar.IsHiddenByUser = true;

        Assert.False(HudPreviewVisibilityPolicy.ShouldAutoPreview(doc.Elements, tfChar));
        Assert.True(HudPreviewVisibilityPolicy.ShouldAutoPreview(doc.Elements, stockHidden));

        parser.SyncElementToVdf(doc, tfChar);
        parser.SyncElementToVdf(doc, stockHidden);

        var savedVdf = serializer.Serialize(doc.VdfDocument);
        File.WriteAllText(resPath, savedVdf, Encoding.UTF8);

        var hiddenBlock = doc.VdfDocument.FirstRootBlock!.FindBlock("TFCharacterImage")!;
        Assert.Equal("0", hiddenBlock.GetPropertyValue("visible"));
        Assert.Equal("0", hiddenBlock.GetPropertyValue("enabled"));
        Assert.Equal("0", hiddenBlock.GetPropertyValue("alpha"));
        Assert.Equal("0", hiddenBlock.GetPropertyValue("wide"));
        Assert.Equal("0", hiddenBlock.GetPropertyValue("tall"));
        Assert.Equal("9999", hiddenBlock.GetPropertyValue("xpos"));

        // El control nativo intacto con visible "0" de fábrica conserva sus dimensiones reales
        var stockBlock = doc.VdfDocument.FirstRootBlock.FindBlock("AmmoInClip")!;
        Assert.Equal("55", stockBlock.GetPropertyValue("wide"));
        Assert.Equal("4", stockBlock.GetPropertyValue("xpos"));

        // Al recargar desde disco y volver a hacerlo visible, recupera las coordenadas originales
        var reloaded = parser.ParseFile(def, resPath);
        var reloadedChar = reloaded.Elements.Single(e => e.Id == "TFCharacterImage");
        Assert.False(reloadedChar.Visible);
        Assert.True(reloadedChar.IsHiddenByUser);
        Assert.Equal("c-250", reloadedChar.XPosRaw);
        Assert.Equal("220", reloadedChar.WideRaw);
        Assert.Equal("340", reloadedChar.TallRaw);

        reloadedChar.Visible = true;
        reloadedChar.IsHiddenByUser = false;
        parser.SyncElementToVdf(reloaded, reloadedChar);

        var restoredBlock = reloaded.VdfDocument.FirstRootBlock!.FindBlock("TFCharacterImage")!;
        Assert.Equal("1", restoredBlock.GetPropertyValue("visible"));
        Assert.Equal("1", restoredBlock.GetPropertyValue("enabled"));
        Assert.Equal("255", restoredBlock.GetPropertyValue("alpha"));
        Assert.Equal("c-250", restoredBlock.GetPropertyValue("xpos"));
        Assert.Equal("220", restoredBlock.GetPropertyValue("wide"));
        Assert.Equal("340", restoredBlock.GetPropertyValue("tall"));
        Assert.Null(restoredBlock.FindProperty("tf2studio_hidden"));
    }

    [Fact]
    public async Task MatchmakingDashboard_PromotesTopBarChildrenAsEditableElements_WithExactRsCsOrthoCoords()
    {
        var projectDir = Path.Combine(_tempRoot, "DashHud");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        Directory.CreateDirectory(uiDir);

        var destDashPath = Path.Combine(uiDir, "matchmakingdashboard.res");
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "matchmakingdashboard.res")), destDashPath);

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "DashHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "DashHud.tf2studio.json")
        };

        var def = HudScreenCatalog.FindById("mode_selector")!;
        var doc = (await hudService.LoadScreenAsync(project, def)).Value!;

        var dashboard = doc.Elements.Single(e => e.Id == "MMDashboard");
        var topBar = doc.Elements.Single(e => e.Id == "TopBar");
        Assert.True(dashboard.IsRootScreenLocked);
        Assert.True(topBar.IsParentContainer);
        Assert.False(topBar.IsRootScreenLocked);
        Assert.Empty(topBar.SubElements);

        var quitBtn = doc.Elements.Single(e => e.Id == "QuitButton");
        var findBtn = doc.Elements.Single(e => e.Id == "FindAGameButton");
        var resumeBtn = doc.Elements.Single(e => e.Id == "ResumeButton");
        var queue = doc.Elements.Single(e => e.Id == "QueueContainer");
        var party0 = doc.Elements.Single(e => e.Id == "PartySlot0");

        Assert.Equal("TopBar", quitBtn.ParentContainerId);
        Assert.Equal("TopBar", findBtn.ParentContainerId);
        Assert.Equal("TopBar", resumeBtn.ParentContainerId);
        Assert.Equal("TopBar", queue.ParentContainerId);
        Assert.Equal("TopBar", party0.ParentContainerId);

        // Validar resolución exacta de rs1 / rs1-31 / rs1-6 / o1 dentro de TopBar (854x35)
        Assert.Equal(824, quitBtn.CanvasX, precision: 1);
        Assert.Equal(30, quitBtn.CanvasWidth, precision: 1);
        Assert.Equal(854 - 115 - 31, findBtn.CanvasX, precision: 1);
        Assert.Equal(24, party0.CanvasWidth, precision: 1);
        Assert.Equal(24, party0.CanvasHeight, precision: 1);

        // Mover QuitButton y guardar: debe persistirse dentro del bloque TopBar
        quitBtn.XPosRaw = "650";
        quitBtn.CanvasX = 650;
        quitBtn.BoundsModifiedByUser = true;

        Assert.True((await hudService.SaveScreenAsync(doc)).IsSuccess);

        var reparsed = vdfParser.Parse(await File.ReadAllTextAsync(destDashPath));
        var topBarBlock = reparsed.FirstRootBlock!.FindBlock("TopBar")!;
        Assert.Equal("650", topBarBlock.FindBlock("QuitButton")!.GetPropertyValue("xpos"));
    }

    [Fact]
    public void MainMenuOverride_EventPromoAndCharacterImage_AreClickableAboveLockedRootAndUtilityOverlays()
    {
        var mainMenuPath = ResolveTemplateFile(Path.Combine("resource", "ui", "mainmenuoverride.res"));
        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var doc = parser.ParseFile(HudScreenCatalog.FindById("main_menu")!, mainMenuPath);

        var mainMenuRoot = doc.Elements.Single(e => e.Id == "MainMenuOverride");
        var eventPromo = doc.Elements.Single(e => e.Id == "EventPromo");
        var character = doc.Elements.Single(e => e.Id == "TFCharacterImage");
        var iconGen = doc.Elements.Single(e => e.Id == "icon_generator");
        var compPanel = doc.Elements.Single(e => e.Id == "CompetitiveAccessInfoPanel");
        var rankModel = doc.Elements.Single(e => e.Id == "RankModelPanel");

        Assert.True(mainMenuRoot.IsRootScreenLocked);
        Assert.False(eventPromo.IsRootScreenLocked);
        Assert.False(character.IsRootScreenLocked);

        var rootZ = HudPreviewVisibilityPolicy.ResolveCanvasZPos(mainMenuRoot, mainMenuRoot.ZPos);
        var promoZ = HudPreviewVisibilityPolicy.ResolveCanvasZPos(eventPromo, eventPromo.ZPos);
        var charZ = HudPreviewVisibilityPolicy.ResolveCanvasZPos(character, character.ZPos);
        var iconZ = HudPreviewVisibilityPolicy.ResolveCanvasZPos(iconGen, iconGen.ZPos);
        var compZ = HudPreviewVisibilityPolicy.ResolveCanvasZPos(compPanel, compPanel.ZPos);
        var rankZ = HudPreviewVisibilityPolicy.ResolveCanvasZPos(rankModel, rankModel.ZPos);

        // Tanto EventPromo (DESTACADO) como TFCharacterImage deben quedar por encima de MainMenuOverride y los overlays utilitarios
        Assert.True(promoZ > rootZ, $"EventPromo Z ({promoZ}) debe ser > MainMenuOverride Z ({rootZ})");
        Assert.True(charZ > rootZ, $"TFCharacterImage Z ({charZ}) debe ser > MainMenuOverride Z ({rootZ})");
        Assert.True(promoZ > iconZ, $"EventPromo Z ({promoZ}) debe ser > icon_generator Z ({iconZ})");
        Assert.True(charZ > iconZ, $"TFCharacterImage Z ({charZ}) debe ser > icon_generator Z ({iconZ})");
        Assert.True(promoZ > compZ, $"EventPromo Z ({promoZ}) debe ser > CompetitiveAccessInfoPanel Z ({compZ})");
        Assert.True(charZ > rankZ, $"TFCharacterImage Z ({charZ}) debe ser > RankModelPanel Z ({rankZ})");
    }

    [Theory]
    [InlineData("MainMenuOverride", "EditablePanel")]
    [InlineData("class", "CTFClassMenu")]
    [InlineData("store_panel", "CTFStorePanel")]
    [InlineData("backpack_panel", "CBackpackPanel")]
    [InlineData("class_loadout_panel", "CTFClassLoadoutPanel")]
    [InlineData("MMDashboard", "CMMDashboard")]
    [InlineData("ClientScoreBoard", "CTFClientScoreBoardDialog")]
    [InlineData("HudPlayerStatus", "EditablePanel")]
    public void LockedRootScreenContainers_AreExcludedFromEditorCanvas(string rootId, string controlName)
    {
        var resPath = Path.Combine(_tempRoot, $"{rootId}.res");
        File.WriteAllText(resPath, $$"""
            "Resource/UI/{{rootId}}.res"
            {
                "{{rootId}}"
                {
                    "ControlName" "{{controlName}}"
                    "fieldName" "{{rootId}}"
                    "xpos" "0"
                    "ypos" "0"
                    "wide" "f0"
                    "tall" "480"
                    "visible" "1"
                    "enabled" "1"
                }
            }
            """, Encoding.UTF8);

        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var def = new HudScreenDefinition(rootId, rootId, "Test", $"resource/ui/{rootId}.res");
        var doc = parser.ParseFile(def, resPath);

        var root = doc.Elements.Single(e => e.Id == rootId);
        Assert.True(root.IsRootScreenLocked);
        Assert.False(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(root));
    }

    [Fact]
    public async Task EditorCanvasFiltering_KeepsMovableSubContainers_AndPreservesLockedRootBlockOnSave()
    {
        var projectDir = Path.Combine(_tempRoot, "CanvasFilterHud");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        var scriptsDir = Path.Combine(projectDir, "scripts");
        Directory.CreateDirectory(uiDir);
        Directory.CreateDirectory(scriptsDir);

        File.Copy(ResolveTemplateFile(Path.Combine("scripts", "hudlayout.res")), Path.Combine(scriptsDir, "hudlayout.res"));
        var mainMenuPath = Path.Combine(uiDir, "mainmenuoverride.res");
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "mainmenuoverride.res")), mainMenuPath);
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "hudammoweapons.res")), Path.Combine(uiDir, "hudammoweapons.res"));
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "hudmediccharge.res")), Path.Combine(uiDir, "hudmediccharge.res"));
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "hudplayerhealth.res")), Path.Combine(uiDir, "hudplayerhealth.res"));
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "scoreboard.res")), Path.Combine(uiDir, "scoreboard.res"));
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "matchmakingdashboard.res")), Path.Combine(uiDir, "matchmakingdashboard.res"));

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "CanvasFilterHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "CanvasFilterHud.tf2studio.json")
        };

        var ammoDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("ammo")!)).Value!;
        Assert.NotNull(ammoDoc.HudLayoutContainer);
        Assert.Equal("HudWeaponAmmo", ammoDoc.HudLayoutContainer!.Id);
        Assert.True(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(ammoDoc.HudLayoutContainer));

        var medicDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("medic_charge")!)).Value!;
        Assert.NotNull(medicDoc.HudLayoutContainer);
        Assert.Equal("HudMedicCharge", medicDoc.HudLayoutContainer!.Id);
        Assert.True(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(medicDoc.HudLayoutContainer));

        var healthDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("health")!)).Value!;
        Assert.True(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(healthDoc.Elements.Single(e => e.Id == "HudPlayerHealth")));

        var scoreDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("scoreboard")!)).Value!;
        Assert.True(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(scoreDoc.Elements.Single(e => e.Id == "scores")));

        var dashDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("mode_selector")!)).Value!;
        Assert.False(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(dashDoc.Elements.Single(e => e.Id == "MMDashboard")));
        Assert.True(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(dashDoc.Elements.Single(e => e.Id == "TopBar")));

        var menuDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("main_menu")!)).Value!;
        var menuRoot = menuDoc.Elements.Single(e => e.Id == "MainMenuOverride");
        Assert.False(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(menuRoot));

        var visibleCanvasIds = menuDoc.Elements
            .Where(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas)
            .Select(e => e.Id)
            .ToList();
        Assert.DoesNotContain("MainMenuOverride", visibleCanvasIds);
        Assert.Contains("EventPromo", visibleCanvasIds);
        Assert.Contains("TFCharacterImage", visibleCanvasIds);

        // Editar otro control y guardar: el bloque VDF de MainMenuOverride debe conservarse intacto
        var eventPromo = menuDoc.Elements.Single(e => e.Id == "EventPromo");
        eventPromo.XPosRaw = "c150";
        eventPromo.CanvasX = 577;
        eventPromo.BoundsModifiedByUser = true;
        Assert.True((await hudService.SaveScreenAsync(menuDoc)).IsSuccess);

        var reparsed = vdfParser.Parse(await File.ReadAllTextAsync(mainMenuPath));
        var savedRootBlock = reparsed.FirstRootBlock!.FindBlock("MainMenuOverride")!;
        Assert.Equal("f0", savedRootBlock.GetPropertyValue("wide"));
        Assert.Equal("480", savedRootBlock.GetPropertyValue("tall"));
        Assert.Equal("1", savedRootBlock.GetPropertyValue("visible"));
        Assert.Equal("c150", reparsed.FirstRootBlock.FindBlock("EventPromo")!.GetPropertyValue("xpos"));
    }

    [Fact]
    public async Task HidingChildInsideHudPlayerHealthAndHudWeaponAmmo_DoesNotExpandContainerTo9999()
    {
        var projectDir = Path.Combine(_tempRoot, "HiddenChildContainerHud");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        var scriptsDir = Path.Combine(projectDir, "scripts");
        Directory.CreateDirectory(uiDir);
        Directory.CreateDirectory(scriptsDir);

        var layoutPath = Path.Combine(scriptsDir, "hudlayout.res");
        var healthPath = Path.Combine(uiDir, "hudplayerhealth.res");
        var ammoPath = Path.Combine(uiDir, "hudammoweapons.res");
        File.Copy(ResolveTemplateFile(Path.Combine("scripts", "hudlayout.res")), layoutPath);
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "hudplayerhealth.res")), healthPath);
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "hudammoweapons.res")), ammoPath);

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "HiddenChildContainerHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "HiddenChildContainerHud.tf2studio.json")
        };

        // 1. Ocultar un hijo en HudPlayerHealth y verificar que mantiene 250x120 en xpos 0 (sin expandirse a 9999/-9789)
        var healthDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("health")!)).Value!;
        var healthContainer = healthDoc.Elements.Single(e => e.Id == "HudPlayerHealth");
        var healthCrossBg = healthDoc.Elements.Single(e => e.Id == "PlayerStatusHealthImageBG");

        Assert.Equal(250, healthContainer.CanvasWidth, precision: 1);
        Assert.Equal(120, healthContainer.CanvasHeight, precision: 1);

        healthCrossBg.Visible = false;
        healthCrossBg.IsHiddenByUser = true;
        healthCrossBg.BoundsModifiedByUser = true;

        hudService.SyncContainerLayout(healthDoc);
        Assert.True((await hudService.SaveScreenAsync(healthDoc)).IsSuccess);

        Assert.Equal(0, healthContainer.CanvasX, precision: 1);
        Assert.Equal(250, healthContainer.CanvasWidth, precision: 1);
        Assert.Equal(120, healthContainer.CanvasHeight, precision: 1);

        var reparsedHealth = vdfParser.Parse(await File.ReadAllTextAsync(healthPath));
        var healthBlock = reparsedHealth.FirstRootBlock!.FindBlock("HudPlayerHealth")!;
        Assert.Equal("0", healthBlock.GetPropertyValue("xpos"));
        Assert.Equal("250", healthBlock.GetPropertyValue("wide"));
        Assert.Equal("120", healthBlock.GetPropertyValue("tall"));

        var hiddenBgBlock = reparsedHealth.FirstRootBlock.FindBlock("PlayerStatusHealthImageBG")!;
        Assert.Equal("1", hiddenBgBlock.GetPropertyValue("tf2studio_hidden"));
        Assert.Equal("9999", hiddenBgBlock.GetPropertyValue("xpos"));
        Assert.Equal("0", hiddenBgBlock.GetPropertyValue("wide"));
        Assert.Equal("0", hiddenBgBlock.GetPropertyValue("tall"));

        // 2. Ocultar un hijo en HudWeaponAmmo (94x45) y mover ligeramente el contenedor: nunca debe incluir el 9999 ni rebasar el hijo oculto
        var ammoDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("ammo")!)).Value!;
        var ammoContainer = ammoDoc.HudLayoutContainer!;
        var ammoNoClip = ammoDoc.Elements.Single(e => e.Id == "AmmoNoClip");
        var ammoInClip = ammoDoc.Elements.Single(e => e.Id == "AmmoInClip");

        Assert.Equal(94, ammoContainer.CanvasWidth, precision: 1);
        Assert.Equal(45, ammoContainer.CanvasHeight, precision: 1);

        ammoNoClip.Visible = false;
        ammoNoClip.IsHiddenByUser = true;
        ammoNoClip.BoundsModifiedByUser = true;

        hudService.SyncContainerLayout(ammoDoc);
        Assert.True((await hudService.SaveScreenAsync(ammoDoc)).IsSuccess);

        // El bounding box contempla *_minmode de los hijos activos (HudWeaponAmmoBG: 28+90=118 x 7+45=52), jamás el xpos 9999 del hijo oculto
        Assert.Equal(118, ammoContainer.CanvasWidth, precision: 1);
        Assert.Equal(52, ammoContainer.CanvasHeight, precision: 1);

        var reparsedLayout = vdfParser.Parse(await File.ReadAllTextAsync(layoutPath));
        var ammoBlock = reparsedLayout.FirstRootBlock!.FindBlock("HudWeaponAmmo")!;
        Assert.Equal("118", ammoBlock.GetPropertyValue("wide"));
        Assert.Equal("52", ammoBlock.GetPropertyValue("tall"));

        // Al mover otro hijo activo (AmmoInClip +5), el contenedor contempla *_minmode (max 118), jamás 9999, y AmmoNoClip sigue en 9999
        ammoInClip.CanvasX += 5;
        ammoInClip.XPosRaw = (double.Parse(ammoInClip.XPosRaw) + 5).ToString("0");
        ammoInClip.BoundsModifiedByUser = true;

        hudService.SyncContainerLayout(ammoDoc);
        Assert.True((await hudService.SaveScreenAsync(ammoDoc)).IsSuccess);
        Assert.True(ammoContainer.CanvasWidth < 200, $"HudWeaponAmmo se expandió indebidamente a {ammoContainer.CanvasWidth}");

        var reparsedAmmo = vdfParser.Parse(await File.ReadAllTextAsync(ammoPath));
        Assert.Equal("9999", reparsedAmmo.FirstRootBlock!.FindBlock("AmmoNoClip")!.GetPropertyValue("xpos"));
    }

    [Fact]
    public async Task CorruptedContainerWithHiddenChild_StopsPropagatingOversizedBoundsOnReloadAndSave()
    {
        var projectDir = Path.Combine(_tempRoot, "CorruptedHealthHud");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        Directory.CreateDirectory(uiDir);

        var healthPath = Path.Combine(uiDir, "hudplayerhealth.res");
        await File.WriteAllTextAsync(healthPath, """
            "Resource/UI/HudPlayerHealth.res"
            {
                "HudPlayerHealth"
                {
                    "ControlName" "EditablePanel"
                    "fieldName" "HudPlayerHealth"
                    "xpos" "-9789"
                    "ypos" "360"
                    "zpos" "2"
                    "wide" "10204"
                    "tall" "120"
                    "visible" "1"
                    "enabled" "1"
                }
                "PlayerStatusHealthImage"
                {
                    "ControlName" "ImagePanel"
                    "fieldName" "PlayerStatusHealthImage"
                    "xpos" "75"
                    "ypos" "35"
                    "zpos" "4"
                    "wide" "51"
                    "tall" "51"
                    "visible" "1"
                    "enabled" "1"
                }
                "PlayerStatusClassImage"
                {
                    "ControlName" "CTFImagePanel"
                    "fieldName" "PlayerStatusClassImage"
                    "xpos" "9999"
                    "ypos" "33"
                    "wide" "0"
                    "tall" "0"
                    "visible" "0"
                    "enabled" "0"
                    "alpha" "0"
                    "tf2studio_hidden" "1"
                    "tf2studio_restore_bounds" "73|33|55|55|1|255"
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
            Name = "CorruptedHealthHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "CorruptedHealthHud.tf2studio.json")
        };

        var doc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("health")!)).Value!;
        var container = doc.Elements.Single(e => e.Id == "HudPlayerHealth");
        var healthImg = doc.Elements.Single(e => e.Id == "PlayerStatusHealthImage");

        Assert.Equal(0, container.CanvasX, precision: 1);
        Assert.Equal(250, container.CanvasWidth, precision: 1);
        Assert.Equal(120, container.CanvasHeight, precision: 1);
        Assert.Equal(75, healthImg.CanvasX, precision: 1);

        Assert.True((await hudService.SaveScreenAsync(doc)).IsSuccess);

        var reparsed = vdfParser.Parse(await File.ReadAllTextAsync(healthPath));
        var savedContainer = reparsed.FirstRootBlock!.FindBlock("HudPlayerHealth")!;
        Assert.Equal("0", savedContainer.GetPropertyValue("xpos"));
        Assert.Equal("250", savedContainer.GetPropertyValue("wide"));
        Assert.Equal("120", savedContainer.GetPropertyValue("tall"));
    }

    [Fact]
    public async Task MovingTopBarChildAndPinnedControl_ClearsPinCornerAndPinToSiblingAnchors()
    {
        var projectDir = Path.Combine(_tempRoot, "TopBarMoveHud");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        Directory.CreateDirectory(uiDir);

        var dashPath = Path.Combine(uiDir, "matchmakingdashboard.res");
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "matchmakingdashboard.res")), dashPath, overwrite: true);

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "TopBarMoveHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "TopBarMoveHud.tf2studio.json")
        };

        var dashDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("mode_selector")!)).Value!;
        var findButton = dashDoc.Elements.Single(e => e.Id == "FindAGameButton");
        findButton.CanvasX = findButton.ParentOffsetX + 420;
        findButton.XPosRaw = "420";
        findButton.BoundsModifiedByUser = true;

        Assert.True((await hudService.SaveScreenAsync(dashDoc)).IsSuccess);

        var savedDash = vdfParser.Parse(await File.ReadAllTextAsync(dashPath));
        var topBarBlock = savedDash.FirstRootBlock!.FindBlock("TopBar")!;
        var savedFind = topBarBlock.FindBlock("FindAGameButton")!;
        var savedQuit = topBarBlock.FindBlock("QuitButton")!;

        Assert.Equal("420", savedFind.GetPropertyValue("xpos"));
        Assert.Equal("3", savedFind.GetPropertyValue("pinCorner"));
        Assert.Equal("0", savedFind.GetPropertyValue("autoResize"));
        Assert.Null(savedFind.FindProperty("pin_to_sibling"));
        Assert.Null(savedFind.FindProperty("pin_corner_to_sibling"));
        Assert.Null(savedFind.FindProperty("pin_to_sibling_corner"));
        Assert.Equal("2", topBarBlock.GetPropertyValue("pinCorner"));
        Assert.Equal("1", topBarBlock.GetPropertyValue("autoResize"));
        Assert.Equal("3", savedQuit.GetPropertyValue("pinCorner"));

        // También probar limpieza de pin_to_sibling / pin_to_sibling_corner / pin_corner_to_sibling al mover manualmente
        var pinnedResPath = Path.Combine(uiDir, "pinnedtest.res");
        await File.WriteAllTextAsync(pinnedResPath, """
            "Resource/UI/PinnedTest.res"
            {
                "AnchorBtn"
                {
                    "ControlName" "CExButton"
                    "fieldName" "AnchorBtn"
                    "xpos" "100"
                    "ypos" "100"
                    "wide" "80"
                    "tall" "24"
                    "visible" "1"
                }
                "FollowerBtn"
                {
                    "ControlName" "CExButton"
                    "fieldName" "FollowerBtn"
                    "xpos" "10"
                    "ypos" "0"
                    "wide" "80"
                    "tall" "24"
                    "visible" "1"
                    "pin_to_sibling" "AnchorBtn"
                    "pin_to_sibling_corner" "1"
                    "pin_corner_to_sibling" "0"
                }
            }
            """, Encoding.UTF8);

        var customDef = new HudScreenDefinition("pinned_test", "Menú", "Prueba", "resource/ui/pinnedtest.res");
        var pinnedDoc = (await hudService.LoadScreenAsync(project, customDef)).Value!;
        var follower = pinnedDoc.Elements.Single(e => e.Id == "FollowerBtn");
        follower.XPosRaw = "260";
        follower.YPosRaw = "180";
        follower.BoundsModifiedByUser = true;

        Assert.True((await hudService.SaveScreenAsync(pinnedDoc)).IsSuccess);

        var reparsedPinned = vdfParser.Parse(await File.ReadAllTextAsync(pinnedResPath));
        var savedFollower = reparsedPinned.FirstRootBlock!.FindBlock("FollowerBtn")!;
        Assert.Equal("260", savedFollower.GetPropertyValue("xpos"));
        Assert.Equal("180", savedFollower.GetPropertyValue("ypos"));
        Assert.Null(savedFollower.FindProperty("pin_to_sibling"));
        Assert.Null(savedFollower.FindProperty("pin_to_sibling_corner"));
        Assert.Null(savedFollower.FindProperty("pin_corner_to_sibling"));
    }

    [Fact]
    public async Task MovingTopBarChildBelowOriginalHeight_ExpandsTopBarAndDashboard_PreservesBackdropSizes_AndKeepsMouseInputEnabled()
    {
        var projectDir = Path.Combine(_tempRoot, "TopBarExpandHud");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        Directory.CreateDirectory(uiDir);

        var dashPath = Path.Combine(uiDir, "matchmakingdashboard.res");
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "matchmakingdashboard.res")), dashPath, overwrite: true);

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "TopBarExpandHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "TopBarExpandHud.tf2studio.json")
        };

        var dashDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("mode_selector")!)).Value!;
        var findButton = dashDoc.Elements.Single(e => e.Id == "FindAGameButton");

        // Mover FindAGameButton por debajo de y = 35 (y = 120, altura = 29 -> fondo = 149)
        findButton.CanvasY = 120;
        findButton.YPosRaw = "120";
        findButton.BoundsModifiedByUser = true;

        hudService.SyncContainerLayout(dashDoc);
        Assert.True((await hudService.SaveScreenAsync(dashDoc)).IsSuccess);

        var savedDash = vdfParser.Parse(await File.ReadAllTextAsync(dashPath));
        var root = savedDash.FirstRootBlock!;
        var mmBlock = root.FindBlock("MMDashboard")!;
        var topBarBlock = root.FindBlock("TopBar")!;

        Assert.Equal("149", topBarBlock.GetPropertyValue("tall"));
        Assert.Equal("f0", topBarBlock.GetPropertyValue("wide"));
        Assert.Equal("1", topBarBlock.GetPropertyValue("mouseinputenabled"));
        Assert.Equal("2", topBarBlock.GetPropertyValue("pinCorner"));
        Assert.Equal("1", topBarBlock.GetPropertyValue("autoResize"));

        Assert.Equal("149", mmBlock.GetPropertyValue("tall"));
        Assert.Equal("149", mmBlock.GetPropertyValue("expanded_height"));
        Assert.Equal("1", mmBlock.GetPropertyValue("mouseinputenabled"));

        // BGPanel, Gradient y OuterShadow conservan su altura original (~35 px) y no se estiran con TopBar
        Assert.Equal("29", topBarBlock.FindBlock("Gradient")!.GetPropertyValue("tall"));
        Assert.Equal("30", topBarBlock.FindBlock("BGPanel")!.GetPropertyValue("tall"));
        Assert.Equal("35", topBarBlock.FindBlock("OuterShadow")!.GetPropertyValue("tall"));
        Assert.Equal("0", topBarBlock.FindBlock("OuterShadow")!.GetPropertyValue("ypos"));

        // FindAGameButton mantiene su alto de 29 px, queda en ypos=120 sin pin_to_sibling y conserva pinCorner="3"/autoResize="0"
        var savedFind = topBarBlock.FindBlock("FindAGameButton")!;
        Assert.Equal("120", savedFind.GetPropertyValue("ypos"));
        Assert.Equal("29", savedFind.GetPropertyValue("tall"));
        Assert.Equal("1", savedFind.GetPropertyValue("mouseinputenabled"));
        Assert.Equal("3", savedFind.GetPropertyValue("pinCorner"));
        Assert.Equal("0", savedFind.GetPropertyValue("autoResize"));
        Assert.Null(savedFind.FindProperty("pin_to_sibling"));
        Assert.Null(savedFind.FindProperty("pin_corner_to_sibling"));
        Assert.Null(savedFind.FindProperty("pin_to_sibling_corner"));

        // Al recargar matchmakingdashboard.res, FindAGameButton conserva su posición exacta
        var reloadedDash = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("mode_selector")!)).Value!;
        var reloadedFind = reloadedDash.Elements.Single(e => e.Id == "FindAGameButton");
        Assert.Equal(120, reloadedFind.CanvasY, precision: 1);
        Assert.Equal(29, reloadedFind.CanvasHeight, precision: 1);

        // Anclajes horizontales en otros hijos de TopBar se conservan intactos
        Assert.Equal("cs-0.5", topBarBlock.FindBlock("QueueContainer")!.GetPropertyValue("xpos"));
        Assert.Equal("rs1", topBarBlock.FindBlock("QuitButton")!.GetPropertyValue("xpos"));

        // Al devolver el botón a y = 0, TopBar y MMDashboard regresan a tall = 35
        findButton.CanvasY = 0;
        findButton.YPosRaw = "0";
        findButton.BoundsModifiedByUser = true;
        hudService.SyncContainerLayout(dashDoc);
        Assert.True((await hudService.SaveScreenAsync(dashDoc)).IsSuccess);

        var shrunkDash = vdfParser.Parse(await File.ReadAllTextAsync(dashPath));
        Assert.Equal("35", shrunkDash.FirstRootBlock!.FindBlock("TopBar")!.GetPropertyValue("tall"));
        Assert.Equal("35", shrunkDash.FirstRootBlock!.FindBlock("MMDashboard")!.GetPropertyValue("tall"));
        Assert.Equal("35", shrunkDash.FirstRootBlock!.FindBlock("MMDashboard")!.GetPropertyValue("expanded_height"));
    }

    [Fact]
    public async Task DynamicTopBarControls_ArePositionLockedOnCanvas_WhileRemainingVisuallyEditable_AndQuitBgGradientStayFree()
    {
        var projectDir = Path.Combine(_tempRoot, "TopBarDynamicLockHud");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        Directory.CreateDirectory(uiDir);

        var dashPath = Path.Combine(uiDir, "matchmakingdashboard.res");
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "matchmakingdashboard.res")), dashPath, overwrite: true);

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "TopBarDynamicLockHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "TopBarDynamicLockHud.tf2studio.json")
        };

        var dashDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("mode_selector")!)).Value!;

        string[] unlockedDynamicIds =
        [
            "ResumeButton",
            "DisconnectButton",
            "QueueContainer",
            "PartySlot0",
            "PartySlot1",
            "PartySlot2",
            "PartySlot3",
            "PartySlot4",
            "PartySlot5"
        ];

        foreach (var id in unlockedDynamicIds)
        {
            var el = dashDoc.Elements.Single(e => e.Id == id);
            Assert.False(el.IsPositionLocked, $"Se esperaba '{id}' desbloqueado para mover y editar.");
            Assert.False(el.IsRootScreenLocked, $"'{id}' debe seguir seleccionable en el lienzo.");
            Assert.True(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(el));
            Assert.False(string.IsNullOrWhiteSpace(MatchmakingTopBarSync.GetSyncNotice(el)));
        }

        string[] freeIds = ["FindAGameButton", "QuitButton", "BGPanel", "Gradient", "TopBar"];
        foreach (var id in freeIds)
        {
            var el = dashDoc.Elements.Single(e => e.Id == id);
            Assert.False(el.IsPositionLocked, $"Se esperaba '{id}' libre para arrastrar.");
        }

        // Las propiedades visuales (color, fuente, texto, imagen y visibilidad) siguen 100% editables en FindAGameButton
        var findButton = dashDoc.Elements.Single(e => e.Id == "FindAGameButton");
        var originalXRaw = findButton.XPosRaw;
        var originalYRaw = findButton.YPosRaw;

        findButton.BgColorRaw = "34 197 94 255";
        findButton.BgColorModifiedByUser = true;
        findButton.FgColorRaw = "255 255 255 255";
        findButton.Font = "HudFontMediumBold";
        findButton.LabelText = "JUGAR";
        findButton.Image = "replay/thumbnails/custom_btn";
        findButton.ImageModifiedByUser = true;

        Assert.True((await hudService.SaveScreenAsync(dashDoc)).IsSuccess);

        var savedDash = vdfParser.Parse(await File.ReadAllTextAsync(dashPath));
        var savedFind = savedDash.FirstRootBlock!.FindBlock("TopBar")!.FindBlock("FindAGameButton")!;
        Assert.Equal("34 197 94 255", savedFind.GetPropertyValue("bgcolor_override"));
        Assert.Equal("255 255 255 255", savedFind.GetPropertyValue("fgcolor_override"));
        Assert.Equal("HudFontMediumBold", savedFind.GetPropertyValue("font"));
        Assert.Equal("JUGAR", savedFind.GetPropertyValue("labeltext"));
        Assert.Equal("replay/thumbnails/custom_btn", savedFind.GetPropertyValue("image"));
        Assert.Equal(originalXRaw, savedFind.GetPropertyValue("xpos"));
        Assert.Equal(originalYRaw, savedFind.GetPropertyValue("ypos"));

        // La visibilidad también sigue editable (ocultar y volver a mostrar)
        findButton.Visible = false;
        findButton.IsHiddenByUser = true;
        Assert.True((await hudService.SaveScreenAsync(dashDoc)).IsSuccess);
        var hiddenDash = vdfParser.Parse(await File.ReadAllTextAsync(dashPath));
        var hiddenFind = hiddenDash.FirstRootBlock!.FindBlock("TopBar")!.FindBlock("FindAGameButton")!;
        Assert.Equal("0", hiddenFind.GetPropertyValue("visible"));
        Assert.Equal("1", hiddenFind.GetPropertyValue("tf2studio_hidden"));
    }

    [Fact]
    public async Task MovingTopBarAndQuitButton_ExpandsDashboardSafely_AndPreviewsFindAndResumeFollowing()
    {
        var projectDir = Path.Combine(_tempRoot, "TopBarAndQuitPreviewHud");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        Directory.CreateDirectory(uiDir);

        var dashPath = Path.Combine(uiDir, "matchmakingdashboard.res");
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "matchmakingdashboard.res")), dashPath, overwrite: true);

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "TopBarAndQuitPreviewHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "TopBarAndQuitPreviewHud.tf2studio.json")
        };

        var dashDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("mode_selector")!)).Value!;
        var topBar = dashDoc.Elements.Single(e => e.Id == "TopBar");
        var quitBtn = dashDoc.Elements.Single(e => e.Id == "QuitButton");

        // Mover TopBar abajo (Y = 188) y QuitButton en X = 239 (incluso ocultando QuitButton, TF2 conserva su xpos)
        topBar.CanvasY = 188;
        topBar.YPosRaw = "188";
        topBar.BoundsModifiedByUser = true;

        quitBtn.CanvasX = 239;
        quitBtn.XPosRaw = "239";
        quitBtn.BoundsModifiedByUser = true;
        quitBtn.Visible = false;
        quitBtn.IsHiddenByUser = true;

        hudService.SyncContainerLayout(dashDoc);
        Assert.True((await hudService.SaveScreenAsync(dashDoc)).IsSuccess);

        var savedDash = vdfParser.Parse(await File.ReadAllTextAsync(dashPath));
        var root = savedDash.FirstRootBlock!;
        var mmBlock = root.FindBlock("MMDashboard")!;
        var topBarBlock = root.FindBlock("TopBar")!;
        var quitBlock = topBarBlock.FindBlock("QuitButton")!;

        Assert.Equal("0", topBarBlock.GetPropertyValue("ypos"));
        Assert.Equal("35", topBarBlock.GetPropertyValue("tall"));
        Assert.Equal("2", topBarBlock.GetPropertyValue("pinCorner"));
        Assert.Equal("1", topBarBlock.GetPropertyValue("autoResize"));
        Assert.Equal("1", topBarBlock.GetPropertyValue("mouseinputenabled"));
        Assert.Equal("188", mmBlock.GetPropertyValue("ypos"));
        Assert.Equal("35", mmBlock.GetPropertyValue("tall"));
        Assert.Equal("35", mmBlock.GetPropertyValue("expanded_height"));
        Assert.Equal("-1", mmBlock.GetPropertyValue("zpos"));
        Assert.Equal("0", mmBlock.GetPropertyValue("resize_time"));
        Assert.Equal("1", mmBlock.GetPropertyValue("mouseinputenabled"));
        Assert.Equal("239", quitBlock.GetPropertyValue("xpos"));
        Assert.Equal("0", quitBlock.GetPropertyValue("visible"));
        Assert.Equal("1", quitBlock.GetPropertyValue("tf2studio_hidden"));

        // Al recargar, TopBar, FindAGameButton y ResumeButton heredan MMDashboard (Y=188) y QuitButton (X=239)
        var reloadedDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("mode_selector")!)).Value!;
        var reloadedTopBar = reloadedDoc.Elements.Single(e => e.Id == "TopBar");
        var reloadedFind = reloadedDoc.Elements.Single(e => e.Id == "FindAGameButton");
        var reloadedResume = reloadedDoc.Elements.Single(e => e.Id == "ResumeButton");

        Assert.Equal(188, reloadedTopBar.CanvasY, precision: 1);
        Assert.Equal(124, reloadedFind.CanvasX, precision: 1);
        Assert.Equal(188, reloadedFind.CanvasY, precision: 1);
        Assert.Equal(34, reloadedResume.CanvasX, precision: 1);
        Assert.Equal(188, reloadedResume.CanvasY, precision: 1);
    }

    [Fact]
    public async Task MovingFindAGameButtonInPairedSync_MovesTopBarInY_MovesQuitButtonInX_ExpandsDashboard_AndUpdatesNotices()
    {
        var projectDir = Path.Combine(_tempRoot, "FindAGamePairedHud");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        Directory.CreateDirectory(uiDir);

        var dashPath = Path.Combine(uiDir, "matchmakingdashboard.res");
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "matchmakingdashboard.res")), dashPath, overwrite: true);

        var resolver = new VguiLayoutResolver();
        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, resolver));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "FindAGamePairedHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "FindAGamePairedHud.tf2studio.json")
        };

        var dashDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("mode_selector")!)).Value!;
        var topBar = dashDoc.Elements.Single(e => e.Id == "TopBar");
        var findButton = dashDoc.Elements.Single(e => e.Id == "FindAGameButton");
        var quitButton = dashDoc.Elements.Single(e => e.Id == "QuitButton");
        var resumeButton = dashDoc.Elements.Single(e => e.Id == "ResumeButton");

        // Simular que FindAGameButton estaba oculto antes: al moverlo sincronizado debe permanecer visible
        findButton.Visible = false;
        findButton.IsHiddenByUser = true;

        var synced = MatchmakingTopBarSync.ApplyFindAGamePairBounds(dashDoc, resolver, targetX: 139, targetY: 188);
        Assert.True(synced);
        hudService.SyncContainerLayout(dashDoc);
        Assert.True((await hudService.SaveScreenAsync(dashDoc)).IsSuccess);

        Assert.True(findButton.Visible);
        Assert.False(findButton.IsHiddenByUser);
        Assert.Equal(139, findButton.CanvasX, precision: 1);
        Assert.Equal(188, findButton.CanvasY, precision: 1);
        Assert.Equal("0", findButton.YPosRaw);

        Assert.Equal(188, topBar.CanvasY, precision: 1);
        Assert.Equal(254, quitButton.CanvasX, precision: 1);
        Assert.Equal(188, quitButton.CanvasY, precision: 1);
        Assert.Equal(49, resumeButton.CanvasX, precision: 1);
        Assert.Equal(188, resumeButton.CanvasY, precision: 1);

        var savedDash = vdfParser.Parse(await File.ReadAllTextAsync(dashPath));
        var root = savedDash.FirstRootBlock!;
        var mmBlock = root.FindBlock("MMDashboard")!;
        var topBarBlock = root.FindBlock("TopBar")!;
        var savedFind = topBarBlock.FindBlock("FindAGameButton")!;
        var savedQuit = topBarBlock.FindBlock("QuitButton")!;

        Assert.Equal("0", topBarBlock.GetPropertyValue("ypos"));
        Assert.Equal("35", topBarBlock.GetPropertyValue("tall"));
        Assert.Equal("1", topBarBlock.GetPropertyValue("mouseinputenabled"));
        Assert.Equal("2", topBarBlock.GetPropertyValue("pinCorner"));
        Assert.Equal("1", topBarBlock.GetPropertyValue("autoResize"));
        Assert.Equal("188", mmBlock.GetPropertyValue("ypos"));
        Assert.Equal("35", mmBlock.GetPropertyValue("tall"));
        Assert.Equal("35", mmBlock.GetPropertyValue("expanded_height"));
        Assert.Equal("-1", mmBlock.GetPropertyValue("zpos"));
        Assert.Equal("0", mmBlock.GetPropertyValue("resize_time"));
        Assert.Equal("1", mmBlock.GetPropertyValue("mouseinputenabled"));
        Assert.Equal("0", savedFind.GetPropertyValue("ypos"));
        Assert.Equal("1", savedFind.GetPropertyValue("visible"));
        Assert.Equal("1", savedFind.GetPropertyValue("mouseinputenabled"));
        Assert.Equal("254", savedQuit.GetPropertyValue("xpos"));

        // Al recargar el archivo guardado (esquema jullxhud), FindAGameButton sigue en (139, 188) y clicable
        var reloadedPairedDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("mode_selector")!)).Value!;
        var reloadedPairedFind = reloadedPairedDoc.Elements.Single(e => e.Id == "FindAGameButton");
        Assert.Equal(139, reloadedPairedFind.CanvasX, precision: 1);
        Assert.Equal(188, reloadedPairedFind.CanvasY, precision: 1);

        // Avisos en español claro sin jerga de C++
        var findNotice = MatchmakingTopBarSync.GetSyncNotice(findButton);
        Assert.Contains("Buscar partida", findNotice);
        Assert.Contains("Salir", findNotice);
        Assert.Contains("sincronizados", findNotice);

        var lockedNotice = MatchmakingTopBarSync.GetLockedNotice(resumeButton);
        Assert.Contains("Barra superior (TopBar)", lockedNotice);
        Assert.Contains("Salir (QuitButton)", lockedNotice);
        Assert.DoesNotContain("PerformLayout", lockedNotice, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("C++", lockedNotice, StringComparison.OrdinalIgnoreCase);
    }
}

