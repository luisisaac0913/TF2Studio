using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Localization;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase46MainMenuSimAndCleanCanvasTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase46MainMenuSimAndCleanCanvasTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase46Tests_{Guid.NewGuid():N}");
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
            "\"HudPhase46\"\r\n{\r\n\t\"ui_version\"\t\"3\"\r\n}\r\n");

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
            Name = "HudPhase46",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "HudPhase46.tf2studio.json"),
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
    public async Task CleanCanvasPolicy_HidesContextualPopupsAndNoGC_WhileAutoPreviewingRankPanel()
    {
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/mainmenuoverride.res",
            "resource/ui/pvprankpanel.res");
        var service = CreateScreenService(out _, out _);
        var spec = HudScreenCatalog.FindById("main_menu")!;

        var doc = (await service.LoadScreenAsync(project, spec)).Value!;
        var elements = doc.Elements;

        var motd = Assert.Single(elements, e => e.Id == "MOTD_Panel");
        var notifications = Assert.Single(elements, e => e.Id == "Notifications_Panel");
        var safeMode = Assert.Single(elements, e => e.Id == "SafeMode");
        var rankPanel = Assert.Single(elements, e => e.Id == "RankPanel");
        var noGcMessage = Assert.Single(elements, e => e.Id == "NoGCMessage");
        var noGcImage = Assert.Single(elements, e => e.Id == "NoGCImage");
        var cycleButton = Assert.Single(elements, e => e.Id == "CycleRankTypeButton");

        // Popups contextuales y elementos con visible "0" ocultos por defecto cuando Mostrar ocultos = false
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(motd, showStockHiddenElements: false, showUserHiddenElements: false));
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowContextualOverlay(motd, showContextualOverlays: false, isSelected: false));
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowContextualOverlay(notifications, showContextualOverlays: false, isSelected: false));
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowContextualOverlay(safeMode, showContextualOverlays: false, isSelected: false));

        // Al activar Mostrar ocultos / seleccionar manualmente, sí se muestran
        Assert.True(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(motd, showStockHiddenElements: true, showUserHiddenElements: false));
        Assert.True(HudPreviewVisibilityPolicy.ShouldShowContextualOverlay(motd, showContextualOverlays: false, isSelected: true));

        // RankPanel tiene auto-preview limpio mientras NoGCMessage/NoGCImage/CycleRankTypeButton raíz quedan suprimidos
        Assert.True(HudPreviewVisibilityPolicy.ShouldAutoPreview(elements, rankPanel));
        Assert.True(HudPreviewVisibilityPolicy.ShouldSuppressOverlapPreview(elements, noGcMessage));
        Assert.True(HudPreviewVisibilityPolicy.ShouldSuppressOverlapPreview(elements, noGcImage));
        Assert.True(HudPreviewVisibilityPolicy.ShouldSuppressOverlapPreview(elements, cycleButton));

        // Si el usuario oculta RankPanel explícitamente, vuelve el comportamiento normal
        rankPanel.IsHiddenByUser = true;
        Assert.False(HudPreviewVisibilityPolicy.ShouldAutoPreview(elements, rankPanel));
        Assert.False(HudPreviewVisibilityPolicy.ShouldSuppressOverlapPreview(elements, noGcMessage));
    }

    [Fact]
    public async Task RankPanel_PopulatesSpanishSimulationFromPvpRankPanel_AndPersistsEditsLosslessly()
    {
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/mainmenuoverride.res",
            "resource/ui/pvprankpanel.res");
        var service = CreateScreenService(out var parser, out _);
        var spec = HudScreenCatalog.FindById("main_menu")!;

        var doc = (await service.LoadScreenAsync(project, spec)).Value!;
        Assert.NotNull(doc.PvpRankDocument);
        Assert.NotNull(doc.PvpRankFilePath);

        var rankPanel = Assert.Single(doc.Elements, e => e.Id == "RankPanel");
        Assert.Equal("Panel de rango", HudControlDisplayNames.GetFriendlyName("RankPanel"));
        Assert.Equal("Panel de rango", rankPanel.FriendlyName);

        var childNamesById = rankPanel.NestedChildren.ToDictionary(c => c.Id, c => c.FriendlyName, StringComparer.OrdinalIgnoreCase);
        Assert.Equal("Medalla", childNamesById["MedalButton"]);
        Assert.Equal("Nombre de usuario", childNamesById["NameLabel"]);
        Assert.Equal("Casual / Competitivo", childNamesById["DescLine1"]);
        Assert.Equal("Nivel y rango", childNamesById["DescLine2"]);
        Assert.Equal("Barra de experiencia", childNamesById["ProgressBarsContainer"]);
        Assert.Equal("Experiencia actual", childNamesById["CurrentXPLabel"]);
        Assert.Equal("Experiencia siguiente nivel", childNamesById["NextLevelXPLabel"]);
        Assert.Equal("Botón de perfil/ajustes", childNamesById["CycleRankTypeButton"]);

        // Verifica que todos los hijos tengan nombre natural sin identificadores técnicos
        foreach (var child in rankPanel.NestedChildren)
        {
            Assert.False(HudControlDisplayNames.IsLikelyRawTechnicalIdentifier(child.FriendlyName));
        }

        // Editar NameLabel (de pvprankpanel.res) y CycleRankTypeButton (de mainmenuoverride.res)
        var nameLabel = rankPanel.NestedChildren.First(c => c.Id == "NameLabel");
        nameLabel.CanvasX += 25; // 65 -> 90 dentro de BGPanel
        nameLabel.CanvasY += 5;  // 5 -> 10 dentro de BGPanel
        nameLabel.XPosRaw = "90";
        nameLabel.YPosRaw = "10";
        nameLabel.BoundsModifiedByUser = true;
        nameLabel.FgColorRaw = "255 215 0 255";
        nameLabel.SpecialTextOrFontModifiedByUser = true;

        var cycleChild = rankPanel.NestedChildren.First(c => c.Id == "CycleRankTypeButton");
        cycleChild.CanvasX -= 12;
        cycleChild.BoundsModifiedByUser = true;

        var saveResult = await service.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess);

        // Verificar que pvprankpanel.res guardó NameLabel
        var savedPvpVdf = parser.Parse(await File.ReadAllTextAsync(doc.PvpRankFilePath!));
        var savedNameLabel = savedPvpVdf.FirstRootBlock!.FindBlock("BGPanel")?.FindBlock("NameLabel");
        Assert.NotNull(savedNameLabel);
        Assert.Equal("90", savedNameLabel!.GetPropertyValue("xpos"));
        Assert.Equal("10", savedNameLabel.GetPropertyValue("ypos"));
        Assert.Equal("255 215 0 255", savedNameLabel.GetPropertyValue("fgcolor_override") ?? savedNameLabel.GetPropertyValue("fgcolor"));

        // Verificar que mainmenuoverride.res guardó CycleRankTypeButton SIN inyectar hijos de pvprankpanel.res en RankPanel
        var savedMainVdf = parser.Parse(await File.ReadAllTextAsync(doc.FilePath));
        var savedMainMenu = savedMainVdf.FirstRootBlock!;
        var savedRankPanel = savedMainMenu.FindBlock("RankPanel");
        Assert.NotNull(savedRankPanel);
        Assert.Null(savedRankPanel!.FindBlock("NameLabel"));
        Assert.Null(savedRankPanel.FindBlock("XPBar"));
        var savedCycle = savedMainMenu.FindBlock("CycleRankTypeButton");
        Assert.NotNull(savedCycle);
        Assert.NotEqual("cs-0.5-44", savedCycle!.GetPropertyValue("xpos"));
    }

    [Fact]
    public async Task EventPromoAndFriendsContainer_AreSimplifiedToThreeClearPiecesEach_AndSaveLosslessly()
    {
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/mainmenuoverride.res",
            "resource/ui/pvprankpanel.res");
        var service = CreateScreenService(out var parser, out _);
        var spec = HudScreenCatalog.FindById("main_menu")!;

        var doc = (await service.LoadScreenAsync(project, spec)).Value!;

        // 1. Destacado: padre + Título + Artículo (3 piezas interactivas claras)
        var eventPromo = Assert.Single(doc.Elements, e => e.Id == "EventPromo");
        Assert.Equal("Destacado", eventPromo.FriendlyName);
        Assert.Equal(2, eventPromo.NestedChildren.Count);
        Assert.Contains(eventPromo.NestedChildren, c => c.Id == "TitleLabel" && c.FriendlyName == "Título");
        Assert.Contains(eventPromo.NestedChildren, c => c.Id == "CyclingAd" && c.FriendlyName == "Artículo");

        // Editar borde de Destacado y posición de Artículo debe sincronizarse a EventPromo -> Background
        eventPromo.BorderName = "TFFatLineBorderBlueBG";
        eventPromo.BorderModifiedByUser = true;
        var cyclingAd = eventPromo.NestedChildren.First(c => c.Id == "CyclingAd");
        cyclingAd.YPosRaw = "26";
        cyclingAd.BoundsModifiedByUser = true;

        // 2. Amigos: padre + Título + Lista de amigos (3 piezas interactivas claras, sin ScrollBar/InnerShadow/BelowDarken)
        var friends = Assert.Single(doc.Elements, e => e.Id == "FriendsContainer");
        Assert.Equal("Amigos", friends.FriendlyName);
        Assert.Equal(2, friends.NestedChildren.Count);
        Assert.Contains(friends.NestedChildren, c => c.Id == "TitleLabel" && c.FriendlyName == "Título");
        var friendsList = Assert.Single(friends.NestedChildren, c => c.Id == "SteamFriendsList");
        Assert.Equal("Lista de amigos", friendsList.FriendlyName);
        Assert.DoesNotContain(friends.NestedChildren, c =>
            c.Id is "InnerShadow" or "BelowDarken" or "ScrollBar" or "UpButton" or "DownButton");
        Assert.NotEmpty(friends.SubElements);
        Assert.Contains(friends.SubElements, s => s.Id == "SteamFriendsList");

        var saveResult = await service.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess);

        var savedMainVdf = parser.Parse(await File.ReadAllTextAsync(doc.FilePath));
        var savedMainMenu = savedMainVdf.FirstRootBlock!;
        var savedEventBg = savedMainMenu.FindBlock("EventPromo")?.FindBlock("Background");
        Assert.NotNull(savedEventBg);
        Assert.Equal("TFFatLineBorderBlueBG", savedEventBg!.GetPropertyValue("border"));
        Assert.Equal("26", savedEventBg.FindBlock("CyclingAd")!.GetPropertyValue("ypos"));

        // Confirmar que controles internos visuales como BelowDarken/InnerShadow siguen intactos de forma lossless en VDF
        var savedFriends = savedMainMenu.FindBlock("FriendsContainer");
        Assert.NotNull(savedFriends?.FindBlock("SteamFriendsList"));
        Assert.NotNull(savedFriends?.FindBlock("InnerShadow"));
    }

    [Fact]
    public async Task MenuVisualBackdrops_HaveLowerZOrder_AndAreIdentifiedAsNonForeground()
    {
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/mainmenuoverride.res",
            "resource/ui/pvprankpanel.res");
        var service = CreateScreenService(out _, out _);
        var spec = HudScreenCatalog.FindById("main_menu")!;

        var doc = (await service.LoadScreenAsync(project, spec)).Value!;

        var character = Assert.Single(doc.Elements, e => e.Id == "TFCharacterImage");
        var background = Assert.Single(doc.Elements, e => e.Id == "Background");
        var footer = Assert.Single(doc.Elements, e => e.Id == "BackgroundFooter");
        var rankBorder = Assert.Single(doc.Elements, e => e.Id == "RankBorder");

        Assert.True(HudPreviewVisibilityPolicy.IsMenuVisualBackdrop(character));
        Assert.True(HudPreviewVisibilityPolicy.IsMenuVisualBackdrop(background));
        Assert.True(HudPreviewVisibilityPolicy.IsMenuVisualBackdrop(footer));
        Assert.True(HudPreviewVisibilityPolicy.IsMenuVisualBackdrop(rankBorder));

        var characterZ = HudPreviewVisibilityPolicy.ResolveCanvasZPos(character, character.ZPos);
        var rankPanel = Assert.Single(doc.Elements, e => e.Id == "RankPanel");
        var eventPromo = Assert.Single(doc.Elements, e => e.Id == "EventPromo");
        var friends = Assert.Single(doc.Elements, e => e.Id == "FriendsContainer");

        Assert.True(characterZ <= -10);
        Assert.True(characterZ < HudPreviewVisibilityPolicy.ResolveCanvasZPos(rankPanel, rankPanel.ZPos));
        Assert.True(characterZ < HudPreviewVisibilityPolicy.ResolveCanvasZPos(eventPromo, eventPromo.ZPos));
        Assert.True(characterZ < HudPreviewVisibilityPolicy.ResolveCanvasZPos(friends, friends.ZPos));

        // Comprobar traducciones fallback de los títulos y simulación de rango sin %variables% residuales
        var localization = new Tf2LocalizationService();
        Assert.Equal("DESTACADO", localization.ResolveText("#MMenu_Update"));
        Assert.Equal("AMIGOS", localization.ResolveText("#TF_Competitive_Friends"));
        Assert.Equal("ISSAC", localization.ResolveText("%name%"));
        Assert.Equal("CASUAL", localization.ResolveText("%desc1%"));
        Assert.Equal("NIVEL: 132 RANGO: 3", localization.ResolveText("%desc2%"));
        Assert.Equal("124889 exp", localization.ResolveText("%current_xp%"));
        Assert.Equal("126500 exp", localization.ResolveText("%next_level_xp%"));
    }

    [Fact]
    public async Task RankPanel_MovingParentSyncsAllEightPvpRankChildrenInLockstep_WithZeroOverlap()
    {
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/mainmenuoverride.res",
            "resource/ui/pvprankpanel.res");
        var service = CreateScreenService(out var parser, out _);
        var spec = HudScreenCatalog.FindById("main_menu")!;

        var doc = (await service.LoadScreenAsync(project, spec)).Value!;
        var rankPanel = Assert.Single(doc.Elements, e => e.Id == "RankPanel");
        Assert.Equal(8, rankPanel.NestedChildren.Count);

        // 1. Verificar que los 8 subelementos no se traslapan entre sí dentro de RankPanel
        var children = rankPanel.NestedChildren;
        for (var i = 0; i < children.Count; i++)
        {
            for (var j = i + 1; j < children.Count; j++)
            {
                var a = children[i];
                var b = children[j];
                var overlapsX = a.CanvasX < b.CanvasX + b.CanvasWidth - 0.5 && b.CanvasX < a.CanvasX + a.CanvasWidth - 0.5;
                var overlapsY = a.CanvasY < b.CanvasY + b.CanvasHeight - 0.5 && b.CanvasY < a.CanvasY + a.CanvasHeight - 0.5;
                Assert.False(overlapsX && overlapsY, $"Se traslapan '{a.Id}' y '{b.Id}' dentro de RankPanel.");
            }
        }

        // Registrar desplazamientos relativos iniciales respecto a RankPanel
        var startX = rankPanel.CanvasX;
        var startY = rankPanel.CanvasY;
        var initialRelativePositions = children.ToDictionary(
            c => c.Id,
            c => (Dx: c.CanvasX - startX, Dy: c.CanvasY - startY));

        // 2. Mover RankPanel (+95, +45) y sincronizar hijos en bloque
        const double deltaX = 95.0;
        const double deltaY = 45.0;
        var movedX = startX + deltaX;
        var movedY = startY + deltaY;
        rankPanel.CanvasX = movedX;
        rankPanel.CanvasY = movedY;
        rankPanel.BoundsModifiedByUser = true;

        HudScreenParser.SyncNestedChildrenToParentBounds(
            rankPanel,
            movedX,
            movedY,
            rankPanel.CanvasWidth,
            rankPanel.CanvasHeight);

        foreach (var child in rankPanel.NestedChildren)
        {
            var rel = initialRelativePositions[child.Id];
            Assert.Equal(Math.Round(movedX + rel.Dx, 1), child.CanvasX, 1);
            Assert.Equal(Math.Round(movedY + rel.Dy, 1), child.CanvasY, 1);
            Assert.Equal(Math.Round(movedX, 1), child.ParentOffsetX, 1);
            Assert.Equal(Math.Round(movedY, 1), child.ParentOffsetY, 1);
        }

        var rootCycle = Assert.Single(doc.Elements, e => e.Id == "CycleRankTypeButton");
        var nestedCycle = Assert.Single(rankPanel.NestedChildren, c => c.Id == "CycleRankTypeButton");
        rootCycle.CanvasX = nestedCycle.CanvasX;
        rootCycle.CanvasY = nestedCycle.CanvasY;
        rootCycle.BoundsModifiedByUser = true;
        nestedCycle.BoundsModifiedByUser = true;

        var saveResult = await service.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess);

        var savedMainVdf = parser.Parse(await File.ReadAllTextAsync(doc.FilePath));
        var savedCycle = savedMainVdf.FirstRootBlock!.FindBlock("CycleRankTypeButton");
        Assert.NotNull(savedCycle);
        Assert.NotEqual("cs-0.5-44", savedCycle!.GetPropertyValue("xpos"));
        Assert.NotEqual("cs-0.5-134", savedCycle.GetPropertyValue("ypos"));
    }

    [Fact]
    public async Task SelectingNestedOrPvpRankChild_FromInspectorList_RetainsActiveSelectionWithoutNullCoercion()
    {
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/mainmenuoverride.res",
            "resource/ui/pvprankpanel.res");
        var service = CreateScreenService(out _, out _);
        var spec = HudScreenCatalog.FindById("main_menu")!;

        var doc = (await service.LoadScreenAsync(project, spec)).Value!;
        var rankPanel = Assert.Single(doc.Elements, e => e.Id == "RankPanel");
        var eventPromo = Assert.Single(doc.Elements, e => e.Id == "EventPromo");

        var pvpChild = Assert.Single(rankPanel.NestedChildren, c => c.Id == "NameLabel");
        var nextPvpChild = Assert.Single(rankPanel.NestedChildren, c => c.Id == "CurrentXPLabel");
        var normalNestedChild = Assert.Single(eventPromo.NestedChildren, c => c.Id == "CyclingAd");

        Assert.True(pvpChild.IsNestedChild);
        Assert.Same(rankPanel, pvpChild.ParentContainerElement);
        Assert.True(normalNestedChild.IsNestedChild);
        Assert.Same(eventPromo, normalNestedChild.ParentContainerElement);

        // Simular que el usuario hace clic en un hijo dentro de "Elementos internos (hijos)"
        // mientras el ListBox "Capas" reconstruye items (LayerItems.Clear()) o intenta coaccionar null
        HudVisualElement? activeSelection = pvpChild;
        activeSelection = HudPreviewVisibilityPolicy.ResolveLayerSelectionUpdate(activeSelection, null, isRefreshingList: true);
        Assert.Same(pvpChild, activeSelection);

        activeSelection = HudPreviewVisibilityPolicy.ResolveLayerSelectionUpdate(activeSelection, null, isRefreshingList: false);
        Assert.Same(pvpChild, activeSelection);

        activeSelection = HudPreviewVisibilityPolicy.ResolveLayerSelectionUpdate(activeSelection, rankPanel, isRefreshingList: true);
        Assert.Same(pvpChild, activeSelection);

        // Al cambiar explícitamente a otro hijo o a un hijo normal, sí se actualiza sin perder selección
        activeSelection = HudPreviewVisibilityPolicy.ResolveLayerSelectionUpdate(activeSelection, nextPvpChild, isRefreshingList: false);
        Assert.Same(nextPvpChild, activeSelection);

        activeSelection = HudPreviewVisibilityPolicy.ResolveLayerSelectionUpdate(activeSelection, normalNestedChild, isRefreshingList: false);
        Assert.Same(normalNestedChild, activeSelection);

        // Verificar que la vista de Capas usa el binding protegido SelectedLayerItem
        var repoRoot = Path.GetFullPath(Path.Combine(ResolveTemplateDirectory(), "..", ".."));
        var xaml = File.ReadAllText(Path.Combine(repoRoot, "TF2Studio.App", "Views", "HudWorkspaceView.xaml"));
        var vm = File.ReadAllText(Path.Combine(repoRoot, "TF2Studio.App", "ViewModels", "HudWorkspaceViewModel.cs"));
        Assert.Contains("SelectedItem=\"{Binding SelectedLayerItem, Mode=TwoWay}\"", xaml);
        Assert.Contains("ResolveLayerSelectionUpdate", vm);
    }

    [Fact]
    public async Task RankPanel_AndChildren_RoundTripSaveAndReload_PreservesExactBoundsWithoutDriftOrClipping()
    {
        var project = CreateProjectWithTemplateFiles(
            "resource/ui/mainmenuoverride.res",
            "resource/ui/pvprankpanel.res");
        var service = CreateScreenService(out var parser, out _);
        var spec = HudScreenCatalog.FindById("main_menu")!;

        // 1. Cargar, mover RankPanel (+110, +76) y mover MedalButton + NameLabel
        var doc1 = (await service.LoadScreenAsync(project, spec)).Value!;
        var rank1 = Assert.Single(doc1.Elements, e => e.Id == "RankPanel");
        var targetRankX = rank1.CanvasX + 110;
        var targetRankY = rank1.CanvasY + 76;
        rank1.CanvasX = targetRankX;
        rank1.CanvasY = targetRankY;
        rank1.XPosRaw = "c-240";
        rank1.YPosRaw = "148";
        rank1.BoundsModifiedByUser = true;
        HudScreenParser.SyncNestedChildrenToParentBounds(rank1, rank1.CanvasX, rank1.CanvasY, rank1.CanvasWidth, rank1.CanvasHeight);

        var medal1 = Assert.Single(rank1.NestedChildren, c => c.Id == "MedalButton");
        medal1.CanvasX = rank1.CanvasX + 12;
        medal1.CanvasY = rank1.CanvasY + 26;
        medal1.CanvasWidth = 44;
        medal1.CanvasHeight = 44;
        medal1.BoundsModifiedByUser = true;

        var name1 = Assert.Single(rank1.NestedChildren, c => c.Id == "NameLabel");
        name1.CanvasX = rank1.CanvasX + 135;
        name1.CanvasY = rank1.CanvasY + 27;
        name1.CanvasWidth = 160;
        name1.CanvasHeight = 14;
        name1.BoundsModifiedByUser = true;

        var expectedMedal = (X: medal1.CanvasX, Y: medal1.CanvasY, W: medal1.CanvasWidth, H: medal1.CanvasHeight);
        var expectedName = (X: name1.CanvasX, Y: name1.CanvasY, W: name1.CanvasWidth, H: name1.CanvasHeight);

        Assert.True((await service.SaveScreenAsync(doc1)).IsSuccess);

        // 2. Volver a cargar desde disco (round-trip completo)
        var doc2 = (await service.LoadScreenAsync(project, spec)).Value!;
        var rank2 = Assert.Single(doc2.Elements, e => e.Id == "RankPanel");
        Assert.Equal(targetRankX, rank2.CanvasX, 1);
        Assert.Equal(targetRankY, rank2.CanvasY, 1);
        Assert.Equal(320.0, rank2.CanvasWidth, 1);
        Assert.Equal(100.0, rank2.CanvasHeight, 1);

        var medal2 = Assert.Single(rank2.NestedChildren, c => c.Id == "MedalButton");
        var name2 = Assert.Single(rank2.NestedChildren, c => c.Id == "NameLabel");
        Assert.Equal(expectedMedal.X, medal2.CanvasX, 1);
        Assert.Equal(expectedMedal.Y, medal2.CanvasY, 1);
        Assert.Equal(expectedMedal.W, medal2.CanvasWidth, 1);
        Assert.Equal(expectedMedal.H, medal2.CanvasHeight, 1);
        Assert.Equal(expectedName.X, name2.CanvasX, 1);
        Assert.Equal(expectedName.Y, name2.CanvasY, 1);
        Assert.Equal(expectedName.W, name2.CanvasWidth, 1);
        Assert.Equal(expectedName.H, name2.CanvasHeight, 1);

        // Todos los 8 hijos deben quedar estrictamente dentro de los límites de RankPanel sin salirse ni recortarse
        foreach (var child in rank2.NestedChildren)
        {
            Assert.True(child.CanvasX >= rank2.CanvasX - 0.1, $"{child.Id} quedó a la izquierda de RankPanel");
            Assert.True(child.CanvasY >= rank2.CanvasY - 0.1, $"{child.Id} quedó arriba de RankPanel");
            Assert.True(child.CanvasX + child.CanvasWidth <= rank2.CanvasX + rank2.CanvasWidth + 0.1, $"{child.Id} rebasó derecha");
            Assert.True(child.CanvasY + child.CanvasHeight <= rank2.CanvasY + rank2.CanvasHeight + 0.1, $"{child.Id} rebasó fondo");
        }

        // RankModelPanel en mainmenuoverride.res se desplaza en paralelo con RankPanel para no perder la medalla 3D
        var savedMain = parser.Parse(await File.ReadAllTextAsync(doc2.FilePath));
        var savedRankModel = savedMain.FirstRootBlock!.FindBlock("RankModelPanel")!;
        Assert.Equal("cs-0.5-146", savedRankModel.GetPropertyValue("xpos"));
        Assert.Equal("cs-0.5-44", savedRankModel.GetPropertyValue("ypos"));

        // 3. Redimensionar RankPanel a compacto (351x62), guardar y verificar que BGPanel NO colapsa a 22px ni genera xpos negativos
        rank2.CanvasWidth = 351;
        rank2.CanvasHeight = 62;
        rank2.WideRaw = "351";
        rank2.TallRaw = "62";
        rank2.BoundsModifiedByUser = true;
        HudScreenParser.SyncNestedChildrenToParentBounds(rank2, rank2.CanvasX, rank2.CanvasY, rank2.CanvasWidth, rank2.CanvasHeight);

        var nameAfterResize = Assert.Single(rank2.NestedChildren, c => c.Id == "NameLabel");
        nameAfterResize.BoundsModifiedByUser = true;
        Assert.True((await service.SaveScreenAsync(doc2)).IsSuccess);

        var savedPvpAfterResize = parser.Parse(await File.ReadAllTextAsync(doc2.PvpRankFilePath!));
        var savedBg = savedPvpAfterResize.FirstRootBlock!.FindBlock("BGPanel")!;
        Assert.True(double.Parse(savedBg.GetPropertyValue("tall")!) >= 48, "BGPanel no debe colapsar a 22px tras redimensionar RankPanel.");
        Assert.True(double.Parse(savedBg.FindBlock("NameLabel")!.GetPropertyValue("xpos")!) >= 0, "NameLabel no debe tener xpos negativo recortado.");
        Assert.True(double.Parse(savedBg.FindBlock("NameLabel")!.GetPropertyValue("ypos")!) >= 0, "NameLabel no debe tener ypos negativo recortado.");

        var doc3 = (await service.LoadScreenAsync(project, spec)).Value!;
        var rank3 = Assert.Single(doc3.Elements, e => e.Id == "RankPanel");
        Assert.Equal(351.0, rank3.CanvasWidth, 1);
        Assert.Equal(62.0, rank3.CanvasHeight, 1);
        var name3 = Assert.Single(rank3.NestedChildren, c => c.Id == "NameLabel");
        Assert.True(name3.CanvasX >= rank3.CanvasX - 0.1 && name3.CanvasY >= rank3.CanvasY - 0.1);
        Assert.True(name3.CanvasY + name3.CanvasHeight <= rank3.CanvasY + rank3.CanvasHeight + 0.1);
    }

    [Fact]
    public void CanvasFloatingLabels_HideDistractingTagsWhenSelectingOrDragging()
    {
        // En reposo (sin selección ni arrastre) sobre pantalla anotada: se muestra etiqueta de guía
        Assert.True(HudPreviewVisibilityPolicy.ShouldShowInnerCanvasLabel(
            isSelected: false,
            hasAnySelection: false,
            isDragging: false,
            isAnnotatedMenuScreen: true,
            canvasWidth: 90,
            canvasHeight: 28,
            isFullscreenTransparentWrapper: false,
            isMenuVisualBackdrop: false,
            isParentContainer: false,
            nestedChildrenCount: 0));

        // Al seleccionar cualquier elemento o hijo (como MedalButton / Armería):
        // se ocultan las etiquetas interiores tanto en el seleccionado (usa pill externa) como en todos los demás
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowInnerCanvasLabel(
            isSelected: true,
            hasAnySelection: true,
            isDragging: false,
            isAnnotatedMenuScreen: true,
            canvasWidth: 44,
            canvasHeight: 44,
            isFullscreenTransparentWrapper: false,
            isMenuVisualBackdrop: false,
            isParentContainer: false,
            nestedChildrenCount: 0));

        Assert.False(HudPreviewVisibilityPolicy.ShouldShowInnerCanvasLabel(
            isSelected: false,
            hasAnySelection: true,
            isDragging: false,
            isAnnotatedMenuScreen: true,
            canvasWidth: 120,
            canvasHeight: 34,
            isFullscreenTransparentWrapper: false,
            isMenuVisualBackdrop: false,
            isParentContainer: false,
            nestedChildrenCount: 0));

        // También durante arrastre/redimensionado: ocultar etiquetas interiores estorbosas
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowInnerCanvasLabel(
            isSelected: false,
            hasAnySelection: false,
            isDragging: true,
            isAnnotatedMenuScreen: true,
            canvasWidth: 120,
            canvasHeight: 34,
            isFullscreenTransparentWrapper: false,
            isMenuVisualBackdrop: false,
            isParentContainer: false,
            nestedChildrenCount: 0));

        var repoRoot = Path.GetFullPath(Path.Combine(ResolveTemplateDirectory(), "..", ".."));
        var xaml = File.ReadAllText(Path.Combine(repoRoot, "TF2Studio.App", "Views", "HudWorkspaceView.xaml"));
        Assert.Contains("ShowIdleOverlayTags", xaml);
        Assert.Contains("ShowSelectionOverlayLabel", xaml);
    }
}
