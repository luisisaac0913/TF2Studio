using Microsoft.Extensions.Logging.Abstractions;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.Infrastructure.FileSystem;
using TF2Studio.Infrastructure.Logging;
using TF2Studio.Infrastructure.Persistence;
using TF2Studio.Infrastructure.Templates;

namespace TF2Studio.Tests;

public sealed class PersistenceAndTemplateTests : IDisposable
{
    private readonly string _tempRoot;

    public PersistenceAndTemplateTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioTests_{Guid.NewGuid():N}");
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
    public async Task AtomicFileWriter_PreservesExistingFileOnInvalidJson_AndCreatesBackupOnOverwrite()
    {
        var writer = new AtomicFileWriter();
        var targetFile = Path.Combine(_tempRoot, "sample.tf2studio.json");

        var firstWrite = await writer.WriteJsonAtomicallyAsync(targetFile, "{\"name\":\"Original\"}");
        Assert.True(firstWrite.IsSuccess);

        var invalidWrite = await writer.WriteJsonAtomicallyAsync(targetFile, "{invalid json");
        Assert.True(invalidWrite.IsFailure);
        Assert.Equal("{\"name\":\"Original\"}", await File.ReadAllTextAsync(targetFile));

        var secondWrite = await writer.WriteJsonAtomicallyAsync(targetFile, "{\"name\":\"Actualizado\"}", createBackup: true);
        Assert.True(secondWrite.IsSuccess);
        Assert.Equal("{\"name\":\"Actualizado\"}", await File.ReadAllTextAsync(targetFile));
        Assert.True(File.Exists($"{targetFile}.bak"));
    }

    [Fact]
    public async Task JsonStores_RoundTripPreferencesAndRecentProjects()
    {
        var pathProvider = new AppDataPathProvider(Path.Combine(_tempRoot, "AppData"));
        var writer = new AtomicFileWriter();
        var prefsStore = new JsonUserPreferencesStore(pathProvider, writer);
        var recentsStore = new JsonRecentProjectsStore(pathProvider, writer);

        var savePrefs = await prefsStore.SaveAsync(new UserPreferences
        {
            Theme = AppTheme.Light,
            DefaultProjectsDirectory = _tempRoot
        });
        Assert.True(savePrefs.IsSuccess);

        var loadedPrefs = await prefsStore.LoadAsync();
        Assert.True(loadedPrefs.IsSuccess);
        Assert.Equal(AppTheme.Light, loadedPrefs.Value!.Theme);
        Assert.Equal(_tempRoot, loadedPrefs.Value.DefaultProjectsDirectory);

        var projectFile = Path.Combine(_tempRoot, "DemoHud", "DemoHud.tf2studio.json");
        var upsertResult = await recentsStore.UpsertAsync(new RecentProjectEntry
        {
            Id = Guid.NewGuid(),
            Name = "DemoHud",
            Type = ProjectType.Hud,
            ProjectFilePath = projectFile,
            RootDirectory = Path.Combine(_tempRoot, "DemoHud"),
            LastOpenedAtUtc = DateTimeOffset.UtcNow
        });
        Assert.True(upsertResult.IsSuccess);

        var recents = await recentsStore.GetAllAsync();
        Assert.True(recents.IsSuccess);
        Assert.Single(recents.Value!);
        Assert.Equal("DemoHud", recents.Value![0].Name);
    }

    [Fact]
    public async Task DefaultHudTemplateProvider_FindsTemplateInParentChainAndCopiesFiles()
    {
        var solutionRoot = Path.Combine(_tempRoot, "SolutionRoot");
        var templateDir = Path.Combine(solutionRoot, "Templates", "DefaultTF2");
        Directory.CreateDirectory(Path.Combine(templateDir, "resource", "ui"));
        await File.WriteAllTextAsync(Path.Combine(templateDir, "info.vdf"), "\"DefaultTF2\"\n{\n\t\"ui_version\"\t\"3\"\n}\n");
        await File.WriteAllTextAsync(Path.Combine(templateDir, "resource", "ui", "HudLayout.res"), "\"Resource/HudLayout.res\" {}");

        var simulatedExeDir = Path.Combine(solutionRoot, "TF2Studio.App", "bin", "Debug", "net10.0-windows");
        Directory.CreateDirectory(simulatedExeDir);

        var provider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [simulatedExeDir]);

        var projectDir = Path.Combine(_tempRoot, "Projects", "MiHud");
        var result = await provider.PopulateHudTemplateAsync(projectDir, "MiHud");

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.UsedBundledTemplate);
        Assert.Equal(2, result.Value.FilesCreatedOrCopied);
        Assert.True(File.Exists(Path.Combine(projectDir, "info.vdf")));
        Assert.True(File.Exists(Path.Combine(projectDir, "resource", "ui", "HudLayout.res")));
    }

    [Fact]
    public async Task DefaultHudTemplateProvider_InitializesBaseSkeletonWhenTemplateFolderMissing()
    {
        var isolatedStartDir = Path.Combine(_tempRoot, "Isolated", "Bin");
        Directory.CreateDirectory(isolatedStartDir);

        var provider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [isolatedStartDir]);

        var projectDir = Path.Combine(_tempRoot, "Projects", "SkeletonHud");
        var result = await provider.PopulateHudTemplateAsync(projectDir, "SkeletonHud");

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.UsedBundledTemplate);
        Assert.True(Directory.Exists(Path.Combine(projectDir, "resource", "ui")));
        Assert.True(Directory.Exists(Path.Combine(projectDir, "materials")));
        Assert.True(Directory.Exists(Path.Combine(projectDir, "scripts")));
        Assert.True(File.Exists(Path.Combine(projectDir, "info.vdf")));
    }
}

