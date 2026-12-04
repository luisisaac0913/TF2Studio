using Microsoft.Extensions.Logging.Abstractions;
using TF2Studio.Application.Interfaces;
using TF2Studio.Application.Services;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.Templates;

namespace TF2Studio.Tests;

public sealed class HudEditorServicesTests : IDisposable
{
    private readonly string _tempRoot;

    public HudEditorServicesTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioHudEditorTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void HudScreenCatalog_MapsExpectedMenuAndInGameScreens()
    {
        Assert.Contains(HudScreenCatalog.All, s => s.Category == "Menú" && s.DisplayName == "Inventario" && s.RelativePath == "resource/ui/econ/backpackpanel.res");
        Assert.Contains(HudScreenCatalog.All, s => s.Category == "Menú" && s.DisplayName == "Tienda" && s.RelativePath == "resource/ui/econ/store/v2/storepanel.res");
        Assert.Contains(HudScreenCatalog.All, s => s.Category == "Menú" && s.DisplayName == "Selector de modo" && s.RelativePath == "resource/ui/matchmakingdashboard.res");
        Assert.Contains(HudScreenCatalog.All, s => s.Category == "Menú" && s.DisplayName == "Clase" && s.RelativePath == "resource/ui/classselection.res");
        Assert.Contains(HudScreenCatalog.All, s => s.Category == "En partida" && s.DisplayName == "Salud" && s.RelativePath == "resource/ui/hudplayerhealth.res");
        Assert.Contains(HudScreenCatalog.All, s => s.Category == "En partida" && s.DisplayName == "Marcador" && s.RelativePath == "resource/ui/scoreboard.res");
    }

    [Fact]
    public async Task HudScreenService_LoadsModifiesSavesAndExportsWithGifWarning()
    {
        var projectDir = Path.Combine(_tempRoot, "MiHudReal");
        var templateProvider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [AppContext.BaseDirectory]);

