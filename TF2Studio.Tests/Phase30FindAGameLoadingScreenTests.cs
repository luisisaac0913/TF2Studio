using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase30FindAGameLoadingScreenTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase30FindAGameLoadingScreenTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase30_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static string FindTemplateFile(string relativePath)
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

        throw new FileNotFoundException($"No se encontró la plantilla '{relativePath}'.");
    }

    private static (HudScreenService Service, VdfParser VdfParser, VguiLayoutResolver Resolver) CreatePipeline()
    {
        var vdfParser = new VdfParser();
        var resolver = new VguiLayoutResolver();
        var parser = new HudScreenParser(vdfParser, resolver);
        var service = new HudScreenService(vdfParser, new VdfSerializer(), parser);
        return (service, vdfParser, resolver);
    }

    private StudioProject CreateFullTemplateHudProject(string name, out string rootDir)
    {
        rootDir = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(Path.Combine(rootDir, "resource", "ui"));

        File.Copy(
            FindTemplateFile(Path.Combine("resource", "ui", "matchmakingdashboard.res")),
            Path.Combine(rootDir, "resource", "ui", "matchmakingdashboard.res"),
            overwrite: true);
        File.Copy(
            FindTemplateFile(Path.Combine("resource", "ui", "mainmenuoverride.res")),
            Path.Combine(rootDir, "resource", "ui", "mainmenuoverride.res"),
            overwrite: true);
        File.Copy(
            FindTemplateFile(Path.Combine("resource", "ui", "statsummary.res")),
            Path.Combine(rootDir, "resource", "ui", "statsummary.res"),
            overwrite: true);
        File.Copy(
            FindTemplateFile(Path.Combine("resource", "loadingdialog.res")),
            Path.Combine(rootDir, "resource", "loadingdialog.res"),
            overwrite: true);

        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = name,
            Type = ProjectType.Hud,
            RootDirectory = rootDir,
            ProjectFilePath = Path.Combine(rootDir, $"{name}.tf2studio.json")
        };
    }

    [Fact]
    public async Task MovedFindAGameButton_OnDefaultTemplate_SetsNegativeDashboardAndMainMenuZOrder_AndKeepsLoadingDialogsAbove()
    {
        var project = CreateFullTemplateHudProject("DefaultMovedPlayHud", out var rootDir);
        var (service, vdfParser, resolver) = CreatePipeline();
        var modeSelector = HudScreenCatalog.FindById("mode_selector")!;

        var statPath = Path.Combine(rootDir, "resource", "ui", "statsummary.res");
        var loadingPath = Path.Combine(rootDir, "resource", "loadingdialog.res");
        var originalStatText = await File.ReadAllTextAsync(statPath);
        var originalLoadingText = await File.ReadAllTextAsync(loadingPath);

        var doc = (await service.LoadScreenAsync(project, modeSelector)).Value!;
        Assert.True(MatchmakingTopBarSync.ApplyFindAGamePairBounds(doc, resolver, targetX: 140, targetY: 196));
        service.SyncContainerLayout(doc);
        var saveResult = await service.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var savedDash = vdfParser.Parse(await File.ReadAllTextAsync(Path.Combine(rootDir, "resource", "ui", "matchmakingdashboard.res")));
        var dashRoot = savedDash.FirstRootBlock!;
        var mmBlock = dashRoot.FindBlock("MMDashboard")!;
        var topBarBlock = dashRoot.FindBlock("TopBar")!;
        var findBlock = topBarBlock.FindBlock("FindAGameButton")!;

        // 1. En el menú principal permanece en (140, 196), clicable y con zpos "-1" (debajo de GameUI/carga >= 0)
        Assert.Equal("196", mmBlock.GetPropertyValue("ypos"));
        Assert.Equal("-1", mmBlock.GetPropertyValue("zpos"));
        Assert.Equal("0", mmBlock.GetPropertyValue("collapsed_height"));
        Assert.Equal("35", mmBlock.GetPropertyValue("expanded_height"));
        Assert.Equal("0", mmBlock.GetPropertyValue("resize_time"));
        Assert.Equal("1", mmBlock.GetPropertyValue("mouseinputenabled"));
        Assert.Equal("0", findBlock.GetPropertyValue("ypos"));
        Assert.Equal("1", findBlock.GetPropertyValue("visible"));
        Assert.Equal("1", findBlock.GetPropertyValue("mouseinputenabled"));
        Assert.Equal("3", findBlock.GetPropertyValue("pinCorner"));
        Assert.Equal("0", findBlock.GetPropertyValue("autoResize"));

        // 2. TopBar conserva pinCorner="2" y autoResize="1" para colapsar limpiamente con MMDashboard
        Assert.Equal("0", topBarBlock.GetPropertyValue("ypos"));
        Assert.Equal("2", topBarBlock.GetPropertyValue("pinCorner"));
        Assert.Equal("1", topBarBlock.GetPropertyValue("autoResize"));
        Assert.Equal("1", topBarBlock.GetPropertyValue("mouseinputenabled"));

        // 3. MainMenuOverride baja a zpos "-2" (< MMDashboard "-1") para que su Background no tape FindAGameButton
        var savedMenu = vdfParser.Parse(await File.ReadAllTextAsync(Path.Combine(rootDir, "resource", "ui", "mainmenuoverride.res")));
        var menuRoot = savedMenu.FirstRootBlock!.FindBlock("MainMenuOverride")!;
        Assert.Equal("-2", menuRoot.GetPropertyValue("zpos"));

        // 4. StatSummary y LoadingDialog (zpos implícito 0 > -1) permanecen intactos y por encima en pantalla de carga
        Assert.Equal(originalStatText, await File.ReadAllTextAsync(statPath));
        Assert.Equal(originalLoadingText, await File.ReadAllTextAsync(loadingPath));

        // 5. En recarga se conserva exactamente la posición de FindAGameButton
        var reloaded = (await service.LoadScreenAsync(project, modeSelector)).Value!;
        var reloadedFind = reloaded.Elements.Single(e => e.Id == "FindAGameButton");
        Assert.Equal(140, reloadedFind.CanvasX, precision: 1);
        Assert.Equal(196, reloadedFind.CanvasY, precision: 1);
    }

    [Fact]
    public async Task MovedFindAGameButton_OnJullxStyleHudWithoutMenuBackground_UsesNegativeDashboardZPos_AndRepairsTopBarPinCorner()
    {
        var project = CreateFullTemplateHudProject("JullxMovedPlayHud", out var rootDir);
        var (service, vdfParser, resolver) = CreatePipeline();
        var modeSelector = HudScreenCatalog.FindById("mode_selector")!;

        // Estilo jullxhud: MainMenuOverride sin Background/ColorOverlay opaco
        var mainMenuPath = Path.Combine(rootDir, "resource", "ui", "mainmenuoverride.res");
        await File.WriteAllTextAsync(mainMenuPath, """
            "Resource/UI/MainMenuOverride.res"
            {
            	"MainMenuOverride"
            	{
            		"fieldName"	"MainMenuOverride"
            		"visible"	"1"
            		"enabled"	"1"
            		"xpos"		"0"
            		"ypos"		"0"
            		"zpos"		"0"
            		"wide"		"f0"
            		"tall"		"f0"
            	}
            }
            """);

        // Simular una exportación previa que hubiera roto TopBar a pinCorner="0" y zpos="2"
        var dashPath = Path.Combine(rootDir, "resource", "ui", "matchmakingdashboard.res");
        var brokenDashText = (await File.ReadAllTextAsync(dashPath))
            .Replace("\"pinCorner\"\t\t\"2\"", "\"pinCorner\"\t\t\"0\"", StringComparison.Ordinal)
            .Replace("\"autoResize\"\t\"1\"", "\"autoResize\"\t\"0\"", StringComparison.Ordinal);
        await File.WriteAllTextAsync(dashPath, brokenDashText);

        var statPath = Path.Combine(rootDir, "resource", "ui", "statsummary.res");
        var originalStatText = await File.ReadAllTextAsync(statPath);

        var doc = (await service.LoadScreenAsync(project, modeSelector)).Value!;
        Assert.True(MatchmakingTopBarSync.ApplyFindAGamePairBounds(doc, resolver, targetX: 139, targetY: 188));
        service.SyncContainerLayout(doc);
        Assert.True((await service.SaveScreenAsync(doc)).IsSuccess);

        var savedDash = vdfParser.Parse(await File.ReadAllTextAsync(dashPath));
        var mmBlock = savedDash.FirstRootBlock!.FindBlock("MMDashboard")!;
        var topBarBlock = savedDash.FirstRootBlock!.FindBlock("TopBar")!;

        Assert.Equal("188", mmBlock.GetPropertyValue("ypos"));
        Assert.Equal("-1", mmBlock.GetPropertyValue("zpos"));
        Assert.Equal("2", topBarBlock.GetPropertyValue("pinCorner"));
        Assert.Equal("1", topBarBlock.GetPropertyValue("autoResize"));
        Assert.Equal("1", topBarBlock.GetPropertyValue("mouseinputenabled"));

        var savedMenu = vdfParser.Parse(await File.ReadAllTextAsync(mainMenuPath));
        Assert.Equal("-2", savedMenu.FirstRootBlock!.FindBlock("MainMenuOverride")!.GetPropertyValue("zpos"));

        // StatSummary (zpos implícito 0 > -1) queda intacto sin tocarse
        Assert.Equal(originalStatText, await File.ReadAllTextAsync(statPath));
    }

    [Fact]
    public async Task SavingMainMenuAfterMovingFindAGame_PreservesMainMenuZPosBelowDashboard()
    {
        var project = CreateFullTemplateHudProject("MainMenuPreserveZHud", out var rootDir);
        var (service, vdfParser, resolver) = CreatePipeline();

        var dashDoc = (await service.LoadScreenAsync(project, HudScreenCatalog.FindById("mode_selector")!)).Value!;
        Assert.True(MatchmakingTopBarSync.ApplyFindAGamePairBounds(dashDoc, resolver, targetX: 200, targetY: 220));
        service.SyncContainerLayout(dashDoc);
        Assert.True((await service.SaveScreenAsync(dashDoc)).IsSuccess);

        // Editar y guardar Menú principal después: MainMenuOverride debe conservar zpos "-2"
        var menuDoc = (await service.LoadScreenAsync(project, HudScreenCatalog.FindById("main_menu")!)).Value!;
        var eventPromo = menuDoc.Elements.Single(e => e.Id == "EventPromo");
        eventPromo.XPosRaw = "c140";
        eventPromo.CanvasX = 567;
        eventPromo.BoundsModifiedByUser = true;
        Assert.True((await service.SaveScreenAsync(menuDoc)).IsSuccess);

        var savedMenu = vdfParser.Parse(await File.ReadAllTextAsync(Path.Combine(rootDir, "resource", "ui", "mainmenuoverride.res")));
        Assert.Equal("-2", savedMenu.FirstRootBlock!.FindBlock("MainMenuOverride")!.GetPropertyValue("zpos"));
    }

    [Fact]
    public async Task StockTopBarHorizontalEdit_PreservesCollapsePinCorner_AndLeavesMainMenuStatSummaryAndLoadingDialogUntouched()
    {
        var project = CreateFullTemplateHudProject("StockHorizontalPlayHud", out var rootDir);
        var (service, vdfParser, resolver) = CreatePipeline();
        var modeSelector = HudScreenCatalog.FindById("mode_selector")!;

        var menuPath = Path.Combine(rootDir, "resource", "ui", "mainmenuoverride.res");
        var statPath = Path.Combine(rootDir, "resource", "ui", "statsummary.res");
        var loadingPath = Path.Combine(rootDir, "resource", "loadingdialog.res");
        var originalMenuText = await File.ReadAllTextAsync(menuPath);
        var originalStatText = await File.ReadAllTextAsync(statPath);
        var originalLoadingText = await File.ReadAllTextAsync(loadingPath);

        var doc = (await service.LoadScreenAsync(project, modeSelector)).Value!;
        Assert.True(MatchmakingTopBarSync.ApplyFindAGamePairBounds(doc, resolver, targetX: 520, targetY: 0));
        service.SyncContainerLayout(doc);
        Assert.True((await service.SaveScreenAsync(doc)).IsSuccess);

        var savedDash = vdfParser.Parse(await File.ReadAllTextAsync(Path.Combine(rootDir, "resource", "ui", "matchmakingdashboard.res")));
        var mmBlock = savedDash.FirstRootBlock!.FindBlock("MMDashboard")!;
        var topBarBlock = savedDash.FirstRootBlock!.FindBlock("TopBar")!;
        var findBlock = topBarBlock.FindBlock("FindAGameButton")!;

        Assert.Equal("-5", mmBlock.GetPropertyValue("ypos"));
        Assert.Equal("0", mmBlock.GetPropertyValue("collapsed_height"));
        Assert.Equal("35", mmBlock.GetPropertyValue("tall"));
        Assert.Equal("2", topBarBlock.GetPropertyValue("pinCorner"));
        Assert.Equal("1", topBarBlock.GetPropertyValue("autoResize"));
        Assert.Equal("3", findBlock.GetPropertyValue("pinCorner"));

        // Al permanecer en el borde superior (-5 px), mainmenuoverride.res, statsummary.res y loadingdialog.res no se modifican
        Assert.Equal(originalMenuText, await File.ReadAllTextAsync(menuPath));
        Assert.Equal(originalStatText, await File.ReadAllTextAsync(statPath));
        Assert.Equal(originalLoadingText, await File.ReadAllTextAsync(loadingPath));
    }

    [Fact]
    public void HudImportDiagnostics_ExcludesXbox360MenuFoldersFromNonStandardAlerts()
    {
        var hudRoot = Path.Combine(_tempRoot, "Xbox360StandardHud");
        Directory.CreateDirectory(Path.Combine(hudRoot, "resource", "ui", "build_menu"));
        Directory.CreateDirectory(Path.Combine(hudRoot, "resource", "ui", "build_menu_360"));
        Directory.CreateDirectory(Path.Combine(hudRoot, "resource", "ui", "disguise_menu"));
        Directory.CreateDirectory(Path.Combine(hudRoot, "resource", "ui", "disguise_menu_360"));
        File.WriteAllText(Path.Combine(hudRoot, "info.vdf"), "\"Xbox360StandardHud\"\n{\n\t\"ui_version\" \"3\"\n}\n");

        var reportStandardOnly = HudImportDiagnostics.InspectProject(hudRoot);
        Assert.Empty(reportStandardOnly.CustomSubfolders);
        Assert.DoesNotContain(reportStandardOnly.Notices, n => n.Code == "Import.CommunityFolders");

        // Una carpeta comunitaria real sigue reportándose correctamente
        Directory.CreateDirectory(Path.Combine(hudRoot, "resource", "ui", "custom_panels"));
        var reportWithCommunity = HudImportDiagnostics.InspectProject(hudRoot);
        Assert.Single(reportWithCommunity.CustomSubfolders, f => f == "resource/ui/custom_panels/");
        Assert.Contains(reportWithCommunity.Notices, n => n.Code == "Import.CommunityFolders");
    }
}
