using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Localization;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Models.Services;

namespace TF2Studio.Tests;

public sealed class Phase28ExpansionAndScopeTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase28ExpansionAndScopeTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase28_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TF2Studio.slnx")) &&
                Directory.Exists(Path.Combine(current.FullName, "Templates", "DefaultTF2")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("No se pudo localizar la raíz del repositorio TF2Studio.");
    }

    private StudioProject CreateProjectWithTemplates(string name, out string rootDir)
    {
        var repoRoot = FindRepoRoot();
        rootDir = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(Path.Combine(rootDir, "resource", "ui"));
        Directory.CreateDirectory(Path.Combine(rootDir, "scripts"));

        File.Copy(
            Path.Combine(repoRoot, "Templates", "DefaultTF2", "resource", "ui", "spectator.res"),
            Path.Combine(rootDir, "resource", "ui", "spectator.res"),
            overwrite: true);

        File.Copy(
            Path.Combine(repoRoot, "Templates", "DefaultTF2", "resource", "ui", "hudmannvsmachinestatus.res"),
            Path.Combine(rootDir, "resource", "ui", "hudmannvsmachinestatus.res"),
            overwrite: true);

        File.Copy(
            Path.Combine(repoRoot, "Templates", "DefaultTF2", "scripts", "hudlayout.res"),
            Path.Combine(rootDir, "scripts", "hudlayout.res"),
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

    private static HudScreenService CreateHudService()
    {
        var vdfParser = new VdfParser();
        var parser = new HudScreenParser(vdfParser, new VguiLayoutResolver());
        return new HudScreenService(vdfParser, new VdfSerializer(), parser);
    }

    [Fact]
    public void Catalog_ContainsSpectatorAndMvmStatusUnderInGame()
    {
        var spectator = HudScreenCatalog.FindById("spectator");
        var mvm = HudScreenCatalog.FindById("mvm_status");

        Assert.NotNull(spectator);
        Assert.Equal("En partida", spectator!.Category);
        Assert.Equal("resource/ui/spectator.res", spectator.RelativePath);

        Assert.NotNull(mvm);
        Assert.Equal("En partida", mvm!.Category);
        Assert.Equal("resource/ui/hudmannvsmachinestatus.res", mvm.RelativePath);
        Assert.True(HudScreenParser.RequiresHudLayoutFile(mvm.RelativePath));
    }

    [Fact]
    public async Task Spectator_LoadsRealTemplate_ResolvesLocalizationAndSavesLosslessly()
    {
        var project = CreateProjectWithTemplates("SpectatorHud", out var rootDir);
        var service = CreateHudService();
        var screen = HudScreenCatalog.FindById("spectator")!;

        var loadResult = await service.LoadScreenAsync(project, screen);
        Assert.True(loadResult.IsSuccess, loadResult.ErrorMessage);

        var loaded = loadResult.Value!;
        var spectatorRoot = loaded.Elements.FirstOrDefault(e => e.Id.Equals("Spectator", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(spectatorRoot);
        Assert.True(spectatorRoot!.IsRootScreenLocked);

        var topBar = loaded.Elements.FirstOrDefault(e => e.Id.Equals("topbar", StringComparison.OrdinalIgnoreCase));
        var bottomBar = loaded.Elements.FirstOrDefault(e => e.Id.Equals("BottomBar", StringComparison.OrdinalIgnoreCase));
        var reinforcements = loaded.Elements.FirstOrDefault(e => e.Id.Equals("ReinforcementsLabel", StringComparison.OrdinalIgnoreCase));
        var tipLabel = loaded.Elements.FirstOrDefault(e => e.Id.Equals("TipLabel", StringComparison.OrdinalIgnoreCase));

        Assert.NotNull(topBar);
        Assert.NotNull(bottomBar);
        Assert.NotNull(reinforcements);
        Assert.NotNull(tipLabel);
        Assert.Equal("Tiempo de reaparición", reinforcements!.FriendlyName);

        var locService = new Tf2LocalizationService();
        Assert.Equal("Reaparición: 8 s", locService.ResolveText("#game_respawntime_in_secs"));
        Assert.Equal("Cambiar modo de cámara", locService.ResolveText("#TF_Spectator_SwitchCamMode"));
        Assert.Equal("Cambiando de misión...", locService.ResolveText("%servermessage%"));

        Assert.Equal(70, bottomBar!.CanvasHeight);
        Assert.Equal(600, reinforcements.CanvasWidth);

        service.ResolveLayoutForMode(loaded, useMinmode: true);
        Assert.Equal(300, reinforcements.CanvasWidth);
        Assert.Equal(3, reinforcements.CanvasY);

        service.ResolveLayoutForMode(loaded, useMinmode: false);
        Assert.Equal(70, bottomBar.CanvasHeight);
        reinforcements.FgColorRaw = "240 240 240 255";
        service.SyncElementToVdf(loaded, reinforcements);

        var saveResult = await service.SaveScreenAsync(loaded);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var savedText = await File.ReadAllTextAsync(Path.Combine(rootDir, "resource", "ui", "spectator.res"));
        Assert.Contains("[$WIN32]", savedText);
        Assert.Contains("[$X360]", savedText);
        Assert.Contains("\"tall_minmode\"", savedText);
        Assert.Contains("\"specgui\"", savedText);
        Assert.Contains("240 240 240 255", savedText);
    }

    [Fact]
    public async Task MannVsMachineStatus_LoadsHudLayoutContainerAndPreservesConditionalsAndPins()
    {
        var project = CreateProjectWithTemplates("MvmHud", out var rootDir);
        var service = CreateHudService();
        var screen = HudScreenCatalog.FindById("mvm_status")!;

        var loadResult = await service.LoadScreenAsync(project, screen);
        Assert.True(loadResult.IsSuccess, loadResult.ErrorMessage);

        var loaded = loadResult.Value!;
        var mvmContainer = loaded.HudLayoutContainer;
        var waveStatus = loaded.Elements.FirstOrDefault(e => e.Id.Equals("WaveStatusPanel", StringComparison.OrdinalIgnoreCase));
        var bossStatus = loaded.Elements.FirstOrDefault(e => e.Id.Equals("BossStatusPanel", StringComparison.OrdinalIgnoreCase));
        var warningSwoop = loaded.Elements.FirstOrDefault(e => e.Id.Equals("WarningSwoop", StringComparison.OrdinalIgnoreCase));

        Assert.NotNull(mvmContainer);
        Assert.Equal("HudMannVsMachineStatus", mvmContainer!.Id);
        Assert.True(mvmContainer.IsHudLayoutContainer);
        Assert.True(mvmContainer.IsParentContainer);
        Assert.Equal(854, mvmContainer.CanvasWidth);
        Assert.Equal(480, mvmContainer.CanvasHeight);

        Assert.NotNull(waveStatus);
        Assert.NotNull(bossStatus);
        Assert.NotNull(warningSwoop);
        Assert.Equal("WaveStatusPanel", bossStatus!.PinToSibling);
        Assert.False(warningSwoop!.Visible);

        waveStatus!.XPosRaw = "12";
        service.SyncElementToVdf(loaded, waveStatus);
        mvmContainer.YPosRaw = "2";
        Assert.True(service.SyncContainerLayout(loaded));

        var saveResult = await service.SaveScreenAsync(loaded);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var savedMvm = await File.ReadAllTextAsync(Path.Combine(rootDir, "resource", "ui", "hudmannvsmachinestatus.res"));
        var savedLayout = await File.ReadAllTextAsync(Path.Combine(rootDir, "scripts", "hudlayout.res"));

        Assert.Contains("\"ypos_minmode\"", savedMvm);
        Assert.Contains("// pixels inside the image", savedMvm);
        Assert.Contains("\"WaveStatusPanel\"", savedMvm);
        Assert.Contains("\"12\"", savedMvm);
        Assert.Contains("HudMannVsMachineStatus", savedLayout);
        Assert.Contains("PaintBackgroundType", savedLayout);
    }

    [Fact]
    public void ToolsMenu_DoesNotContainAiChatPlaceholder()
    {
        var repoRoot = FindRepoRoot();
        var xaml = File.ReadAllText(Path.Combine(repoRoot, "TF2Studio.App", "Views", "HudWorkspaceView.xaml"));
        var vm = File.ReadAllText(Path.Combine(repoRoot, "TF2Studio.App", "ViewModels", "HudWorkspaceViewModel.cs"));

        Assert.DoesNotContain("Chat IA", xaml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("OpenAiChatCommand", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("OpenAiChatAsync", vm, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StudioMdlCompilerService_DetectsExecutablesBuildsArgsAndValidatesQc()
    {
        var service = new StudioMdlCompilerService();

        var missing = service.DetectCompiler(Path.Combine(_tempRoot, "missing_tf2"));
        Assert.False(missing.IsFound);
        Assert.Contains("studiomdl.exe", missing.Message, StringComparison.OrdinalIgnoreCase);

        var tf2Root32 = Path.Combine(_tempRoot, "tf2_32");
        var tfDir32 = Path.Combine(tf2Root32, "tf");
        var binDir32 = Path.Combine(tf2Root32, "bin");
        Directory.CreateDirectory(tfDir32);
        Directory.CreateDirectory(binDir32);
        await File.WriteAllTextAsync(Path.Combine(tfDir32, "gameinfo.txt"), "\"GameInfo\" {}");
        var exe32 = Path.Combine(binDir32, "studiomdl.exe");
        await File.WriteAllTextAsync(exe32, "stub");

        var detected32 = service.DetectCompiler(tfDir32);
        Assert.True(detected32.IsFound);
        Assert.Equal(Path.GetFullPath(exe32), detected32.ExecutablePath);
        Assert.Equal(Path.GetFullPath(tfDir32), detected32.GameDirectory);

        var binDir64 = Path.Combine(tf2Root32, "bin", "x64");
        Directory.CreateDirectory(binDir64);
        var exe64 = Path.Combine(binDir64, "studiomdl.exe");
        await File.WriteAllTextAsync(exe64, "stub64");

        var detected64 = service.DetectCompiler(tfDir32);
        Assert.True(detected64.IsFound);
        Assert.Equal(Path.GetFullPath(exe64), detected64.ExecutablePath);
        Assert.Equal(Path.GetFullPath(tfDir32), service.ResolveGameDirectory(exe64));

        var qcDir = Path.Combine(_tempRoot, "model_src");
        Directory.CreateDirectory(qcDir);
        var qcPath = Path.Combine(qcDir, "custom_hat.qc");
        var qcContent = """
            $modelname "player/items/all_class/custom_hat.mdl"
            $body "body" "custom_hat.smd"
            $sequence "idle" "anims/idle.smd"
            """;
        await File.WriteAllTextAsync(qcPath, qcContent);

        Assert.Equal("player/items/all_class/custom_hat.mdl", StudioMdlCompilerService.ExtractModelNameFromQc(qcContent));
        var refs = StudioMdlCompilerService.ExtractReferencedMeshFiles(qcContent);
        Assert.Contains("custom_hat.smd", refs);
        Assert.Contains("anims/idle.smd", refs);

        var missingExeReq = new StudioMdlCompileRequest(qcPath, Path.Combine(_tempRoot, "nope.exe"), tfDir32);
        var missingExeVal = service.ValidateRequest(missingExeReq);
        Assert.True(missingExeVal.IsFailure);
        Assert.Equal("StudioMdl.ExecutableNotFound", missingExeVal.ErrorCode);

        var reqWithMissingMesh = new StudioMdlCompileRequest(qcPath, exe64, tfDir32);
        var warningVal = service.ValidateRequest(reqWithMissingMesh);
        Assert.True(warningVal.IsSuccess, warningVal.ErrorMessage);
        Assert.Equal(2, warningVal.Value!.Count);

        await File.WriteAllTextAsync(Path.Combine(qcDir, "custom_hat.smd"), "version 1");
        Directory.CreateDirectory(Path.Combine(qcDir, "anims"));
        await File.WriteAllTextAsync(Path.Combine(qcDir, "anims", "idle.smd"), "version 1");

        var cleanVal = service.ValidateRequest(reqWithMissingMesh);
        Assert.True(cleanVal.IsSuccess, cleanVal.ErrorMessage);
        Assert.Empty(cleanVal.Value!);

        var args = service.BuildArguments(reqWithMissingMesh);
        Assert.Equal(["-nop4", "-game", Path.GetFullPath(tfDir32), Path.GetFullPath(qcPath)], args);

        var preview = service.BuildCommandLinePreview(reqWithMissingMesh);
        Assert.Contains("-nop4 -game", preview);
        Assert.Contains("custom_hat.qc", preview);
    }
}
