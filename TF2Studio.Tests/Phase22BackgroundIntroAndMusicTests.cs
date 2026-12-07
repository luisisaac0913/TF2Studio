using System.Buffers.Binary;
using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Materials;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.FileSystem;
using TF2Studio.Infrastructure.Persistence;

namespace TF2Studio.Tests;

public sealed class Phase22BackgroundIntroAndMusicTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase22BackgroundIntroAndMusicTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase22Tests_{Guid.NewGuid():N}");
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

    private StudioProject CreateProjectScaffold(string name = "TestHudPhase22")
    {
        var projectDir = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(Path.Combine(projectDir, "resource", "ui"));
        Directory.CreateDirectory(Path.Combine(projectDir, "scripts"));

        File.WriteAllText(
            Path.Combine(projectDir, "info.vdf"),
            $"\"{name}\"\n{{\n\t\"ui_version\" \"3\"\n}}\n",
            new UTF8Encoding(false));

        File.Copy(
            ResolveTemplateFile("resource/ui/mainmenuoverride.res"),
            Path.Combine(projectDir, "resource", "ui", "mainmenuoverride.res"),
            overwrite: true);

        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = name,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, $"{name}.tf2studio.json"),
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    private static RgbaImage CreateSampleImage(int width = 16, int height = 9)
    {
        var pixels = new byte[width * height * 4];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 40;
            pixels[i + 1] = 140;
            pixels[i + 2] = 220;
            pixels[i + 3] = 255;
        }

        return new RgbaImage(width, height, pixels);
    }

    private static byte[] CreateWavBytes(int sampleRate, int bitsPerSample, int channels, int frameCount)
    {
        var bytesPerSample = bitsPerSample / 8;
        var dataSize = frameCount * channels * bytesPerSample;
        var bytes = new byte[44 + dataSize];
        var span = bytes.AsSpan();

        Encoding.ASCII.GetBytes("RIFF", span[..4]);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..8], 36 + dataSize);
        Encoding.ASCII.GetBytes("WAVE", span[8..12]);

        Encoding.ASCII.GetBytes("fmt ", span[12..16]);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..20], 16);
        BinaryPrimitives.WriteUInt16LittleEndian(span[20..22], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(span[22..24], (ushort)channels);
        BinaryPrimitives.WriteInt32LittleEndian(span[24..28], sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(span[28..32], sampleRate * channels * bytesPerSample);
        BinaryPrimitives.WriteUInt16LittleEndian(span[32..34], (ushort)(channels * bytesPerSample));
        BinaryPrimitives.WriteUInt16LittleEndian(span[34..36], (ushort)bitsPerSample);

        Encoding.ASCII.GetBytes("data", span[36..40]);
        BinaryPrimitives.WriteInt32LittleEndian(span[40..44], dataSize);
        return bytes;
    }

    [Fact]
    public async Task MenuBackgroundService_GeneratesVtfPairs_UpdatesSeasonalBlocks_SyncsOpenMainMenu_AndRestoresClassic()
    {
        var project = CreateProjectScaffold();
        var vdfParser = new VdfParser();
        var vdfSerializer = new VdfSerializer();
        var hudService = new HudScreenService(vdfParser, vdfSerializer, new HudScreenParser(vdfParser, new VguiLayoutResolver()));
        var bgService = new MenuBackgroundService(vdfParser, vdfSerializer);

        var mainMenuDef = HudScreenCatalog.All.First(s => s.Id == "main_menu");
        var loadResult = await hudService.LoadScreenAsync(project, mainMenuDef);
        Assert.True(loadResult.IsSuccess);
        var openScreen = loadResult.Value!;

        var settings = new MenuMediaSettings
        {
            OverrideSeasonalBackgrounds = true
        };

        var applyResult = await bgService.ApplyAsync(project, settings, CreateSampleImage(), openScreen);
        Assert.True(applyResult.IsSuccess);
        Assert.Equal(MenuBackgroundService.DefaultSavedBackgroundRelativePath, settings.CustomBackgroundImagePath);

        foreach (var baseName in MenuBackgroundService.StandardBackgroundBaseNames)
        {
            var stdVtfPath = Path.Combine(project.RootDirectory, "materials", "console", $"{baseName}.vtf");
            var wideVtfPath = Path.Combine(project.RootDirectory, "materials", "console", $"{baseName}_widescreen.vtf");
            Assert.True(File.Exists(stdVtfPath), $"Falta {stdVtfPath}");
            Assert.True(File.Exists(wideVtfPath), $"Falta {wideVtfPath}");
            Assert.True(File.Exists(Path.Combine(project.RootDirectory, "materials", "console", $"{baseName}.vmt")));
            Assert.True(File.Exists(Path.Combine(project.RootDirectory, "materials", "console", $"{wideName(baseName)}.vmt")));
        }

        var decodedStd = VtfDecoder.Decode(await File.ReadAllBytesAsync(
            Path.Combine(project.RootDirectory, "materials", "console", "background01.vtf")));
        var decodedWide = VtfDecoder.Decode(await File.ReadAllBytesAsync(
            Path.Combine(project.RootDirectory, "materials", "console", "background01_widescreen.vtf")));
        Assert.Equal(1024, decodedStd.Width);
        Assert.Equal(1024, decodedStd.Height);
        Assert.Equal(2048, decodedWide.Width);
        Assert.Equal(1024, decodedWide.Height);

        // Simular guardar el lienzo de Menú principal después de cambiar el fondo en Proyecto
        var saveOpenResult = await hudService.SaveScreenAsync(openScreen);
        Assert.True(saveOpenResult.IsSuccess);

        var mainMenuAfterSave = vdfParser.Parse(
            await File.ReadAllTextAsync(Path.Combine(project.RootDirectory, "resource", "ui", "mainmenuoverride.res")));
        var bgAfterSave = mainMenuAfterSave.FirstRootBlock!.FindBlock("Background")!;
        Assert.Equal("1", bgAfterSave.GetPropertyValue("visible"));
        Assert.Equal(MenuBackgroundService.CustomBackgroundVguiRef, bgAfterSave.GetPropertyValue("image"));
        Assert.Equal(MenuBackgroundService.CustomBackgroundVguiRef, bgAfterSave.FindBlock("if_christmas_0")!.GetPropertyValue("image"));
        Assert.Equal(MenuBackgroundService.CustomBackgroundVguiRef, bgAfterSave.FindBlock("if_halloween_5")!.GetPropertyValue("image"));

        // Restaurar fondo clásico
        var restoreResult = await bgService.RestoreClassicBackgroundAsync(project, settings, openScreen);
        Assert.True(restoreResult.IsSuccess);
        Assert.Null(settings.CustomBackgroundImagePath);
        Assert.False(bgService.HasCustomBackgroundFiles(project));

        var saveAfterRestore = await hudService.SaveScreenAsync(openScreen);
        Assert.True(saveAfterRestore.IsSuccess);

        var mainMenuRestored = vdfParser.Parse(
            await File.ReadAllTextAsync(Path.Combine(project.RootDirectory, "resource", "ui", "mainmenuoverride.res")));
        var bgRestored = mainMenuRestored.FirstRootBlock!.FindBlock("Background")!;
        Assert.Equal("0", bgRestored.GetPropertyValue("visible"));
        Assert.Equal("../console/background_xmas2020_widescreen", bgRestored.FindBlock("if_christmas_0")!.GetPropertyValue("image"));

        static string wideName(string name) => $"{name}_widescreen";
    }

    [Fact]
    public async Task StartupAndMusicService_ManagesStartupVidsAndMenuMusic_Reversibly()
    {
        var project = CreateProjectScaffold();
        var service = new StartupAndMusicService(new Tf2AudioAssetService());
        var settings = new MenuMediaSettings { SkipStartupVideo = true };

        var skipResult = await service.ApplyStartupVideoAsync(project, settings);
        Assert.True(skipResult.IsSuccess);
        var startupVidsPath = Path.Combine(project.RootDirectory, "media", "startupvids.txt");
        Assert.True(File.Exists(startupVidsPath));
        Assert.Empty(await File.ReadAllTextAsync(startupVidsPath));

        var sourceBik = Path.Combine(_tempRoot, "Custom Intro.bik");
        await File.WriteAllBytesAsync(sourceBik, Encoding.ASCII.GetBytes("BIKiDUMMY"));
        settings.SkipStartupVideo = false;
        var customResult = await service.ApplyStartupVideoAsync(project, settings, sourceBik);
        Assert.True(customResult.IsSuccess);
        Assert.Equal("media/custom_intro.bik", settings.CustomStartupVideoPath);
        Assert.True(File.Exists(Path.Combine(project.RootDirectory, "media", "custom_intro.bik")));
        Assert.Contains("media/custom_intro.bik", await File.ReadAllTextAsync(startupVidsPath));

        settings.CustomStartupVideoPath = null;
        var revertVideoResult = await service.ApplyStartupVideoAsync(project, settings);
        Assert.True(revertVideoResult.IsSuccess);
        Assert.False(File.Exists(startupVidsPath));
        Assert.False(Directory.Exists(Path.Combine(project.RootDirectory, "media")));

        // Música MP3 primero (48000 Hz genera advertencia pero replica en los 33 slots), luego WAV, luego limpieza
        var sourceMp348k = Path.Combine(_tempRoot, "theme48k.mp3");
        // ID3v2 vacío + frame MPEG-1 Layer III 48000 Hz (FF FB E4 44)
        await File.WriteAllBytesAsync(sourceMp348k, [(byte)'I', (byte)'D', (byte)'3', 3, 0, 0, 0, 0, 0, 0, 0xFF, 0xFB, 0xE4, 0x44, 0x00]);
        var mp3Import = await service.ImportMenuMusicAsync(project, sourceMp348k);
        Assert.True(mp3Import.IsSuccess);
        Assert.Equal(StartupAndMusicService.GameStartupMp3RelativePath, mp3Import.Value!.PrimaryRelativePath);
        Assert.Equal(StartupAndMusicService.AllMenuMusicBasePaths.Count, mp3Import.Value.ImportedSlotsCount);
        Assert.Equal(48000, mp3Import.Value.SampleRate);
        Assert.Contains("44100 Hz", mp3Import.Value.WarningMessage);
        Assert.True(File.Exists(Path.Combine(project.RootDirectory, "sound", "ui", "gamestartup1.mp3")));
        Assert.True(File.Exists(Path.Combine(project.RootDirectory, "sound", "ui", "gamestartup29.mp3")));
        Assert.True(File.Exists(Path.Combine(project.RootDirectory, "sound", "ui", "holiday", "gamestartup_halloween.mp3")));

        // MP3 44100 Hz (FF FB 90 64) sin advertencia
        var mp3Ok = StartupAndMusicService.InspectMp3Bytes([0xFF, 0xFB, 0x90, 0x64, 0x00]);
        Assert.True(mp3Ok.IsValidMp3);
        Assert.Equal(44100, mp3Ok.SampleRate);
        Assert.True(mp3Ok.IsTf2Compatible);
        Assert.Null(mp3Ok.WarningMessage);

        // WAV real (0.5 s, 48000 Hz 24-bit): en Windows se transcodifica a MP3 44100 Hz en los 33 slots exactos del VPK
        var sourceWav = Path.Combine(_tempRoot, "theme_24bit.wav");
        await File.WriteAllBytesAsync(sourceWav, CreateWavBytes(48000, 24, 2, 24000));
        var wavImport = await service.ImportMenuMusicAsync(project, sourceWav);
        Assert.True(wavImport.IsSuccess);
        Assert.Equal(StartupAndMusicService.AllMenuMusicBasePaths.Count, wavImport.Value!.ImportedSlotsCount);

        if (OperatingSystem.IsWindows())
        {
            Assert.Equal(StartupAndMusicService.GameStartupMp3RelativePath, wavImport.Value.PrimaryRelativePath);
            Assert.Equal(StartupAndMusicService.RequiredTf2Mp3SampleRate, wavImport.Value.SampleRate);
            Assert.Null(wavImport.Value.WarningMessage);

            var primaryMp3 = Path.Combine(project.RootDirectory, "sound", "ui", "gamestartup1.mp3");
            Assert.True(File.Exists(primaryMp3));
            Assert.True(File.Exists(Path.Combine(project.RootDirectory, "sound", "ui", "gamestartup29.mp3")));
            Assert.True(File.Exists(Path.Combine(project.RootDirectory, "sound", "ui", "holiday", "gamestartup_soldier.mp3")));
            Assert.False(File.Exists(Path.Combine(project.RootDirectory, "sound", "ui", "gamestartup1.wav")));

            var transcodedCheck = StartupAndMusicService.InspectMp3File(primaryMp3);
            Assert.True(transcodedCheck.IsValidMp3);
            Assert.Equal(44100, transcodedCheck.SampleRate);
            Assert.True(transcodedCheck.IsTf2Compatible);
        }

        Assert.True(service.DeleteMenuMusicFiles(project));
        Assert.False(Directory.Exists(Path.Combine(project.RootDirectory, "sound", "ui")));
    }

    [Fact]
    public async Task HudScreenService_ExportAndInstall_CopyMenuMediaFolders_CleanOrphans_AndPersistJson()
    {
        var project = CreateProjectScaffold();
        var repo = new JsonProjectRepository(new AtomicFileWriter());
        var vdfParser = new VdfParser();
        var vdfSerializer = new VdfSerializer();
        var hudService = new HudScreenService(vdfParser, vdfSerializer, new HudScreenParser(vdfParser, new VguiLayoutResolver()));
        var bgService = new MenuBackgroundService(vdfParser, vdfSerializer);
        var mediaService = new StartupAndMusicService(new Tf2AudioAssetService());

        project.Extras ??= new ProjectExtrasConfig();
        project.Extras.MenuMedia = new MenuMediaSettings
        {
            CustomBackgroundImagePath = MenuBackgroundService.DefaultSavedBackgroundRelativePath,
            OverrideSeasonalBackgrounds = true,
            SkipStartupVideo = true,
            CustomMenuMusicPath = StartupAndMusicService.GameStartupMp3RelativePath
        };

        await bgService.ApplyAsync(project, project.Extras.MenuMedia, CreateSampleImage());
        await mediaService.ApplyStartupVideoAsync(project, project.Extras.MenuMedia);

        var sourceMp3 = Path.Combine(_tempRoot, "menu_theme.mp3");
        await File.WriteAllBytesAsync(sourceMp3, [0xFF, 0xFB, 0x90, 0x64, 0x00, 0x00]);
        var musicImport = await mediaService.ImportMenuMusicAsync(project, sourceMp3);
        Assert.True(musicImport.IsSuccess);

        var saveRepo = await repo.SaveAsync(project);
        Assert.True(saveRepo.IsSuccess);
        var loadedRepo = await repo.LoadAsync(project.ProjectFilePath);
        Assert.True(loadedRepo.IsSuccess);
        Assert.NotNull(loadedRepo.Value!.Extras);
        Assert.True(loadedRepo.Value.Extras!.MenuMedia.SkipStartupVideo);
        Assert.True(loadedRepo.Value.Extras.MenuMedia.OverrideSeasonalBackgrounds);
        Assert.Equal(StartupAndMusicService.GameStartupMp3RelativePath, loadedRepo.Value.Extras.MenuMedia.CustomMenuMusicPath);

        var exportParent = Path.Combine(_tempRoot, "Exports");
        var customDir = Path.Combine(_tempRoot, "tf", "custom");

        var exportResult = await hudService.ExportHudAsync(project, exportParent);
        Assert.True(exportResult.IsSuccess);
        Assert.True(File.Exists(Path.Combine(exportResult.Value!.OutputDirectory, "media", "startupvids.txt")));
        Assert.True(File.Exists(Path.Combine(exportResult.Value.OutputDirectory, "materials", "console", "background01_widescreen.vtf")));
        Assert.True(File.Exists(Path.Combine(exportResult.Value.OutputDirectory, "sound", "ui", "gamestartup1.mp3")));

        var installResult = await hudService.InstallToCustomAsync(project, customDir);
        Assert.True(installResult.IsSuccess);
        Assert.True(File.Exists(Path.Combine(installResult.Value!.InstalledDirectory, "media", "startupvids.txt")));
        Assert.True(File.Exists(Path.Combine(installResult.Value.InstalledDirectory, "materials", "console", "background_upward_widescreen.vtf")));
        Assert.True(File.Exists(Path.Combine(installResult.Value.InstalledDirectory, "sound", "ui", "gamestartup1.mp3")));
        Assert.True(File.Exists(Path.Combine(installResult.Value.InstalledDirectory, "sound", "ui", "gamestartup29.mp3")));
        Assert.True(File.Exists(Path.Combine(installResult.Value.InstalledDirectory, "sound", "ui", "holiday", "gamestartup_halloween.mp3")));

        // Limpiar en proyecto y reinstalar: tf/custom debe quedar sin archivos huérfanos
        await bgService.RestoreClassicBackgroundAsync(project, project.Extras.MenuMedia);
        project.Extras.MenuMedia.SkipStartupVideo = false;
        project.Extras.MenuMedia.CustomStartupVideoPath = null;
        await mediaService.ApplyStartupVideoAsync(project, project.Extras.MenuMedia);
        mediaService.DeleteMenuMusicFiles(project);

        var reinstallResult = await hudService.InstallToCustomAsync(project, customDir);
        Assert.True(reinstallResult.IsSuccess);
        Assert.False(File.Exists(Path.Combine(reinstallResult.Value!.InstalledDirectory, "media", "startupvids.txt")));
        Assert.False(File.Exists(Path.Combine(reinstallResult.Value.InstalledDirectory, "materials", "console", "background01_widescreen.vtf")));
        Assert.False(File.Exists(Path.Combine(reinstallResult.Value.InstalledDirectory, "sound", "ui", "gamestartup1.mp3")));
        Assert.False(File.Exists(Path.Combine(reinstallResult.Value.InstalledDirectory, "sound", "ui", "gamestartup29.mp3")));
        Assert.False(File.Exists(Path.Combine(reinstallResult.Value.InstalledDirectory, "sound", "ui", "holiday", "gamestartup_halloween.mp3")));
    }
}

