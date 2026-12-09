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

public sealed class Phase40ScoreboardAndPlayerClassTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase40ScoreboardAndPlayerClassTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase40Tests_{Guid.NewGuid():N}");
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

    private StudioProject CreateHudProject(string name)
    {
        var root = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(root);
        return new StudioProject
        {
            Name = name,
            Type = ProjectType.Hud,
            RootDirectory = root,
            ProjectFilePath = Path.Combine(root, $"{name}.tf2studio.json")
        };
    }

    [Fact]
    public void Catalog_IncludesScoreboardAndPlayerClassInGameScreens()
    {
        var scoreboard = HudScreenCatalog.FindById("scoreboard");
        Assert.NotNull(scoreboard);
        Assert.Equal(HudScreenCatalog.InGameCategory, scoreboard!.Category);
        Assert.Equal("resource/ui/scoreboard.res", scoreboard.RelativePath);

        var playerClass = HudScreenCatalog.FindById("player_class");
        Assert.NotNull(playerClass);
        Assert.Equal(HudScreenCatalog.InGameCategory, playerClass!.Category);
        Assert.Equal("resource/ui/hudplayerclass.res", playerClass.RelativePath);
    }

    [Fact]
    public async Task Scoreboard_ParsesMockPlayerLists_Localization_AndSavesLosslessPreservingIfMvm()
    {
        var project = CreateHudProject("ScoreboardHud");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        var scoreboardPath = Path.Combine(uiDir, "scoreboard.res");
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "scoreboard.res")), scoreboardPath, overwrite: true);

        var vdfParser = new VdfParser();
        var layoutResolver = new VguiLayoutResolver();
        var screenService = new HudScreenService(vdfParser, new VdfSerializer(), new HudScreenParser(vdfParser, layoutResolver));
        var def = HudScreenCatalog.FindById("scoreboard")!;

        var loadResult = await screenService.LoadScreenAsync(project, def);
        Assert.True(loadResult.IsSuccess, loadResult.ErrorMessage);
        var doc = loadResult.Value!;

        var scores = doc.Elements.Single(e => e.Id == "scores");
        var mainBg = doc.Elements.Single(e => e.Id == "MainBG");
        var shadedBar = doc.Elements.Single(e => e.Id == "ShadedBar");
        var blueTeamLabel = doc.Elements.Single(e => e.Id == "BlueTeamLabel");
        var redTeamLabel = doc.Elements.Single(e => e.Id == "RedTeamLabel");
        var blueTeamScore = doc.Elements.Single(e => e.Id == "BlueTeamScore");
        var redTeamScore = doc.Elements.Single(e => e.Id == "RedTeamScore");
        var serverLabel = doc.Elements.Single(e => e.Id == "ServerLabel");
        var mapName = doc.Elements.Single(e => e.Id == "MapName");
        var blueList = doc.Elements.Single(e => e.Id == "BluePlayerList");
        var redList = doc.Elements.Single(e => e.Id == "RedPlayerList");
        var localStats = doc.Elements.Single(e => e.Id == "LocalPlayerStatsPanel");
        var localDuel = doc.Elements.Single(e => e.Id == "LocalPlayerDuelStatsPanel");

        Assert.True(scores.IsParentContainer);
        Assert.NotNull(localDuel);
        Assert.True(HudPreviewVisibilityPolicy.ResolveCanvasZPos(scores, scores.ZPos) <
                    HudPreviewVisibilityPolicy.ResolveCanvasZPos(shadedBar, shadedBar.ZPos));
        Assert.True(HudPreviewVisibilityPolicy.ResolveCanvasZPos(scores, scores.ZPos) <
                    HudPreviewVisibilityPolicy.ResolveCanvasZPos(mainBg, mainBg.ZPos));

        // Vistas previas realistas para listas BLU/RED
        Assert.Contains(blueList.SubElements, s => s.LabelText?.Contains("EQUIPO BLU", StringComparison.Ordinal) == true);
        Assert.Contains(blueList.SubElements, s => s.LabelText?.Contains("ms", StringComparison.Ordinal) == true);
        Assert.Contains(redList.SubElements, s => s.LabelText?.Contains("EQUIPO RED", StringComparison.Ordinal) == true);
        Assert.Contains(redList.SubElements, s => s.LabelText?.Contains("ms", StringComparison.Ordinal) == true);

        // Capacidades de SectionedListPanel e ImagePanel fillcolor (ShadedBar)
        var blueListCaps = blueList.GetCapabilities();
        Assert.False(blueListCaps.SupportsText);
        Assert.True(blueListCaps.SupportsFont);
        Assert.True(blueListCaps.SupportsForegroundColor);
        Assert.True(blueListCaps.SupportsBackgroundColor);
        Assert.True(blueListCaps.SupportsBorder);
        Assert.True(shadedBar.GetCapabilities().SupportsBackgroundColor);

        // Traducción / tokens de ejemplo para LocalPlayerStatsPanel
        var loc = new Tf2LocalizationService();
        Assert.Equal("Bajas:", loc.ResolveText("#TF_ScoreBoard_KillsLabel"));
        Assert.Equal("24", loc.ResolveText("%kills%"));
        Assert.Equal("TIEMPO:", loc.ResolveText("#Scoreboard_TimeLeftLabel"));
        Assert.NotEmpty(localStats.SubElements);

        // Editar elementos clave del marcador (incluyendo visibilidad, colores, fuente, borde y fillcolor)
        blueTeamLabel.Visible = true;
        redTeamLabel.Visible = true;
        blueTeamScore.FgColorRaw = "180 220 255 255";
        redTeamScore.FgColorRaw = "255 180 180 255";
        serverLabel.Visible = true;
        mapName.FgColorRaw = "255 255 255 255";

        blueList.FgColorRaw = "200 230 255 255";
        blueList.Font = "ScoreboardMediumSmall";
        blueList.BorderName = "TFThinLineBorder";
        blueList.BorderModifiedByUser = true;
        blueList.PaintBorder = true;

        redList.BgColorRaw = "35 16 16 160";
        redList.BgColorModifiedByUser = true;

        shadedBar.BgColorRaw = "18 22 30 210";
        shadedBar.FillColorRaw = "18 22 30 210";
        shadedBar.BgColorModifiedByUser = true;

        mainBg.BorderName = "TFFatLineBorderOpaque";
        mainBg.BorderModifiedByUser = true;
        mainBg.PaintBorder = true;

        var saveResult = await screenService.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var savedRaw = await File.ReadAllTextAsync(scoreboardPath);
        var reparsedRoot = vdfParser.Parse(savedRaw).FirstRootBlock!;

        // BluePlayerList y RedPlayerList conservan subclaves de SectionedListPanel e if_mvm + comentario show_columns
        var savedBlueList = reparsedRoot.FindBlock("BluePlayerList")!;
        Assert.Equal("18", savedBlueList.GetPropertyValue("linespacing"));
        Assert.Equal("5", savedBlueList.GetPropertyValue("linegap"));
        Assert.Equal("3", savedBlueList.GetPropertyValue("autoresize"));
        Assert.Equal("200 230 255 255", savedBlueList.GetPropertyValue("fgcolor"));
        Assert.Equal("ScoreboardMediumSmall", savedBlueList.GetPropertyValue("font"));
        Assert.Equal("TFThinLineBorder", savedBlueList.GetPropertyValue("border"));
        Assert.NotNull(savedBlueList.FindBlock("if_mvm"));
        Assert.Equal("0", savedBlueList.FindBlock("if_mvm")!.GetPropertyValue("visible"));
        Assert.Contains("//\"show_columns\"\t\"1\"", savedRaw);

        var savedRedList = reparsedRoot.FindBlock("RedPlayerList")!;
        Assert.Equal("35 16 16 160", savedRedList.GetPropertyValue("bgcolor_override"));
        Assert.NotNull(savedRedList.FindBlock("if_mvm"));

        // MainBG, MvMScoreboard y ServerLabel conservan if_mvm
        var savedMainBg = reparsedRoot.FindBlock("MainBG")!;
        Assert.Equal("TFFatLineBorderOpaque", savedMainBg.GetPropertyValue("border"));
        Assert.Equal("0", savedMainBg.FindBlock("if_mvm")!.GetPropertyValue("ypos"));
        Assert.Equal("448", savedMainBg.FindBlock("if_mvm")!.GetPropertyValue("tall"));

        var savedServerLabel = reparsedRoot.FindBlock("ServerLabel")!;
        Assert.Equal("1", savedServerLabel.GetPropertyValue("visible"));
        Assert.Equal("1", savedServerLabel.FindBlock("if_mvm")!.GetPropertyValue("visible"));

        var savedShadedBar = reparsedRoot.FindBlock("ShadedBar")!;
        Assert.Equal("18 22 30 210", savedShadedBar.GetPropertyValue("fillcolor"));
        Assert.Null(savedShadedBar.FindProperty("bgcolor_override"));

        var savedMvmScoreboard = reparsedRoot.FindBlock("MvMScoreboard")!;
        Assert.Equal("1", savedMvmScoreboard.FindBlock("if_mvm")!.GetPropertyValue("visible"));
    }

    [Fact]
    public async Task CfgGenerator_EmitsUsePlayerModelPortrait_OnPreviewSaveAndClone()
    {
        var project = CreateHudProject("PortraitCfgHud");
        var cfgService = new Tf2CfgGeneratorService();

        var config = new ProjectExtrasConfig();
        Assert.True(config.Visual.UsePlayerModelPortrait);

        var defaultCfg = cfgService.BuildBaseCfg(config);
        Assert.Contains("cl_hud_playerclass_use_playermodel \"1\"", defaultCfg, StringComparison.Ordinal);

        config.Visual.UsePlayerModelPortrait = false;
        var cloned = config.Clone();
        Assert.False(cloned.Visual.UsePlayerModelPortrait);

        var previewFiles = cfgService.BuildPreviewFiles(config);
        Assert.Contains("cl_hud_playerclass_use_playermodel \"0\"", previewFiles["cfg/tf2studio_base.cfg"], StringComparison.Ordinal);

        var applyResult = await cfgService.GenerateAllAsync(project, config);
        Assert.True(applyResult.IsSuccess, applyResult.ErrorMessage);

        var baseCfgPath = Path.Combine(project.RootDirectory, "cfg", "tf2studio_base.cfg");
        var writtenBaseCfg = await File.ReadAllTextAsync(baseCfgPath);
        Assert.Contains("cl_hud_playerclass_use_playermodel \"0\"", writtenBaseCfg, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HudPlayerClass_Parses2DAnd3DPanel_PreservesCustomClassData_AndWritesLocalCoordsWhenBoundedWithoutProportional()
    {
        var project = CreateHudProject("PlayerClassHud");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        var playerClassPath = Path.Combine(uiDir, "hudplayerclass.res");
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "hudplayerclass.res")), playerClassPath, overwrite: true);

        var vdfParser = new VdfParser();
        var serializer = new VdfSerializer();
        var layoutResolver = new VguiLayoutResolver();
        var screenService = new HudScreenService(vdfParser, serializer, new HudScreenParser(vdfParser, layoutResolver));
        var def = HudScreenCatalog.FindById("player_class")!;

        var load = await screenService.LoadScreenAsync(project, def);
        Assert.True(load.IsSuccess, load.ErrorMessage);
        var doc = load.Value!;

        var container = doc.Elements.Single(e => e.Id == "HudPlayerClass");
        var portrait2D = doc.Elements.Single(e => e.Id == "PlayerStatusClassImage");
        var model3D = doc.Elements.Single(e => e.Id == "classmodelpanel");

        Assert.True(container.IsParentContainer);
        Assert.Equal("HudPlayerClass", portrait2D.ParentContainerId);
        Assert.Equal("HudPlayerClass", model3D.ParentContainerId);
        Assert.Contains(model3D.SubElements, s => s.LabelText == "3D");
        Assert.Contains(model3D.SubElements, s => string.Equals(s.Image, "../hud/class_scoutred", StringComparison.OrdinalIgnoreCase));

        // Caso 2: contenedor HudPlayerClass acotado sin proportionaltoparent "1" en hijos ->
        // guardar PlayerStatusClassImage o classmodelpanel debe escribir enteros locales (sin c/r relativos).
        const string boundedVdf = """
            "Resource/UI/HudPlayerClass.res"
            {
            	"HudPlayerClass"
            	{
            		"ControlName"	"EditablePanel"
            		"fieldName"		"HudPlayerClass"
            		"xpos"			"20"
            		"ypos"			"240"
            		"zpos"			"1"
            		"wide"			"220"
            		"tall"			"220"
            		"visible"		"1"
            		"enabled"		"1"
            	}
            	"PlayerStatusClassImage"
            	{
            		"ControlName"	"CTFClassImage"
            		"fieldName"		"PlayerStatusClassImage"
            		"xpos"			"25"	[$WIN32]
            		"ypos"			"r88"	[$WIN32]
            		"xpos"			"57"	[$X360]
            		"ypos"			"r110"	[$X360]
            		"zpos"			"2"
            		"wide"			"75"
            		"tall"			"75"
            		"visible"		"1"
            		"enabled"		"1"
            		"image"			"../hud/class_scoutred"
            		"scaleImage"	"1"
            	}
            	"classmodelpanel"
            	{
            		"ControlName"	"CTFPlayerModelPanel"
            		"fieldName"		"classmodelpanel"
            		"xpos"			"0"	[$WIN32]
            		"ypos"			"r214"	[$WIN32]
            		"zpos"			"2"
            		"wide"			"100"
            		"tall"			"200"
            		"visible"		"1"
            		"enabled"		"1"
            		"model"
            		{
            			"angles_y"	"172"
            		}
            		"customclassdata"
            		{
            			"Scout"
            			{
            				"fov"	"25"
            			}
            		}
            	}
            }
            """;
        await File.WriteAllTextAsync(playerClassPath, boundedVdf, new UTF8Encoding(false));

        var boundedLoad = await screenService.LoadScreenAsync(project, def);
        Assert.True(boundedLoad.IsSuccess, boundedLoad.ErrorMessage);
        var boundedDoc = boundedLoad.Value!;

        var bounded2D = boundedDoc.Elements.Single(e => e.Id == "PlayerStatusClassImage");
        var bounded3D = boundedDoc.Elements.Single(e => e.Id == "classmodelpanel");

        Assert.False(HudAnchorCalculator.CanChildUseRelativeAnchors(bounded2D, 854, 480));
        Assert.False(HudAnchorCalculator.CanChildUseRelativeAnchors(bounded3D, 854, 480));

        // Simular que quedaron tokens r/c antes de sincronizar dentro de un contenedor acotado
        bounded2D.CanvasX = 20 + 35;
        bounded2D.CanvasY = 240 + 120;
        bounded2D.XPosRaw = "c-10";
        bounded2D.YPosRaw = "r90";
        bounded2D.BoundsModifiedByUser = true;

        bounded3D.CanvasX = 20 + 10;
        bounded3D.CanvasY = 240 + 12;
        bounded3D.XPosRaw = "10";
        bounded3D.YPosRaw = "r208";
        bounded3D.BoundsModifiedByUser = true;

        var boundedSave = await screenService.SaveScreenAsync(boundedDoc);
        Assert.True(boundedSave.IsSuccess, boundedSave.ErrorMessage);

        var savedBoundedRoot = vdfParser.Parse(await File.ReadAllTextAsync(playerClassPath)).FirstRootBlock!;
        var saved2D = savedBoundedRoot.FindBlock("PlayerStatusClassImage")!;
        var saved3D = savedBoundedRoot.FindBlock("classmodelpanel")!;

        Assert.Equal("35", saved2D.GetPropertyValue("xpos"));
        Assert.Equal("120", saved2D.GetPropertyValue("ypos"));
        Assert.Equal("10", saved3D.GetPropertyValue("xpos"));
        Assert.Equal("12", saved3D.GetPropertyValue("ypos"));

        // Subbloques 3D intactos y condición [$X360] preservada
        Assert.NotNull(saved3D.FindBlock("model"));
        Assert.Equal("25", saved3D.FindBlock("customclassdata")?.FindBlock("Scout")?.GetPropertyValue("fov"));
        Assert.Contains("[$X360]", await File.ReadAllTextAsync(playerClassPath), StringComparison.Ordinal);
    }
}
