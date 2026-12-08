using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.FileSystem;
using TF2Studio.Infrastructure.Persistence;

namespace TF2Studio.Tests;

public sealed class Phase31ButtonSoundsTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase31ButtonSoundsTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase31_{Guid.NewGuid():N}");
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
                Directory.Exists(Path.Combine(current.FullName, "TF2Studio.App")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("No se pudo localizar la raíz del repositorio TF2Studio.");
    }

    private StudioProject CreateHudProject(string name, out string rootDir)
    {
        rootDir = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(Path.Combine(rootDir, "resource", "ui"));
        File.WriteAllText(
            Path.Combine(rootDir, "info.vdf"),
            $"\"{name}\"\n{{\n\t\"ui_version\" \"3\"\n}}\n");

        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = name,
            Type = ProjectType.Hud,
            RootDirectory = rootDir,
            ProjectFilePath = Path.Combine(rootDir, $"{name}.tf2studio.json"),
            Extras = new ProjectExtrasConfig()
        };
    }

    [Fact]
    public async Task Tf2AudioAssetService_ImportsAutoConvertsAndDeletesButtonHoverAndClickSounds()
    {
        var project = CreateHudProject("ButtonAudioHud", out var rootDir);
        var service = new Tf2AudioAssetService();

        // Crear WAV de prueba a 48000 Hz PCM 16-bit (no nativo TF2) para verificar auto-conversión a 44100 Hz PCM 16-bit
        var samples48k = new short[4800];
        for (var i = 0; i < samples48k.Length; i++)
        {
            samples48k[i] = (short)(Math.Sin(2.0 * Math.PI * 520.0 * i / 48000.0) * 12000.0);
        }

        var sourceHoverPath = Path.Combine(_tempRoot, "hover_48k.wav");
        var sourceClickPath = Path.Combine(_tempRoot, "click_48k.wav");
        await File.WriteAllBytesAsync(sourceHoverPath, Tf2AudioAssetService.BuildPcm16WavBytes(samples48k, channels: 1, sampleRate: 48000));
        await File.WriteAllBytesAsync(sourceClickPath, Tf2AudioAssetService.BuildPcm16WavBytes(samples48k, channels: 1, sampleRate: 48000));

        var hoverResult = await service.ImportAudioAsync(project, sourceHoverPath, Tf2AudioSlot.ButtonHover, autoConvertIncompatibleWav: true);
        var clickResult = await service.ImportAudioAsync(project, sourceClickPath, Tf2AudioSlot.ButtonClick, autoConvertIncompatibleWav: true);

        Assert.True(hoverResult.IsSuccess, hoverResult.ErrorMessage);
        Assert.True(clickResult.IsSuccess, clickResult.ErrorMessage);
        Assert.True(hoverResult.Value!.IsTf2Compatible);
        Assert.True(clickResult.Value!.IsTf2Compatible);
        Assert.Equal(44100, hoverResult.Value.SampleRate);
        Assert.Equal(16, hoverResult.Value.BitsPerSample);

        var destHover = Path.Combine(rootDir, "sound", "ui", "buttonrollover.wav");
        var destClick = Path.Combine(rootDir, "sound", "ui", "buttonclick.wav");
        Assert.True(File.Exists(destHover));
        Assert.True(File.Exists(destClick));

        // Vista previa (Probar) genera WAV PCM 16-bit válido en memoria
        var previewHoverBytes = service.BuildPreviewWavBytes(await File.ReadAllBytesAsync(destHover), volume: 0.85, pitch: 100);
        Assert.True(previewHoverBytes.Length > 44);
        Assert.True(service.InspectBytes(previewHoverBytes).IsTf2Compatible);

        // Restaurar original elimina ambos .wav y limpia la carpeta sound/ui vacía
        Assert.True(service.DeleteProjectAudio(project, Tf2AudioSlot.ButtonHover));
        Assert.False(File.Exists(destHover));
        Assert.True(File.Exists(destClick));

        Assert.True(service.DeleteProjectAudio(project, Tf2AudioSlot.ButtonClick));
        Assert.False(File.Exists(destClick));
        Assert.False(Directory.Exists(Path.Combine(rootDir, "sound")));
    }

    [Fact]
    public async Task ButtonSounds_PersistInProjectJson_ExportToTfCustom_AndCleanUpOnRestore()
    {
        var project = CreateHudProject("PersistButtonSoundsHud", out var rootDir);
        var audioService = new Tf2AudioAssetService();

        var sourceWav = Path.Combine(_tempRoot, "ui_sfx.wav");
        var pcm44k = new short[2205];
        for (var i = 0; i < pcm44k.Length; i++)
        {
            pcm44k[i] = (short)(Math.Sin(2.0 * Math.PI * 660.0 * i / 44100.0) * 14000.0);
        }

        await File.WriteAllBytesAsync(sourceWav, Tf2AudioAssetService.BuildPcm16WavBytes(pcm44k, channels: 1, sampleRate: 44100));

        Assert.True((await audioService.ImportAudioAsync(project, sourceWav, Tf2AudioSlot.ButtonHover)).IsSuccess);
        Assert.True((await audioService.ImportAudioAsync(project, sourceWav, Tf2AudioSlot.ButtonClick)).IsSuccess);

        project.Extras!.Audio.ButtonHoverWavPath = Tf2AudioAssetService.ButtonHoverRelativePath;
        project.Extras.Audio.ButtonClickWavPath = Tf2AudioAssetService.ButtonClickRelativePath;

        var repo = new JsonProjectRepository(new AtomicFileWriter());
        Assert.True((await repo.SaveAsync(project)).IsSuccess);

        var reloadedResult = await repo.LoadAsync(project.ProjectFilePath);
        Assert.True(reloadedResult.IsSuccess, reloadedResult.ErrorMessage);
        Assert.Equal("sound/ui/buttonrollover.wav", reloadedResult.Value!.Extras?.Audio.ButtonHoverWavPath);
        Assert.Equal("sound/ui/buttonclick.wav", reloadedResult.Value.Extras?.Audio.ButtonClickWavPath);

        var customDir = Path.Combine(_tempRoot, "tf", "custom");
        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var install1 = await hudService.InstallToCustomAsync(project, customDir);
        Assert.True(install1.IsSuccess, install1.ErrorMessage);

        var installedHover = Path.Combine(customDir, project.Name, "sound", "ui", "buttonrollover.wav");
        var installedClick = Path.Combine(customDir, project.Name, "sound", "ui", "buttonclick.wav");
        Assert.True(File.Exists(installedHover));
        Assert.True(File.Exists(installedClick));

        // Restaurar original del Hover y volver a instalar -> elimina buttonrollover.wav de tf/custom/<hud>/sound/ui/
        Assert.True(audioService.DeleteProjectAudio(project, Tf2AudioSlot.ButtonHover));
        project.Extras.Audio.ButtonHoverWavPath = null;
        Assert.True((await repo.SaveAsync(project)).IsSuccess);

        var install2 = await hudService.InstallToCustomAsync(project, customDir);
        Assert.True(install2.IsSuccess, install2.ErrorMessage);
        Assert.False(File.Exists(installedHover));
        Assert.True(File.Exists(installedClick));
    }

    [Fact]
    public void ProjectExtrasWindow_EnforcesBomBwPaletteAndButtonSoundBindings()
    {
        var repoRoot = FindRepoRoot();
        var xamlPath = Path.Combine(repoRoot, "TF2Studio.App", "Views", "ProjectExtrasWindow.xaml");
        var controlsPath = Path.Combine(repoRoot, "TF2Studio.App", "Themes", "Controls.xaml");
        var vmPath = Path.Combine(repoRoot, "TF2Studio.App", "ViewModels", "ProjectExtrasViewModel.cs");

        foreach (var bomPath in new[] { xamlPath, controlsPath })
        {
            var bytes = File.ReadAllBytes(bomPath);
            Assert.True(
                bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
                $"{Path.GetFileName(bomPath)} debe guardar BOM UTF-8.");
        }

        var xaml = File.ReadAllText(xamlPath);
        var controls = File.ReadAllText(controlsPath);
        var vm = File.ReadAllText(vmPath);

        Assert.Contains("Opacity\" Value=\"0.38\"", controls, StringComparison.Ordinal);

        Assert.Contains("Sonidos globales de botones (Hover y Clic)", xaml, StringComparison.Ordinal);
        Assert.Contains("sv_pure 1", xaml, StringComparison.Ordinal);
        Assert.Contains("IsEnabled=\"{Binding HasHitsound}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("IsEnabled=\"{Binding HasKillsound}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("IsEnabled=\"{Binding CanPlayHitsoundPreview}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("IsEnabled=\"{Binding CanPlayKillsoundPreview}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("IsEnabled=\"{Binding CanPlayButtonHoverPreview}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("IsEnabled=\"{Binding CanPlayButtonClickPreview}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Opacity\" Value=\"0.45\"", xaml, StringComparison.Ordinal);
        Assert.Contains("BrowseButtonHoverCommand", xaml, StringComparison.Ordinal);
        Assert.Contains("PlayButtonHoverPreviewCommand", xaml, StringComparison.Ordinal);
        Assert.Contains("ClearButtonHoverCommand", xaml, StringComparison.Ordinal);
        Assert.Contains("BrowseButtonClickCommand", xaml, StringComparison.Ordinal);
        Assert.Contains("PlayButtonClickPreviewCommand", xaml, StringComparison.Ordinal);
        Assert.Contains("ClearButtonClickCommand", xaml, StringComparison.Ordinal);
        Assert.Contains("Restaurar original", xaml, StringComparison.Ordinal);

        Assert.Contains("Tf2AudioSlot.ButtonHover", vm, StringComparison.Ordinal);
        Assert.Contains("Tf2AudioSlot.ButtonClick", vm, StringComparison.Ordinal);
        Assert.Contains("CanPlayHitsoundPreview", vm, StringComparison.Ordinal);
        Assert.Contains("CanPlayKillsoundPreview", vm, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AudioAvailabilityAndDingalingCfg_HandlesCustomVpkFallbackAndExportsCvars()
    {
        var project = CreateHudProject("VpkFallbackAudioHud", out var rootDir);
        var service = new Tf2AudioAssetService();

        var vpkWav = Tf2AudioAssetService.BuildPcm16WavBytes(new short[2205], channels: 1, sampleRate: 44100);
        var customWav = Tf2AudioAssetService.BuildPcm16WavBytes(Enumerable.Repeat((short)500, 2205).ToArray(), channels: 1, sampleRate: 44100);
        var customSourcePath = Path.Combine(_tempRoot, "custom_hit.wav");
        await File.WriteAllBytesAsync(customSourcePath, customWav);

        // Sin .wav personalizado ni carpeta TF2: HasCustomSound = false y CanPlayPreview = false
        Assert.False(service.HasCustomProjectAudio(project, Tf2AudioSlot.Hitsound));
        Assert.False(service.HasCustomProjectAudio(project, Tf2AudioSlot.ButtonHover));
        Assert.False(service.CanPlayPreview(project, Tf2AudioSlot.Hitsound, tfDirectory: null));
        Assert.False(service.CanPlayPreview(project, Tf2AudioSlot.ButtonHover, tfDirectory: null));

        // Con carpeta TF2 y tf2_sound_misc_dir.vpk presente: CanPlayPreview = true y extrae del VPK
        var fakeTfDir = Path.Combine(_tempRoot, "tf");
        Directory.CreateDirectory(fakeTfDir);
        await File.WriteAllBytesAsync(Path.Combine(fakeTfDir, Tf2AudioAssetService.SoundMiscVpkFileName), [0x34, 0x12, 0xAA, 0x55]);

        Assert.True(service.CanPlayPreview(
            project,
            Tf2AudioSlot.ButtonClick,
            fakeTfDir,
            (vpkPath, rel) => rel == Tf2AudioAssetService.ButtonClickRelativePath ? vpkWav : null));
        Assert.False(service.CanPlayPreview(
            project,
            Tf2AudioSlot.ButtonHover,
            fakeTfDir,
            (_, _) => null));

        var resolvedFromVpk = service.ResolveAudioBytesForPreview(
            project,
            Tf2AudioSlot.Hitsound,
            fakeTfDir,
            (vpkPath, rel) => rel == Tf2AudioAssetService.HitsoundRelativePath ? vpkWav : null);
        Assert.Equal(vpkWav, resolvedFromVpk);

        // Importar custom hitsound: HasCustomProjectAudio = true, CanPlayPreview = true incluso sin TF2, y prioriza custom sobre VPK
        Assert.True((await service.ImportAudioAsync(project, customSourcePath, Tf2AudioSlot.Hitsound)).IsSuccess);
        Assert.True(service.HasCustomProjectAudio(project, Tf2AudioSlot.Hitsound));
        Assert.True(service.CanPlayPreview(project, Tf2AudioSlot.Hitsound, tfDirectory: null));

        var resolvedCustom = service.ResolveAudioBytesForPreview(
            project,
            Tf2AudioSlot.Hitsound,
            fakeTfDir,
            (_, _) => vpkWav);
        Assert.Equal(customWav, resolvedCustom);

        // Verificar tf2studio_base.cfg (tf_dingalingaling "1" y tf_dingalingaling_lasthit "1") y export limpio
        var cfgService = new Tf2CfgGeneratorService();
        var config = new ProjectExtrasConfig();
        config.Audio.HitsoundEnabled = true;
        config.Audio.KillsoundEnabled = true;
        config.Audio.HitsoundWavPath = Tf2AudioAssetService.HitsoundRelativePath;

        var cfgResult = await cfgService.GenerateAllAsync(project, config);
        Assert.True(cfgResult.IsSuccess, cfgResult.ErrorMessage);

        var baseCfg = await File.ReadAllTextAsync(Path.Combine(rootDir, "cfg", "tf2studio_base.cfg"));
        Assert.Contains("tf_dingalingaling \"1\"", baseCfg, StringComparison.Ordinal);
        Assert.Contains("tf_dingalingaling_lasthit \"1\"", baseCfg, StringComparison.Ordinal);

        var exportedHitInspection = service.InspectFile(Path.Combine(rootDir, "sound", "ui", "hitsound.wav"));
        Assert.True(exportedHitInspection.IsTf2Compatible);
        Assert.Equal(16, exportedHitInspection.BitsPerSample);
    }
}

