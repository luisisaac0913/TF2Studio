using Microsoft.Extensions.Logging.Abstractions;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.FileSystem;
using TF2Studio.Infrastructure.Logging;
using TF2Studio.Infrastructure.Persistence;
using TF2Studio.Infrastructure.Services;
using TF2Studio.Infrastructure.Templates;

namespace TF2Studio.Tests;

public sealed class Phase6ExportAndColorTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase6ExportAndColorTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase6Tests_{Guid.NewGuid():N}");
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
    public void HudColor_ConvertsBetweenTf2RgbaAndHexAndClientScheme()
    {
        Assert.True(HudColor.TryParseRgba("235 226 202 255", out var tanLight));
        Assert.Equal(235, tanLight.R);
        Assert.Equal(226, tanLight.G);
        Assert.Equal(202, tanLight.B);
        Assert.Equal(255, tanLight.A);
        Assert.Equal("235 226 202 255", tanLight.ToRgbaString());
        Assert.Equal("#FFEBE2CA", tanLight.ToHexString());

        Assert.True(HudColor.TryParseRgba("255 133 0", out var threePart));
        Assert.Equal(255, threePart.A);

        Assert.True(HudColor.TryParseHex("#80FF0040", out var fromHex));
        Assert.Equal("255 0 64 128", fromHex.ToRgbaString());

        var schemeParser = new VdfParser();
        var schemeDoc = schemeParser.Parse("""
            Scheme
            {
                Colors
                {
                    "TanLight" "235 226 202 255"
                    "Blank" "0 0 0 0"
                }
            }
            """);

        var schemeService = new ClientSchemeService();
        Assert.Equal(tanLight, schemeService.ResolveColor(schemeDoc, "TanLight"));
        Assert.Equal(new HudColor(0, 0, 0, 0), schemeService.ResolveColor(schemeDoc, "Blank"));
    }

    [Fact]
    public async Task ValidateHudForExport_ChecksInfoVdfAndReportsGifWarning()
    {
        var hudService = CreateHudScreenService();
        var projectDir = Path.Combine(_tempRoot, "InvalidHud");
        Directory.CreateDirectory(Path.Combine(projectDir, "resource", "ui"));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "InvalidHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "InvalidHud.tf2studio.json")
        };

        var missingInfo = await hudService.ValidateHudForExportAsync(project);
        Assert.False(missingInfo.IsValid);

        await File.WriteAllTextAsync(Path.Combine(projectDir, "info.vdf"), "\"InvalidHud\"\n{\n\t\"ui_version\"\t\"2\"\n}\n");
        var wrongVersion = await hudService.ValidateHudForExportAsync(project);
        Assert.False(wrongVersion.IsValid);

        await File.WriteAllTextAsync(Path.Combine(projectDir, "info.vdf"), "\"InvalidHud\"\n{\n\t\"ui_version\"\t\"3\"\n}\n");
        var gifPath = Path.Combine(projectDir, "materials", "vgui", "custom", "anim.gif");
        Directory.CreateDirectory(Path.GetDirectoryName(gifPath)!);
        await File.WriteAllBytesAsync(gifPath, [0x47, 0x49, 0x46, 0x38, 0x39, 0x61]);

        var validWithGif = await hudService.ValidateHudForExportAsync(project);
        Assert.True(validWithGif.IsValid);
        Assert.Single(validWithGif.Warnings);
        Assert.Contains(".vtf", validWithGif.Warnings[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task InstallToCustom_CreatesBackupBeforeOverwrite_DetectsConflicts_AndUninstalls()
    {
        var hudService = CreateHudScreenService();
        var projectDir = Path.Combine(_tempRoot, "MiCustomHud");
        var templateProvider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [AppContext.BaseDirectory]);

        var populated = await templateProvider.PopulateHudTemplateAsync(projectDir, "MiCustomHud");
        Assert.True(populated.IsSuccess);

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "MiCustomHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "MiCustomHud.tf2studio.json")
        };
        await File.WriteAllTextAsync(project.ProjectFilePath, "{}");

        var customDir = Path.Combine(_tempRoot, "tf", "custom");
        Directory.CreateDirectory(customDir);

        // Otro HUD instalado en tf/custom + una carpeta no-HUD
        var otherHudDir = Path.Combine(customDir, "toonhud");
        Directory.CreateDirectory(otherHudDir);
        await File.WriteAllTextAsync(Path.Combine(otherHudDir, "info.vdf"), "\"toonhud\"\n{\n\t\"ui_version\"\t\"3\"\n}\n");
        Directory.CreateDirectory(Path.Combine(customDir, "sound_mod"));

        var conflicts = hudService.DetectConflictingCustomHuds(customDir, "MiCustomHud");
        Assert.Single(conflicts);
        Assert.Equal("toonhud", conflicts[0]);

        // Instalación previa con mismo nombre para probar respaldo automático
        var existingInstall = Path.Combine(customDir, "MiCustomHud");
        Directory.CreateDirectory(existingInstall);
        await File.WriteAllTextAsync(Path.Combine(existingInstall, "legacy_marker.txt"), "old-version");

        var installResult = await hudService.InstallToCustomAsync(project, customDir);
        Assert.True(installResult.IsSuccess, installResult.ErrorMessage);
        Assert.NotNull(installResult.Value!.BackupDirectory);
        Assert.True(File.Exists(Path.Combine(installResult.Value.BackupDirectory!, "legacy_marker.txt")));
        Assert.False(File.Exists(Path.Combine(existingInstall, "legacy_marker.txt")));
        Assert.True(File.Exists(Path.Combine(existingInstall, "info.vdf")));
        Assert.False(File.Exists(Path.Combine(existingInstall, "MiCustomHud.tf2studio.json")));

        var uninstallResult = await hudService.UninstallFromCustomAsync("MiCustomHud", customDir);
        Assert.True(uninstallResult.IsSuccess);
        Assert.False(Directory.Exists(existingInstall));
    }

    [Fact]
    public async Task Tf2InstallationService_DetectsLibraryFoldersAndPersistsManualChoice()
    {
        var pathProvider = new AppDataPathProvider(Path.Combine(_tempRoot, "AppData"));
        var prefsStore = new JsonUserPreferencesStore(pathProvider, new AtomicFileWriter());

        var steamRoot = Path.Combine(_tempRoot, "Steam");
        var libRoot = Path.Combine(_tempRoot, "SteamLibrary");
        var tfDir = Path.Combine(libRoot, "steamapps", "common", "Team Fortress 2", "tf");
        Directory.CreateDirectory(Path.Combine(tfDir, "custom"));
        await File.WriteAllTextAsync(Path.Combine(tfDir, "gameinfo.txt"), "\"GameInfo\" {}");

        Directory.CreateDirectory(Path.Combine(steamRoot, "steamapps"));
        var escapedLib = libRoot.Replace("\\", "\\\\", StringComparison.Ordinal);
        await File.WriteAllTextAsync(
            Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf"),
            $"\"libraryfolders\"\n{{\n\t\"0\"\n\t{{\n\t\t\"path\"\t\t\"{escapedLib}\"\n\t}}\n}}\n");

        var service = Tf2InstallationService.CreateWithSteamRoots(prefsStore, [steamRoot]);
        var detected = await service.DetectAsync();

        Assert.True(detected.IsValid);
        Assert.Equal(Path.GetFullPath(tfDir), detected.TfDirectory);
        Assert.Equal(Path.Combine(Path.GetFullPath(tfDir), "custom"), detected.CustomDirectory);

        var manualCustomDir = Path.Combine(_tempRoot, "ManualTF2", "tf", "custom");
        Directory.CreateDirectory(manualCustomDir);
        var saved = await service.SaveManualDirectoryAsync(manualCustomDir);

        Assert.True(saved.IsSuccess);
        Assert.Equal(Path.GetFullPath(manualCustomDir), saved.Value!.CustomDirectory);

        var reloaded = await service.DetectAsync();
        Assert.True(reloaded.IsValid);
        Assert.Equal(Path.GetFullPath(manualCustomDir), reloaded.CustomDirectory);
    }

    private static HudScreenService CreateHudScreenService()
    {
        var vdfParser = new VdfParser();
        return new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));
    }
}

