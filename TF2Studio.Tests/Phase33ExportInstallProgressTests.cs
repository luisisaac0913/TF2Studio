using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase33ExportInstallProgressTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase33ExportInstallProgressTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase33ProgressTests_{Guid.NewGuid():N}");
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

    private static HudScreenService CreateScreenService()
    {
        var vdfParser = new VdfParser();
        var resolver = new VguiLayoutResolver();
        return new HudScreenService(vdfParser, new VdfSerializer(), new HudScreenParser(vdfParser, resolver));
    }

    private StudioProject CreateSampleHudProject(string name, out string projectDir)
    {
        projectDir = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(Path.Combine(projectDir, "resource", "ui"));
        Directory.CreateDirectory(Path.Combine(projectDir, "resource", "fonts"));
        Directory.CreateDirectory(Path.Combine(projectDir, "materials", "vgui", "custom"));
        Directory.CreateDirectory(Path.Combine(projectDir, "sound", "ui"));
        Directory.CreateDirectory(Path.Combine(projectDir, "cfg"));

        File.WriteAllText(Path.Combine(projectDir, "info.vdf"), $"\"{name}\"\n{{\n\t\"ui_version\" \"3\"\n}}\n");
        File.WriteAllText(Path.Combine(projectDir, "resource", "clientscheme.res"), "Scheme\n{\n\tColors{}\n\tFonts{}\n}\n");
        File.WriteAllText(Path.Combine(projectDir, "resource", "ui", "hudplayerhealth.res"), "\"Resource/UI/HudPlayerHealth.res\"\n{\n}\n");
        File.WriteAllBytes(Path.Combine(projectDir, "resource", "fonts", "sample.ttf"), [0x00, 0x01, 0x00, 0x00, 0x10]);
        File.WriteAllText(Path.Combine(projectDir, "cfg", "tf2studio_base.cfg"), "// cfg\n");

        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = name,
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, $"{name}.tf2studio.json")
        };
    }

    [Fact]
    public async Task ExportHudAsync_ReportsMonotonicProgressFromZeroToHundred()
    {
        var project = CreateSampleHudProject("ProgressExportHud", out _);
        var service = CreateScreenService();
        var exportParent = Path.Combine(_tempRoot, "ExportDest");
        var recorder = new RecordingProgress();

        var result = await service.ExportHudAsync(project, exportParent, progress: recorder);

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.True(recorder.Reports.Count >= 4);
        Assert.Equal(100, recorder.Reports[^1].Percentage);
        AssertMonotonicOrder(recorder.Reports);
        Assert.Contains(recorder.Reports, r => r.Stage.Contains("Validando", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(recorder.Reports, r => r.Stage.Contains("materiales", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task InstallToCustomAsync_FreshAndOverwrite_ReportsMonotonicProgressIncludingBackupStage()
    {
        var project = CreateSampleHudProject("ProgressInstallHud", out _);
        var service = CreateScreenService();
        var customDir = Path.Combine(_tempRoot, "tf", "custom");

        // 1. Instalación limpia
        var firstRecorder = new RecordingProgress();
        var firstResult = await service.InstallToCustomAsync(project, customDir, progress: firstRecorder);
        Assert.True(firstResult.IsSuccess, firstResult.ErrorMessage);
        Assert.Equal(100, firstRecorder.Reports[^1].Percentage);
        AssertMonotonicOrder(firstRecorder.Reports);
        Assert.Contains(firstRecorder.Reports, r => r.Stage.Contains("Instalando", StringComparison.OrdinalIgnoreCase));

        // 2. Sobrescritura con copia de seguridad en Backups/
        var secondRecorder = new RecordingProgress();
        var secondResult = await service.InstallToCustomAsync(project, customDir, progress: secondRecorder);
        Assert.True(secondResult.IsSuccess, secondResult.ErrorMessage);
        Assert.NotNull(secondResult.Value!.BackupDirectory);
        Assert.Equal(100, secondRecorder.Reports[^1].Percentage);
        AssertMonotonicOrder(secondRecorder.Reports);
        Assert.Contains(secondRecorder.Reports, r =>
            r.Stage.Contains("Backups", StringComparison.OrdinalIgnoreCase) ||
            r.Stage.Contains("Respaldando", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void EditedXamlFiles_KeepUtf8BomAndBindMonoProgressBar()
    {
        var repoRoot = FindRepoRoot();
        string[] paths =
        [
            Path.Combine(repoRoot, "TF2Studio.App", "Themes", "Controls.xaml"),
            Path.Combine(repoRoot, "TF2Studio.App", "Views", "ExportHudWindow.xaml"),
            Path.Combine(repoRoot, "TF2Studio.App", "Views", "HudWorkspaceView.xaml")
        ];

        foreach (var path in paths)
        {
            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
                $"{Path.GetFileName(path)} debe conservar UTF-8 con BOM.");

            var content = File.ReadAllText(path);
            Assert.Contains("MonoProgressBarStyle", content);
        }

        var exportXaml = File.ReadAllText(paths[1]);
        Assert.Contains("IsExporting", exportXaml);
        Assert.Contains("ExportProgressPercentage", exportXaml);
        Assert.Contains("ExportProgressStage", exportXaml);

        var workspaceXaml = File.ReadAllText(paths[2]);
        Assert.Contains("IsInstallingToTf2", workspaceXaml);
        Assert.Contains("InstallProgressPercentage", workspaceXaml);
        Assert.Contains("InstallProgressStage", workspaceXaml);
    }

    private static void AssertMonotonicOrder(IReadOnlyList<HudExportProgress> reports)
    {
        var previous = -1;
        foreach (var report in reports)
        {
            Assert.InRange(report.Percentage, 0, 100);
            Assert.True(report.Percentage >= previous,
                $"Progreso retrocedió de {previous}% a {report.Percentage}% ({report.Stage}).");
            Assert.False(string.IsNullOrWhiteSpace(report.Stage));
            previous = report.Percentage;
        }
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TF2Studio.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("No se encontró TF2Studio.slnx.");
    }
}

