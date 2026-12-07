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

public sealed class Phase23LoadingTeamAndChatTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase23LoadingTeamAndChatTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase23Tests_{Guid.NewGuid():N}");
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

    private StudioProject CreateProject(string name)
    {
        var dir = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(dir);
        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = name,
            Type = ProjectType.Hud,
            RootDirectory = dir,
            ProjectFilePath = Path.Combine(dir, $"{name}.tf2studio.json")
        };
    }

    [Fact]
    public void NewScreensCatalogEntries_ExistWithExpectedCategoriesAndRealTemplates()
    {
        var stats = HudScreenCatalog.FindById("loading_stats");
        var loading = HudScreenCatalog.FindById("loading_dialog");
        var team = HudScreenCatalog.FindById("team_menu");
        var chat = HudScreenCatalog.FindById("in_game_chat");

        Assert.NotNull(stats);
        Assert.Equal(HudScreenCatalog.MenuCategory, stats!.Category);
        Assert.Equal("resource/ui/statsummary.res", stats.RelativePath);

        Assert.NotNull(loading);
        Assert.Equal(HudScreenCatalog.MenuCategory, loading!.Category);
        Assert.Equal("resource/loadingdialog.res", loading.RelativePath);

        Assert.NotNull(team);
        Assert.Equal(HudScreenCatalog.MenuCategory, team!.Category);
        Assert.Equal("resource/ui/teammenu.res", team.RelativePath);

        Assert.NotNull(chat);
        Assert.Equal(HudScreenCatalog.InGameCategory, chat!.Category);
        Assert.Equal("resource/ui/basechat.res", chat.RelativePath);

        Assert.True(File.Exists(ResolveTemplateFile(stats.RelativePath)));
        Assert.True(File.Exists(ResolveTemplateFile(loading.RelativePath)));
        Assert.True(File.Exists(ResolveTemplateFile("resource/loadingdialognobanner.res")));
        Assert.True(File.Exists(ResolveTemplateFile(team.RelativePath)));
        Assert.True(File.Exists(ResolveTemplateFile(chat.RelativePath)));
    }

    [Fact]
    public async Task StatsSummaryAndTeamMenu_LoadSaveLosslessly_LockRootAndExposeFriendlyNames()
    {
        var project = CreateProject("StatsAndTeamHud");
        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(vdfParser, new VdfSerializer(), new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var statsDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("loading_stats")!)).Value!;
        var statsRoot = statsDoc.Elements.Single(e => e.Id == "TFStatsSummary");
        Assert.True(statsRoot.IsRootScreenLocked);
        Assert.False(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(statsRoot));

        var mapLabel = statsDoc.Elements.Single(e => e.Id == "MapLabel");
        Assert.Equal("Nombre del mapa", mapLabel.FriendlyName);
        mapLabel.FgColorRaw = "255 215 0 255";
        Assert.True((await hudService.SaveScreenAsync(statsDoc)).IsSuccess);

        var reparsedStats = vdfParser.Parse(await File.ReadAllTextAsync(statsDoc.FilePath));
        Assert.Equal("255 215 0 255", reparsedStats.FirstRootBlock!.FindBlock("MapLabel")!.GetPropertyValue("fgcolor_override"));

        var teamDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("team_menu")!)).Value!;
        var teamRoot = teamDoc.Elements.Single(e => e.Id == "team");
        Assert.True(teamRoot.IsRootScreenLocked);
        Assert.False(HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(teamRoot));

        var bluBtn = teamDoc.Elements.Single(e => e.Id == "teambutton0");
        Assert.Equal("Botón equipo BLU", bluBtn.FriendlyName);
        bluBtn.LabelText = "UNIRSE A BLU";
        Assert.True((await hudService.SaveScreenAsync(teamDoc)).IsSuccess);

        var reparsedTeam = vdfParser.Parse(await File.ReadAllTextAsync(teamDoc.FilePath));
        Assert.Equal("UNIRSE A BLU", reparsedTeam.FirstRootBlock!.FindBlock("teambutton0")!.GetPropertyValue("labelText"));
        Assert.NotNull(reparsedTeam.FirstRootBlock!.FindBlock("bluedoor"));
    }

    [Fact]
    public async Task LoadingDialog_LoadSaveLosslessly_UsesSiblingContainer_AndSyncsNoBannerVariant()
    {
        var project = CreateProject("LoadingHud");
        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(vdfParser, new VdfSerializer(), new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var loadingDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("loading_dialog")!)).Value!;
        var container = loadingDoc.Elements.Single(e => e.Id == "LoadingDialog");
        Assert.True(container.IsParentContainer);
        Assert.False(container.IsRootScreenLocked);

        var progress = loadingDoc.Elements.Single(e => e.Id == "progress");
        Assert.Equal("LoadingDialog", progress.ParentContainerId);
        Assert.Equal("Barra de progreso", progress.FriendlyName);

        var infoLabel = loadingDoc.Elements.Single(e => e.Id == "InfoLabel");
        infoLabel.LabelText = "Conectando al servidor...";
        infoLabel.FgColorRaw = "120 220 255 255";
        progress.BgColorRaw = "34 197 94 255";
        progress.BgColorModifiedByUser = true;

        Assert.True((await hudService.SaveScreenAsync(loadingDoc)).IsSuccess);

        var savedLoading = vdfParser.Parse(await File.ReadAllTextAsync(loadingDoc.FilePath));
        Assert.Equal("Conectando al servidor...", savedLoading.FirstRootBlock!.FindBlock("InfoLabel")!.GetPropertyValue("labelText"));
        Assert.Equal("34 197 94 255", savedLoading.FirstRootBlock!.FindBlock("progress")!.GetPropertyValue("bgcolor_override"));

        var noBannerPath = Path.Combine(project.RootDirectory, "resource", "loadingdialognobanner.res");
        Assert.True(File.Exists(noBannerPath));
        var savedNoBanner = vdfParser.Parse(await File.ReadAllTextAsync(noBannerPath));
        Assert.Equal("Conectando al servidor...", savedNoBanner.FirstRootBlock!.FindBlock("InfoLabel")!.GetPropertyValue("labelText"));
        Assert.Equal("34 197 94 255", savedNoBanner.FirstRootBlock!.FindBlock("progress")!.GetPropertyValue("bgcolor_override"));
        Assert.Equal("0", savedNoBanner.FirstRootBlock!.FindBlock("BannerAd")!.GetPropertyValue("visible"));
    }

    [Fact]
    public async Task BaseChat_LoadSaveLosslessly_HandlesUnquotedChatInputLineAndConditions()
    {
        var project = CreateProject("ChatHud");
        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(vdfParser, new VdfSerializer(), new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var chatDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("in_game_chat")!)).Value!;
        var hudChat = chatDoc.Elements.Single(e => e.Id == "HudChat");
        Assert.True(hudChat.IsParentContainer);
        Assert.Equal("Contenedor del chat", hudChat.FriendlyName);

        var history = chatDoc.Elements.Single(e => e.Id == "HudChatHistory");
        Assert.Equal("HudChat", history.ParentContainerId);
        Assert.Equal(10, history.ParentOffsetX, precision: 1);
        Assert.Equal(275, history.ParentOffsetY, precision: 1);

        var inputLine = chatDoc.Elements.Single(e => e.Id == "ChatInputLine");
        Assert.Null(inputLine.ParentContainerId);
        Assert.Equal(395, inputLine.CanvasY, precision: 1);

        hudChat.XPosRaw = "24";
        hudChat.BoundsModifiedByUser = true;
        history.Font = "HudFontSmallBold";
        history.FgColorRaw = "245 245 245 255";

        Assert.True((await hudService.SaveScreenAsync(chatDoc)).IsSuccess);

        var rawSaved = await File.ReadAllTextAsync(chatDoc.FilePath);
        Assert.Contains("[$X360]", rawSaved, StringComparison.Ordinal);

        var reparsedChat = vdfParser.Parse(rawSaved);
        var savedHudChat = reparsedChat.FirstRootBlock!.FindBlock("HudChat")!;
        Assert.Equal("24", savedHudChat.FindProperty("xpos")!.Value);
        Assert.Equal("HudFontSmallBold", reparsedChat.FirstRootBlock!.FindBlock("HudChatHistory")!.GetPropertyValue("font"));
        Assert.NotNull(reparsedChat.FirstRootBlock!.FindBlock("ChatInputLine"));
    }

    [Fact]
    public void LocalizationPreviewTokens_ResolveLoadingTeamAndChatPlaceholders()
    {
        var loc = new Tf2LocalizationService();
        Assert.Equal("2FORT", loc.ResolveText("%maplabel%"));
        Assert.Equal("CAPTURA LA BANDERA", loc.ResolveText("%gametype%"));
        Assert.Equal("Consejo de clase...", loc.ResolveText("%tip%"));
        Assert.Equal("Consejo de clase...", loc.ResolveText("%tiptext%"));
        Assert.Equal("[Equipo] Medic: ¡Listo!", loc.ResolveText("%chat%"));
    }

    [Fact]
    public async Task MainMenuActionButton_SerializesCExButtonAndSupportsAllSevenTf2Commands()
    {
        string[] expectedCommands =
        [
            "engine open_charinfo",
            "engine open_store",
            "OpenServerBrowser",
            "engine gamemenucommand OpenCreateMultiplayerGameDialog",
            "questlog",
            "OpenOptionsDialog",
            "engine opentf2options",
            "engine disconnect",
            "engine quit"
        ];
        Assert.Equal(expectedCommands, Tf2MenuActionCatalog.All.Select(a => a.CommandValue).ToArray());

        var project = CreateProject("MainMenuActionButtonHud");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        File.Copy(ResolveTemplateFile("resource/ui/mainmenuoverride.res"), Path.Combine(uiDir, "mainmenuoverride.res"), overwrite: true);

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(vdfParser, new VdfSerializer(), new HudScreenParser(vdfParser, new VguiLayoutResolver()));
        var menuDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("main_menu")!)).Value!;

        var actionButton = new HudVisualElement
        {
            Id = "TF2Studio_ActionButton_1",
            FieldName = "TF2Studio_ActionButton_1",
            ControlName = "CExButton",
            Kind = HudElementKind.ActionButton,
            XPosRaw = "120",
            YPosRaw = "210",
            WideRaw = "180",
            TallRaw = "34",
            CanvasX = 120,
            CanvasY = 210,
            CanvasWidth = 180,
            CanvasHeight = 34,
            Visible = true,
            Enabled = true,
            ZPos = 25,
            Alpha = 255,
            Font = "HudFontSmallBold",
            LabelText = "Inventario",
            CommandRaw = "engine open_charinfo",
            FgColorRaw = "235 226 202 255",
            BgColorRaw = "46 43 42 230",
            BgColorModifiedByUser = true,
            BoundsModifiedByUser = true,
            IsAddedByEditor = true
        };

        menuDoc.Elements.Add(actionButton);
        Assert.True((await hudService.SaveScreenAsync(menuDoc)).IsSuccess);

        var reloaded = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("main_menu")!)).Value!;
        var persisted = reloaded.Elements.Single(e => e.Id == "TF2Studio_ActionButton_1");
        Assert.Equal(HudElementKind.ActionButton, persisted.Kind);
        Assert.Equal("CExButton", persisted.ControlName);
        Assert.Equal("engine open_charinfo", persisted.CommandRaw);
        Assert.Equal("Inventario", persisted.LabelText);
        Assert.False(persisted.IsPositionLocked);
        Assert.False(persisted.IsRootScreenLocked);

        var savedVdf = vdfParser.Parse(await File.ReadAllTextAsync(menuDoc.FilePath));
        var btnBlock = savedVdf.FirstRootBlock!.FindBlock("TF2Studio_ActionButton_1")!;
        Assert.Equal("CExButton", btnBlock.GetPropertyValue("ControlName"));
        Assert.Equal("engine open_charinfo", btnBlock.GetPropertyValue("Command"));
        Assert.Equal("46 43 42 230", btnBlock.GetPropertyValue("defaultBgColor_override"));
        Assert.Equal("235 226 202 255", btnBlock.GetPropertyValue("defaultFgColor_override"));
        Assert.Equal("action_button", btnBlock.GetPropertyValue("tf2studio_shape"));

        // Proyectos con comandos heredados o incompatibles (incluyendo find_game / OpenMatchmakingLobby) se migran a comandos reales en MainMenuOverride
        Assert.Equal("OpenServerBrowser", Tf2MenuActionCatalog.NormalizeCommand("find_game"));
        Assert.Equal("OpenServerBrowser", Tf2MenuActionCatalog.NormalizeCommand("OpenMatchmakingLobby"));
        Assert.Equal("engine open_store", Tf2MenuActionCatalog.NormalizeCommand("OpenGeneralStoreDialog"));
        Assert.Equal("engine disconnect", Tf2MenuActionCatalog.NormalizeCommand("disconnect"));
        Assert.Equal("engine quit", Tf2MenuActionCatalog.NormalizeCommand("quit"));
        Assert.Equal("OpenOptionsDialog", Tf2MenuActionCatalog.NormalizeCommand("OpenOptionsDialog"));

        var legacy = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("main_menu")!)).Value!;
        var legacyBtn = legacy.Elements.Single(e => e.Id == "TF2Studio_ActionButton_1");
        legacyBtn.CommandRaw = "find_game";
        Assert.True((await hudService.SaveScreenAsync(legacy)).IsSuccess);
        var migrated = vdfParser.Parse(await File.ReadAllTextAsync(legacy.FilePath));
        Assert.Equal("OpenServerBrowser", migrated.FirstRootBlock!.FindBlock("TF2Studio_ActionButton_1")!.GetPropertyValue("Command"));
    }
}

