using System.Text;
using TF2Studio.Application.UseCases;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.Core.Validation;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Localization;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.FileSystem;
using TF2Studio.Infrastructure.Logging;
using TF2Studio.Infrastructure.Persistence;

namespace TF2Studio.Tests;

public sealed class Phase19UxLayersAndGuidesTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase19UxLayersAndGuidesTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase19Tests_{Guid.NewGuid():N}");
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
    public async Task ProjectDirectoryValidation_NeverDefaultsToTemp_AndDuplicateAndRemoveRecentWorkCleanly()
    {
        var expectedDefault = ProjectValidator.GetDefaultProjectsDirectory();
        Assert.False(ProjectValidator.IsTemporaryDirectory(expectedDefault));
        Assert.EndsWith("TF2Studio", expectedDefault, StringComparison.OrdinalIgnoreCase);

        // Si las preferencias apuntan a %TEMP%, ResolveSafeProjectsDirectory lo descarta y vuelve a Documentos\TF2Studio
        var tempCandidate = Path.Combine(Path.GetTempPath(), "SomeOldTempFolder");
        Assert.True(ProjectValidator.IsTemporaryDirectory(tempCandidate));
        Assert.Equal(expectedDefault, ProjectValidator.ResolveSafeProjectsDirectory(tempCandidate));

        // Probar DuplicateProjectUseCase y RemoveAsync (sin borrar disco)
        var projectsRoot = Path.Combine(_tempRoot, "ProjectsRoot");
        var srcDir = Path.Combine(projectsRoot, "MiHudBase");
        Directory.CreateDirectory(Path.Combine(srcDir, "resource", "ui"));
        await File.WriteAllTextAsync(Path.Combine(srcDir, "info.vdf"), "\"MiHudBase\"\n{\n\t\"ui_version\"\t\"3\"\n}\n");
        await File.WriteAllTextAsync(Path.Combine(srcDir, "resource", "ui", "custom.res"), "// contenido hud\n");

        var appDataRoot = Path.Combine(_tempRoot, "AppData");
        var atomic = new AtomicFileWriter();
        var repo = new JsonProjectRepository(atomic);
        var recentStore = new JsonRecentProjectsStore(new AppDataPathProvider(appDataRoot), atomic);

        var srcProjectFile = Path.Combine(srcDir, "MiHudBase.tf2studio.json");
        var srcProject = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "MiHudBase",
            Type = ProjectType.Hud,
            RootDirectory = srcDir,
            ProjectFilePath = srcProjectFile,
            Extras = new ProjectExtrasConfig { Controls = new ClassConfigSettings { GlobalSensitivity = 3.2 } }
        };
        Assert.True((await repo.SaveAsync(srcProject)).IsSuccess);
        await recentStore.UpsertAsync(new RecentProjectEntry
        {
            Id = srcProject.Id,
            Name = srcProject.Name,
            Type = srcProject.Type,
            ProjectFilePath = srcProjectFile,
            RootDirectory = srcDir,
            LastOpenedAtUtc = DateTimeOffset.UtcNow,
            ExistsOnDisk = true
        });

        var duplicateUseCase = new DuplicateProjectUseCase(repo, recentStore);
        var dupResult = await duplicateUseCase.ExecuteAsync(srcProjectFile);
        Assert.True(dupResult.IsSuccess);

        var dupProject = dupResult.Value!;
        Assert.NotEqual(srcProject.Id, dupProject.Id);
        Assert.Equal("MiHudBase_Copia", dupProject.Name);
        Assert.True(File.Exists(Path.Combine(dupProject.RootDirectory, "resource", "ui", "custom.res")));
        Assert.Equal(3.2, dupProject.Extras!.Controls.GlobalSensitivity, precision: 2);

        // Quitar de recientes elimina la entrada sin borrar la carpeta del disco
        Assert.True((await recentStore.RemoveAsync(dupProject.ProjectFilePath)).IsSuccess);
        var listAfterRemove = (await recentStore.GetAllAsync()).Value!;
        Assert.DoesNotContain(listAfterRemove, e => e.Id == dupProject.Id);
        Assert.True(Directory.Exists(dupProject.RootDirectory));
    }

    [Theory]
    [InlineData("ExplanationShop")]
    [InlineData("MVMUpgradePanel")]
    [InlineData("MvMScoreboard")]
    [InlineData("mouseOverItemPanel")]
    [InlineData("ClassHighlightPanel")]
    [InlineData("NotificationsPresentPanel")]
    [InlineData("armory_panel")]
    public void ContextualOverlays_AreHiddenByDefault_AndShownOnToggleOrLayerSelection(string overlayId)
    {
        var element = new HudVisualElement
        {
            Id = overlayId,
            FieldName = overlayId,
            ControlName = "EditablePanel",
            Visible = true
        };

        Assert.True(HudPreviewVisibilityPolicy.IsContextualOverlay(element));
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowContextualOverlay(element, showContextualOverlays: false, isSelected: false));
        Assert.True(HudPreviewVisibilityPolicy.ShouldShowContextualOverlay(element, showContextualOverlays: true, isSelected: false));
        Assert.True(HudPreviewVisibilityPolicy.ShouldShowContextualOverlay(element, showContextualOverlays: false, isSelected: true));
    }

    [Fact]
    public void PreviewTokensAndFriendlyControlNames_ResolvePendingControlsCleanly()
    {
        var loc = new Tf2LocalizationService();
        Assert.Equal("1", loc.ResolveText("%EXPLANATIONNUMBER%"));
        Assert.Equal("+15% vel. movimiento", loc.ResolveText("%attriblist%"));
        Assert.Equal("G", loc.ResolveText("%taunt%"));

        Assert.Equal("Rareza", HudControlDisplayNames.GetFriendlyName("ShowRarityComboBox"));
        Assert.Equal("Ordenar por", HudControlDisplayNames.GetFriendlyName("SortByComboBox"));
        Assert.Equal("Buscar artículo...", HudControlDisplayNames.GetFriendlyName("NameFilterTextEntry"));
    }

    [Fact]
    public void PinToSibling_ResolvesOutOfOrderTopologicalChains_AndValveCornerIndices()
    {
        // Cadena en orden inverso dentro del .res: C -> B -> A, usando esquinas reales 4 (CENTER_TOP) y 6 (CENTER_BOTTOM)
        var resPath = Path.Combine(_tempRoot, "pin_chain.res");
        File.WriteAllText(resPath, """
            "Resource/UI/TestPin.res"
            {
                "LabelC"
                {
                    "ControlName" "CExLabel"
                    "fieldName" "LabelC"
                    "xpos" "0"
                    "ypos" "5"
                    "wide" "100"
                    "tall" "20"
                    "pin_to_sibling" "PanelB"
                    "pin_corner_to_sibling" "4"
                    "pin_to_sibling_corner" "6"
                }
                "PanelB"
                {
                    "ControlName" "EditablePanel"
                    "fieldName" "PanelB"
                    "xpos" "10"
                    "ypos" "0"
                    "wide" "80"
                    "tall" "40"
                    "pin_to_sibling" "AnchorA"
                    "pin_corner_to_sibling" "0"
                    "pin_to_sibling_corner" "1"
                }
                "AnchorA"
                {
                    "ControlName" "EditablePanel"
                    "fieldName" "AnchorA"
                    "xpos" "100"
                    "ypos" "200"
                    "wide" "60"
                    "tall" "30"
                }
            }
            """, Encoding.UTF8);

        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var def = new HudScreenDefinition("test_pin", "Test", "Test", "resource/ui/pin_chain.res");
        var doc = parser.ParseFile(def, resPath);

        var panelB = doc.Elements.Single(e => e.Id == "PanelB");
        var labelC = doc.Elements.Single(e => e.Id == "LabelC");

        // PanelB: AnchorA.TopRight (160, 200) - PanelB.TopLeft (0, 0) + (10, 0) = (170, 200)
        Assert.Equal(170, panelB.CanvasX, precision: 1);
        Assert.Equal(200, panelB.CanvasY, precision: 1);

        // LabelC: PanelB.CenterBottom (170+40=210, 200+40=240) - LabelC.CenterTop (50, 0) + (0, 5) = (160, 245)
        Assert.Equal(160, labelC.CanvasX, precision: 1);
        Assert.Equal(245, labelC.CanvasY, precision: 1);
    }

    [Fact]
    public async Task MinmodePreview_ResolvesAndEditsOnlyMinmodeKeys_WithoutTouchingNormalCoordinates()
    {
        var projectDir = Path.Combine(_tempRoot, "MinmodeHud");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        var scriptsDir = Path.Combine(projectDir, "scripts");
        Directory.CreateDirectory(uiDir);
        Directory.CreateDirectory(scriptsDir);

        File.Copy(ResolveTemplateFile(Path.Combine("scripts", "hudlayout.res")), Path.Combine(scriptsDir, "hudlayout.res"));
        var ammoPath = Path.Combine(uiDir, "hudammoweapons.res");
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "hudammoweapons.res")), ammoPath);

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var project = new StudioProject
        {
            Name = "MinmodeHud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "MinmodeHud.tf2studio.json")
        };

        var doc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("ammo")!)).Value!;
        var ammoBg = doc.Elements.Single(e => e.Id == "HudWeaponAmmoBG");
        var originalNormalXRaw = ammoBg.XPosRaw;
        var originalNormalYRaw = ammoBg.YPosRaw;
        var normalCanvasX = ammoBg.CanvasX;

        // Activar modo compacto en vivo
        hudService.ResolveLayoutForMode(doc, useMinmode: true);
        Assert.True(doc.IsMinmodeLayoutActive);
        Assert.NotEqual(normalCanvasX, ammoBg.CanvasX);

        // Editar únicamente *_minmode en modo compacto
        ammoBg.XPosMinmodeRaw = "40";
        ammoBg.YPosMinmodeRaw = "12";
        ammoBg.MinmodeBoundsModifiedByUser = true;
        Assert.True((await hudService.SaveScreenAsync(doc)).IsSuccess);

        // Volver a modo normal: las coordenadas normales permanecen intactas
        hudService.ResolveLayoutForMode(doc, useMinmode: false);
        Assert.False(doc.IsMinmodeLayoutActive);
        Assert.Equal(originalNormalXRaw, ammoBg.XPosRaw);
        Assert.Equal(originalNormalYRaw, ammoBg.YPosRaw);
        Assert.Equal(normalCanvasX, ammoBg.CanvasX, precision: 1);

        var reparsed = vdfParser.Parse(await File.ReadAllTextAsync(ammoPath));
        var savedBg = reparsed.FirstRootBlock!.FindBlock("HudWeaponAmmoBG")!;
        Assert.Equal(originalNormalXRaw, savedBg.GetPropertyValue("xpos"));
        Assert.Equal(originalNormalYRaw, savedBg.GetPropertyValue("ypos"));
        Assert.Equal("40", savedBg.GetPropertyValue("xpos_minmode"));
        Assert.Equal("12", savedBg.GetPropertyValue("ypos_minmode"));
    }

    [Fact]
    public void SnapGuideCalculator_SnapsWithinThreshold_IgnoresHiddenAndOwnParentContainer()
    {
        // Centro del lienzo (427, 240) con objeto de 100x40 => X=377, Y=220
        var activeNearCenter = new SnapBoundsRect(374.5, 222.5, 100, 40);
        var centerSnap = SnapGuideCalculator.ComputeSnap(activeNearCenter, []);
        Assert.True(centerSnap.SnappedX);
        Assert.True(centerSnap.SnappedY);
        Assert.Equal(377.0, centerSnap.X, precision: 1);
        Assert.Equal(220.0, centerSnap.Y, precision: 1);
        Assert.Contains(centerSnap.Guides, g => g.Orientation == SnapGuideOrientation.Vertical && g.IsCenterCanvas);
        Assert.Contains(centerSnap.Guides, g => g.Orientation == SnapGuideOrientation.Horizontal && g.IsCenterCanvas);

        // Fuera del umbral de 4 px (5 px del borde izquierdo) -> no ajusta
        var outsideThreshold = new SnapBoundsRect(5.0, 50.0, 80, 30);
        var noSnap = SnapGuideCalculator.ComputeSnap(outsideThreshold, []);
        Assert.False(noSnap.SnappedX);
        Assert.False(noSnap.SnappedY);
        Assert.Empty(noSnap.Guides);

        // Debe ignorar elementos ocultos (IsVisible=false) y al propio contenedor padre (IsExcludedParent=true)
        var targets = new[]
        {
            new SnapBoundsRect(200, 100, 50, 50, IsVisible: false),
            new SnapBoundsRect(202, 100, 180, 90, IsVisible: true, IsExcludedParent: true),
            new SnapBoundsRect(300, 120, 60, 30, IsVisible: true, IsExcludedParent: false)
        };

        // Cerca de X=200 (oculto) y X=202 (padre excluido) -> no debe hacer snap
        var nearIgnored = SnapGuideCalculator.ComputeSnap(new SnapBoundsRect(201.0, 100.0, 40, 20), targets);
        Assert.False(nearIgnored.SnappedX);

        // Cerca de X=300 (hermano visible) -> sí hace snap a 300 y Y=120
        var nearVisible = SnapGuideCalculator.ComputeSnap(new SnapBoundsRect(297.5, 118.0, 40, 20), targets);
        Assert.True(nearVisible.SnappedX);
        Assert.True(nearVisible.SnappedY);
        Assert.Equal(300.0, nearVisible.X, precision: 1);
        Assert.Equal(120.0, nearVisible.Y, precision: 1);
    }

    [Fact]
    public void HudPreviewVisibilityPolicy_SeparatesStockHiddenFromUserHiddenElements()
    {
        var visibleElement = new HudVisualElement { Id = "VisibleBtn", Visible = true, IsHiddenByUser = false };
        var stockHiddenElement = new HudVisualElement { Id = "StockHiddenLbl", Visible = false, IsHiddenByUser = false };
        var userHiddenElement = new HudVisualElement { Id = "UserHiddenBtn", Visible = false, IsHiddenByUser = true };

        // Por defecto (ambos toggles en false): solo visibles nativos
        Assert.True(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(visibleElement, false, false));
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(stockHiddenElement, false, false));
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(userHiddenElement, false, false));

        // Al activar "Ver -> Elementos ocultos de TF2": muestra visible "0" nativos, pero NO los ocultados por el usuario
        Assert.True(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(stockHiddenElement, showStockHiddenElements: true, showUserHiddenElements: false));
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(userHiddenElement, showStockHiddenElements: true, showUserHiddenElements: false));
        Assert.False(HudPreviewVisibilityPolicy.ShouldAutoPreview([visibleElement, stockHiddenElement, userHiddenElement], userHiddenElement));

        // Al activar "Ver -> Ocultados por mí": muestra los ocultados por el usuario de forma independiente
        Assert.False(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(stockHiddenElement, showStockHiddenElements: false, showUserHiddenElements: true));
        Assert.True(HudPreviewVisibilityPolicy.ShouldShowHiddenElement(userHiddenElement, showStockHiddenElements: false, showUserHiddenElements: true));
    }
}

