using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.Templates;

namespace TF2Studio.Tests;

public sealed class Phase41DifferentialExportAndZipTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase41DifferentialExportAndZipTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase41Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private sealed class RecordingProgress : IProgress<HudExportProgress>
    {
        public List<HudExportProgress> Reports { get; } = [];

        public void Report(HudExportProgress value)
        {
            lock (Reports)
            {
                Reports.Add(value);
            }
        }
    }

    private static string ResolveTemplateDirectory()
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

    private static HudScreenService CreateScreenService()
    {
        var vdfParser = new VdfParser();
        return new HudScreenService(vdfParser, new VdfSerializer(), new HudScreenParser(vdfParser, new VguiLayoutResolver()));
    }

    private async Task<StudioProject> CreatePopulatedHudProjectAsync(string name)
    {
        var projectDir = Path.Combine(_tempRoot, name);
        var provider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [AppContext.BaseDirectory]);
        var populate = await provider.PopulateHudTemplateAsync(projectDir, name);
        Assert.True(populate.IsSuccess, populate.ErrorMessage);

        // Guardar archivo .tf2studio.json para verificar que los metadatos del editor siempre se omiten
        var projectFile = Path.Combine(projectDir, $"{name}.tf2studio.json");
        await File.WriteAllTextAsync(projectFile, "{\"name\":\"" + name + "\"}", new UTF8Encoding(false));

        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = name,
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = projectFile
        };
    }

    [Fact]
    public async Task DifferentialExport_OmitsUnchangedTemplateFiles_PreservesInfoVdfModifiedResAndCustomAssets()
    {
        var project = await CreatePopulatedHudProjectAsync("DiffCleanHud");
        var templateRoot = ResolveTemplateDirectory();
        var service = CreateScreenService();

        // Editar una pantalla real (hudplayerhealth.res) y añadir un #base modular en clientscheme.res
        var healthPath = Path.Combine(project.RootDirectory, "resource", "ui", "hudplayerhealth.res");
        var healthText = await File.ReadAllTextAsync(healthPath);
        await File.WriteAllTextAsync(healthPath, healthText + "\n// Editado en TF2 Studio\n", new UTF8Encoding(false));

        var bordersSchemePath = Path.Combine(project.RootDirectory, "resource", "clientscheme_borders.res");
        await File.WriteAllTextAsync(bordersSchemePath, "\"Scheme\"\n{\n\t\"Borders\"\n\t{\n\t}\n}\n", new UTF8Encoding(false));

        var schemePath = Path.Combine(project.RootDirectory, "resource", "clientscheme.res");
        var schemeText = await File.ReadAllTextAsync(schemePath);
        await File.WriteAllTextAsync(schemePath, "#base \"clientscheme_borders.res\"\n" + schemeText, new UTF8Encoding(false));

        // Añadir assets propios (materials, cfg, fuente TTF, sound, animaciones) + PNG de editor
        var vtfPath = Path.Combine(project.RootDirectory, "materials", "vgui", "replay", "thumbnails", "corazon.vtf");
        Directory.CreateDirectory(Path.GetDirectoryName(vtfPath)!);
        await File.WriteAllBytesAsync(vtfPath, [0x56, 0x54, 0x46, 0x00]);

        var cfgPath = Path.Combine(project.RootDirectory, "cfg", "tf2studio_base.cfg");
        Directory.CreateDirectory(Path.GetDirectoryName(cfgPath)!);
        await File.WriteAllTextAsync(cfgPath, "cl_hud_playerclass_use_playermodel \"1\"\n", new UTF8Encoding(false));

        var fontPath = Path.Combine(project.RootDirectory, "resource", "fonts", "MiFuente.ttf");
        Directory.CreateDirectory(Path.GetDirectoryName(fontPath)!);
        await File.WriteAllBytesAsync(fontPath, [0x00, 0x01, 0x00, 0x00]);

        var soundPath = Path.Combine(project.RootDirectory, "sound", "ui", "hitsound.wav");
        Directory.CreateDirectory(Path.GetDirectoryName(soundPath)!);
        await File.WriteAllBytesAsync(soundPath, [0x52, 0x49, 0x46, 0x46]);

        var customAnimPath = Path.Combine(project.RootDirectory, "scripts", "hudanimations_custom.txt");
        await File.WriteAllTextAsync(customAnimPath, "// Custom animations\n", new UTF8Encoding(false));

        var pngSourcePath = Path.Combine(project.RootDirectory, "materials", "vgui", "replay", "thumbnails", "corazon.png");
        await File.WriteAllBytesAsync(pngSourcePath, [0x89, 0x50, 0x4E, 0x47]);

        // Verificar resumen diferencial
        var summary = service.InspectDifferentialExport(project, templateRoot);
        Assert.True(summary.TotalExportableFiles > 300);
        Assert.Equal(10, summary.IncludedFiles);
        Assert.Equal(summary.TotalExportableFiles - 10, summary.SkippedUnchangedFiles);

        // Exportar primero en modo completo para simular carpeta destino previa con archivos obsoletos
        var exportParent = Path.Combine(_tempRoot, "Exports");
        var fullExport = await service.ExportHudAsync(project, exportParent, differentialOnly: false);
        Assert.True(fullExport.IsSuccess, fullExport.ErrorMessage);
        var exportedRoot = fullExport.Value!.OutputDirectory;
        Assert.True(File.Exists(Path.Combine(exportedRoot, "resource", "ui", "hudammoweapons.res")));

        // Re-exportar en modo diferencial al mismo destino: debe limpiar los archivos ya no incluidos
        var diffExport = await service.ExportHudAsync(project, exportParent, differentialOnly: true, templateRootDirectory: templateRoot);
        Assert.True(diffExport.IsSuccess, diffExport.ErrorMessage);
        Assert.Equal(10, diffExport.Value!.FilesExported);
        Assert.Equal(summary.SkippedUnchangedFiles, diffExport.Value.SkippedUnchangedCount);

        Assert.True(File.Exists(Path.Combine(exportedRoot, "info.vdf")));
        Assert.True(File.Exists(Path.Combine(exportedRoot, "resource", "ui", "hudplayerhealth.res")));
        Assert.True(File.Exists(Path.Combine(exportedRoot, "resource", "clientscheme.res")));
        Assert.True(File.Exists(Path.Combine(exportedRoot, "resource", "clientscheme_borders.res")));
        Assert.True(File.Exists(Path.Combine(exportedRoot, "materials", "vgui", "replay", "thumbnails", "corazon.vtf")));
        Assert.True(File.Exists(Path.Combine(exportedRoot, "cfg", "tf2studio_base.cfg")));
        Assert.True(File.Exists(Path.Combine(exportedRoot, "resource", "fonts", "MiFuente.ttf")));
        Assert.True(File.Exists(Path.Combine(exportedRoot, "sound", "ui", "hitsound.wav")));
        Assert.True(File.Exists(Path.Combine(exportedRoot, "scripts", "hudanimations_custom.txt")));
        Assert.True(File.Exists(Path.Combine(exportedRoot, "scripts", "hudanimations_manifest.txt")));

        // Archivos idénticos a DefaultTF2 y metadatos del editor no deben quedar en la exportación limpia
        Assert.False(File.Exists(Path.Combine(exportedRoot, "resource", "ui", "hudammoweapons.res")));
        Assert.False(File.Exists(Path.Combine(exportedRoot, "resource", "ui", "scoreboard.res")));
        Assert.False(File.Exists(Path.Combine(exportedRoot, $"{project.Name}.tf2studio.json")));
        Assert.False(File.Exists(Path.Combine(exportedRoot, "materials", "vgui", "replay", "thumbnails", "corazon.png")));

        // También en InstallToCustomAsync diferencial debe omitir sin cambios y limpiar instalación previa
        var customDir = Path.Combine(_tempRoot, "tf", "custom");
        var diffInstall = await service.InstallToCustomAsync(project, customDir, differentialOnly: true, templateRootDirectory: templateRoot);
        Assert.True(diffInstall.IsSuccess, diffInstall.ErrorMessage);
        Assert.Equal(10, diffInstall.Value!.FilesCopied);
        Assert.Equal(summary.SkippedUnchangedFiles, diffInstall.Value.SkippedUnchangedCount);
        Assert.True(File.Exists(Path.Combine(customDir, project.Name, "info.vdf")));
        Assert.False(File.Exists(Path.Combine(customDir, project.Name, "resource", "ui", "hudammoweapons.res")));
    }

    [Fact]
    public async Task ExportHudToZipAsync_CreatesValidShareableArchiveWithHudRootAndMonotonicProgress()
    {
        var project = await CreatePopulatedHudProjectAsync("ZipShareHud");
        var templateRoot = ResolveTemplateDirectory();
        var service = CreateScreenService();

        var ammoPath = Path.Combine(project.RootDirectory, "resource", "ui", "hudammoweapons.res");
        var ammoText = await File.ReadAllTextAsync(ammoPath);
        await File.WriteAllTextAsync(ammoPath, ammoText + "\n// Ammo editado\n", new UTF8Encoding(false));

        var customCfg = Path.Combine(project.RootDirectory, "cfg", "tf2studio_base.cfg");
        Directory.CreateDirectory(Path.GetDirectoryName(customCfg)!);
        await File.WriteAllTextAsync(customCfg, "viewmodel_fov \"90\"\n", new UTF8Encoding(false));

        var zipPath = Path.Combine(_tempRoot, "Compartir", "ZipShareHud.zip");
        var recorder = new RecordingProgress();

        var result = await service.ExportHudToZipAsync(
            project,
            zipPath,
            progress: recorder,
            differentialOnly: true,
            templateRootDirectory: templateRoot);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.True(File.Exists(zipPath));
        Assert.Equal(3, result.Value!.FilesExported);
        Assert.True(result.Value.SkippedUnchangedCount > 300);

        using (var archive = ZipFile.OpenRead(zipPath))
        {
            var entries = archive.Entries.Select(e => e.FullName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            Assert.Contains("ZipShareHud/info.vdf", entries);
            Assert.Contains("ZipShareHud/resource/ui/hudammoweapons.res", entries);
            Assert.Contains("ZipShareHud/cfg/tf2studio_base.cfg", entries);
            Assert.DoesNotContain("ZipShareHud/resource/ui/hudplayerhealth.res", entries);
            Assert.DoesNotContain($"ZipShareHud/{project.Name}.tf2studio.json", entries);
        }

        Assert.NotEmpty(recorder.Reports);
        Assert.Equal(100, recorder.Reports[^1].Percentage);
        Assert.Contains(recorder.Reports, r => r.Stage.Contains(".zip", StringComparison.OrdinalIgnoreCase));
        for (var i = 1; i < recorder.Reports.Count; i++)
        {
            Assert.True(recorder.Reports[i].Percentage >= recorder.Reports[i - 1].Percentage);
        }
    }

    [Fact]
    public async Task DifferentialInstall_NewProjectSingleHudPlayerClassEdit_IgnoresCrlfAnd360_CopiesOnlyMinimalSubset()
    {
        var project = await CreatePopulatedHudProjectAsync("da");
        var service = CreateScreenService();

        // Convertir saltos de línea CRLF <-> LF en archivos sin editar (incluida carpeta *_360/)
        var untouchedScoreboard = Path.Combine(project.RootDirectory, "resource", "ui", "scoreboard.res");
        var scoreboardContent = await File.ReadAllTextAsync(untouchedScoreboard);
        var invertedScoreboard = scoreboardContent.Contains("\r\n", StringComparison.Ordinal)
            ? scoreboardContent.Replace("\r\n", "\n", StringComparison.Ordinal)
            : scoreboardContent.Replace("\n", "\r\n", StringComparison.Ordinal);
        await File.WriteAllTextAsync(untouchedScoreboard, invertedScoreboard, new UTF8Encoding(false));

        var buildMenu360File = Path.Combine(project.RootDirectory, "resource", "ui", "build_menu_360", "sentry_active.res");
        if (File.Exists(buildMenu360File))
        {
            var raw360 = await File.ReadAllTextAsync(buildMenu360File);
            await File.WriteAllTextAsync(
                buildMenu360File,
                raw360.Replace("\r\n", "\n", StringComparison.Ordinal),
                new UTF8Encoding(false));
        }

        // Editar únicamente el retrato de clase en resource/ui/hudplayerclass.res
        var playerClassDef = new HudScreenDefinition("player_class", "En partida", "Retrato de clase", "resource/ui/hudplayerclass.res");
        var load = await service.LoadScreenAsync(project, playerClassDef);
        Assert.True(load.IsSuccess, load.ErrorMessage);

        var modelPanel = load.Value!.Elements.Single(e => string.Equals(e.Id, "classmodelpanel", StringComparison.OrdinalIgnoreCase));
        modelPanel.CanvasX = 24;
        modelPanel.XPosRaw = "24";
        modelPanel.BoundsModifiedByUser = true;

        var save = await service.SaveScreenAsync(load.Value);
        Assert.True(save.IsSuccess, save.ErrorMessage);

        // Usar autodetección en runtime de Templates/DefaultTF2/ (sin pasar override)
        var summary = service.InspectDifferentialExport(project);
        Assert.Equal(2, summary.IncludedFiles);
        Assert.True(summary.SkippedUnchangedFiles > 300);

        var customRoot = Path.Combine(_tempRoot, "tf", "custom");
        var install = await service.InstallToCustomAsync(project, customRoot, differentialOnly: true);
        Assert.True(install.IsSuccess, install.ErrorMessage);
        Assert.Equal(2, install.Value!.FilesCopied);
        Assert.True(install.Value.SkippedUnchangedCount > 300);

        var installedFiles = Directory.GetFiles(install.Value.InstalledDirectory, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(install.Value.InstalledDirectory, p).Replace('\\', '/'))
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Assert.Equal(["info.vdf", "resource/ui/hudplayerclass.res"], installedFiles);
        Assert.False(Directory.Exists(Path.Combine(install.Value.InstalledDirectory, "resource", "ui", "build_menu_360")));
        Assert.False(Directory.Exists(Path.Combine(install.Value.InstalledDirectory, "resource", "ui", "disguise_menu_360")));
    }
}