        var populateResult = await templateProvider.PopulateHudTemplateAsync(projectDir, "MiHudReal");
        Assert.True(populateResult.IsSuccess);
        Assert.True(populateResult.Value!.UsedBundledTemplate);
        Assert.Equal(305, populateResult.Value.FilesCreatedOrCopied);

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "MiHudReal",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "MiHudReal.tf2studio.json")
        };

        var vdfParser = new VdfParser();
        var vdfSerializer = new VdfSerializer();
        var resolver = new VguiLayoutResolver();
        var hudService = new HudScreenService(vdfParser, vdfSerializer, new HudScreenParser(vdfParser, resolver));

        var healthScreen = HudScreenCatalog.FindById("health")!;
        var loadResult = await hudService.LoadScreenAsync(project, healthScreen);
        Assert.True(loadResult.IsSuccess, loadResult.ErrorMessage);
        Assert.NotEmpty(loadResult.Value!.Elements);

        var healthElem = loadResult.Value.Elements.First(e => e.Id == "HudPlayerHealth");
        healthElem.XPosRaw = "35";
        var saveResult = await hudService.SaveScreenAsync(loadResult.Value);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var savedText = await File.ReadAllTextAsync(loadResult.Value.FilePath);
        Assert.Contains("\"xpos\"\t\t\"35\"", savedText);
        Assert.Contains("[$WIN32]", savedText);

        // Importar GIF simulado y verificar exportación con advertencia informativa
        var sampleGif = Path.Combine(_tempRoot, "demo.gif");
        await File.WriteAllBytesAsync(sampleGif, [0x47, 0x49, 0x46, 0x38, 0x39, 0x61]);

        var importGif = await hudService.ImportMediaAssetAsync(project, sampleGif);
        Assert.True(importGif.IsSuccess, importGif.ErrorMessage);
        Assert.True(importGif.Value!.IsGif);
        Assert.True(File.Exists(importGif.Value.AbsoluteFilePath));

        var exportTarget = Path.Combine(_tempRoot, "Exports");
        var exportResult = await hudService.ExportHudAsync(project, exportTarget);
        Assert.True(exportResult.IsSuccess, exportResult.ErrorMessage);
        Assert.NotEmpty(exportResult.Value!.Warnings);
        Assert.Contains(".vtf", exportResult.Value.Warnings[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UndoRedoService_ExecutesUndoesAndRedoesActions()
    {
        var service = new UndoRedoService();
        var value = 10;

        service.RecordAndExecute(new DelegateUndoAction(() => value = 25, () => value = 10));
        Assert.Equal(25, value);
        Assert.True(service.CanUndo);
        Assert.False(service.CanRedo);

        Assert.True(service.Undo());
        Assert.Equal(10, value);
        Assert.False(service.CanUndo);
        Assert.True(service.CanRedo);

        Assert.True(service.Redo());
        Assert.Equal(25, value);
    }

    [Fact]
    public void HudScreenParser_ParsesRealObjectiveTimePanelAndPlayerHealthFromTemplate()
    {
        var templateRoot = ResolveTemplateRoot();
        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());

        var timeDef = HudScreenCatalog.FindById("match_timer")!;
        var timeDoc = parser.ParseFile(timeDef, Path.Combine(templateRoot, timeDef.RelativePath));

        Assert.NotEmpty(timeDoc.Elements);
        Assert.Contains(timeDoc.Elements, e => e.Id == "TimePanelBG" && e.CanvasWidth > 0 && e.CanvasHeight > 0);
        Assert.Contains(timeDoc.Elements, e => e.Id == "TimePanelProgressBar");
        Assert.Contains(timeDoc.Elements, e => e.Id == "WaitingForPlayersLabel");

        var healthDef = HudScreenCatalog.FindById("health")!;
        var healthDoc = parser.ParseFile(healthDef, Path.Combine(templateRoot, healthDef.RelativePath));

        Assert.NotEmpty(healthDoc.Elements);
        Assert.Contains(healthDoc.Elements, e => e.Id == "HudPlayerHealth");
        Assert.Contains(healthDoc.Elements, e => e.Id == "PlayerStatusHealthImage");
    }

    [Fact]
    public void HudScreenParser_ParsesAllCatalogScreensFromTemplateWithRealControls()
    {
        var templateRoot = ResolveTemplateRoot();
        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());

        foreach (var screen in HudScreenCatalog.All)
        {
            var fullPath = Path.Combine(templateRoot, screen.RelativePath);
            Assert.True(File.Exists(fullPath), $"Falta archivo de plantilla {screen.RelativePath}");

            var doc = parser.ParseFile(screen, fullPath);
            var minExpected = screen.Id is "damage_numbers" or "killfeed" ? 1 : 2;
            Assert.True(doc.Elements.Count >= minExpected, $"La pantalla '{screen.DisplayName}' ({screen.RelativePath}) solo devolvió {doc.Elements.Count} elemento(s).");
        }
    }

    [Fact]
    public async Task HudScreenService_AutoPopulatesMissingScreenFromBundledTemplate()
    {
        var partialProjectDir = Path.Combine(_tempRoot, "PartialHud");
        Directory.CreateDirectory(Path.Combine(partialProjectDir, "resource", "ui"));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "PartialHud",
            Type = ProjectType.Hud,
            RootDirectory = partialProjectDir,
            ProjectFilePath = Path.Combine(partialProjectDir, "PartialHud.tf2studio.json")
        };

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var timeScreen = HudScreenCatalog.FindById("match_timer")!;
        var loadResult = await hudService.LoadScreenAsync(project, timeScreen);

        Assert.True(loadResult.IsSuccess, loadResult.ErrorMessage);
        Assert.NotEmpty(loadResult.Value!.Elements);
        Assert.True(File.Exists(Path.Combine(partialProjectDir, timeScreen.RelativePath)));
    }

    [Fact]
    public async Task SaveAndInstallToCustom_StorePanelWithAddedTextSquareAndModifiedBgColor_WritesValidTf2Res()
    {
        var projectDir = Path.Combine(_tempRoot, "StoreTestHud");
        var templateProvider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [AppContext.BaseDirectory]);

        var populated = await templateProvider.PopulateHudTemplateAsync(projectDir, "StoreTestHud");
        Assert.True(populated.IsSuccess);

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "StoreTestHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "StoreTestHud.tf2studio.json")
        };

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var storeDef = HudScreenCatalog.FindById("store")!;
        var loadResult = await hudService.LoadScreenAsync(project, storeDef);
        Assert.True(loadResult.IsSuccess, loadResult.ErrorMessage);

        var storeDoc = loadResult.Value!;
        var storePanel = storeDoc.Elements.First(e => e.Id == "store_panel");
        storePanel.BgColorRaw = "20 80 160 255";

        storeDoc.Elements.Add(new HudVisualElement
        {
            Id = "TF2Studio_Text_1",
            ControlName = "Label",
            FieldName = "TF2Studio_Text_1",
            Kind = HudElementKind.Text,
            XPosRaw = "c-80",
            YPosRaw = "c-17",
            WideRaw = "160",
            TallRaw = "34",
            Visible = true,
            Enabled = true,
            ZPos = 20,
            FgColorRaw = "255 255 255 255",
            Font = "HudFontMediumBold",
            LabelText = "Mi Texto Tienda",
            IsAddedByEditor = true
        });

        storeDoc.Elements.Add(new HudVisualElement
        {
            Id = "TF2Studio_Rectangle_2",
            ControlName = "Panel",
            FieldName = "TF2Studio_Rectangle_2",
            Kind = HudElementKind.Rectangle,
            XPosRaw = "c-70",
            YPosRaw = "c-40",
            WideRaw = "140",
            TallRaw = "80",
            Visible = true,
            Enabled = true,
            ZPos = 20,
            BgColorRaw = "59 130 246 255",
            Alpha = 255,
            IsAddedByEditor = true
        });

        var saveResult = await hudService.SaveScreenAsync(storeDoc);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var customDir = Path.Combine(_tempRoot, "tf", "custom");
        var installResult = await hudService.InstallToCustomAsync(project, customDir);
        Assert.True(installResult.IsSuccess, installResult.ErrorMessage);

        var installedStorePath = Path.Combine(customDir, "StoreTestHud", storeDef.RelativePath);
        Assert.True(File.Exists(installedStorePath));

        var installedText = await File.ReadAllTextAsync(installedStorePath);
        var reparsed = vdfParser.Parse(installedText);
        var root = reparsed.FirstRootBlock;
        Assert.NotNull(root);
        Assert.Equal("Resource/UI/StorePanel.res", root!.Key);

        var updatedStorePanel = root.FindBlock("store_panel");
        Assert.NotNull(updatedStorePanel);
        Assert.Equal("20 80 160 255", updatedStorePanel!.GetPropertyValue("bgcolor_override"));
        Assert.Equal("20 80 160 255", updatedStorePanel.GetPropertyValue("infocus_bgcolor_override"));
        Assert.Equal("20 80 160 255", updatedStorePanel.GetPropertyValue("outoffocus_bgcolor_override"));

        var textBlock = root.FindBlock("TF2Studio_Text_1");
        Assert.NotNull(textBlock);
        Assert.Equal("Label", textBlock!.GetPropertyValue("ControlName"));
        Assert.Equal("20", textBlock.GetPropertyValue("zpos"));
        Assert.Equal("1", textBlock.GetPropertyValue("visible"));
        Assert.Equal("1", textBlock.GetPropertyValue("enabled"));
        Assert.Equal("c-80", textBlock.GetPropertyValue("xpos"));
        Assert.Equal("Mi Texto Tienda", textBlock.GetPropertyValue("labelText"));

        var rectBlock = root.FindBlock("TF2Studio_Rectangle_2");
        Assert.NotNull(rectBlock);
        Assert.Equal("Panel", rectBlock!.GetPropertyValue("ControlName"));
        Assert.Equal("59 130 246 255", rectBlock.GetPropertyValue("bgcolor_override"));
        Assert.Equal("0", rectBlock.GetPropertyValue("PaintBackgroundType"));
        Assert.Equal("1", rectBlock.GetPropertyValue("paintbackground"));
        Assert.Equal("255", rectBlock.GetPropertyValue("alpha"));
        Assert.Equal("20", rectBlock.GetPropertyValue("zpos"));
        Assert.NotNull(root.FindBlock("CheckoutButton"));
    }

    private static string ResolveTemplateRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Templates", "DefaultTF2");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("No se encontró Templates/DefaultTF2.");
    }

    private sealed class DelegateUndoAction : IUndoableAction
    {
        private readonly Action _execute;
        private readonly Action _undo;

        public DelegateUndoAction(Action execute, Action undo)
        {
            _execute = execute;
            _undo = undo;
        }

        public string Description => "Test";
        public void Execute() => _execute();
        public void Undo() => _undo();
    }
}

