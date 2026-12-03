using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TF2Studio.Application.Interfaces;
using TF2Studio.Application.UseCases;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Enums;
using TF2Studio.Infrastructure.DependencyInjection;
using TF2Studio.Infrastructure.FileSystem;
using TF2Studio.Infrastructure.Logging;
using TF2Studio.Infrastructure.Persistence;
using TF2Studio.Infrastructure.Templates;

namespace TF2Studio.Tests;

public sealed class ProjectUseCasesTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly AppDataPathProvider _pathProvider;
    private readonly JsonProjectRepository _repository;
    private readonly JsonRecentProjectsStore _recentsStore;

    public ProjectUseCasesTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioUseCases_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);

        _pathProvider = new AppDataPathProvider(Path.Combine(_tempRoot, "AppData"));
        var writer = new AtomicFileWriter();
        _repository = new JsonProjectRepository(writer);
        _recentsStore = new JsonRecentProjectsStore(_pathProvider, writer);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task CreateProjectUseCase_CreatesHudAndModelProjects()
    {
        var isolatedStart = Path.Combine(_tempRoot, "NoTemplate");
        Directory.CreateDirectory(isolatedStart);
        var templateProvider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [isolatedStart]);

        var createUseCase = new CreateProjectUseCase(_repository, _recentsStore, templateProvider);
        var projectsRoot = Path.Combine(_tempRoot, "Projects");

        var hudResult = await createUseCase.ExecuteAsync(
            new CreateProjectRequest("MIHUDTF2", projectsRoot, ProjectType.Hud));

        Assert.True(hudResult.IsSuccess);
        Assert.Equal(ProjectType.Hud, hudResult.Value!.Type);
        Assert.True(File.Exists(hudResult.Value.ProjectFilePath));
        Assert.True(File.Exists(Path.Combine(hudResult.Value.RootDirectory, "info.vdf")));

        var modelResult = await createUseCase.ExecuteAsync(
            new CreateProjectRequest("MiArmaTF2", projectsRoot, ProjectType.Model));

        Assert.True(modelResult.IsSuccess);
        Assert.Equal(ProjectType.Model, modelResult.Value!.Type);
        Assert.True(File.Exists(modelResult.Value.ProjectFilePath));
        Assert.False(File.Exists(Path.Combine(modelResult.Value.RootDirectory, "info.vdf")));

        var recents = await new GetRecentProjectsUseCase(_recentsStore).ExecuteAsync();
        Assert.True(recents.IsSuccess);
        Assert.Equal(2, recents.Value!.Count);
        Assert.All(recents.Value, entry => Assert.True(entry.ExistsOnDisk));
    }

    [Fact]
    public async Task RenameAndDeleteUseCases_UpdateDiskAndRecentProjects()
    {
        var isolatedStart = Path.Combine(_tempRoot, "NoTemplate");
        Directory.CreateDirectory(isolatedStart);
        var templateProvider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [isolatedStart]);

        var createUseCase = new CreateProjectUseCase(_repository, _recentsStore, templateProvider);
        var projectsRoot = Path.Combine(_tempRoot, "Projects");

        var created = await createUseCase.ExecuteAsync(
            new CreateProjectRequest("OriginalHud", projectsRoot, ProjectType.Hud));
        Assert.True(created.IsSuccess);

        var renameUseCase = new RenameProjectUseCase(_repository, _recentsStore);
        var renamed = await renameUseCase.ExecuteAsync(
            new RenameProjectRequest(created.Value!.ProjectFilePath, "RenamedHud"));

        Assert.True(renamed.IsSuccess);
        Assert.Equal("RenamedHud", renamed.Value!.Name);
        Assert.True(File.Exists(renamed.Value.ProjectFilePath));
        Assert.False(File.Exists(created.Value.ProjectFilePath));

        var deleteUseCase = new DeleteProjectUseCase(_recentsStore);
        var deleteResult = await deleteUseCase.ExecuteAsync(
            new DeleteProjectRequest(renamed.Value.ProjectFilePath, DeleteFromDisk: true));

        Assert.True(deleteResult.IsSuccess);
        Assert.False(Directory.Exists(renamed.Value.RootDirectory));

        var recents = await new GetRecentProjectsUseCase(_recentsStore).ExecuteAsync();
        Assert.Empty(recents.Value!);
    }

    [Fact]
    public async Task LoadProjectUseCase_ImportsExistingHudFolderWithoutJson()
    {
        var externalHudDir = Path.Combine(_tempRoot, "ImportedHud");
        Directory.CreateDirectory(Path.Combine(externalHudDir, "resource", "ui"));
        await File.WriteAllTextAsync(Path.Combine(externalHudDir, "info.vdf"), "\"ImportedHud\"\n{\n\t\"ui_version\"\t\"3\"\n}\n");

        var loadUseCase = new LoadProjectUseCase(_repository, _recentsStore);
        var result = await loadUseCase.ExecuteAsync(externalHudDir);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.WasImportedFromHudFolder);
        Assert.Equal(ProjectType.Hud, result.Value.Project.Type);
        Assert.True(File.Exists(result.Value.Project.ProjectFilePath));
    }

    [Fact]
    public void AddInfrastructureServices_ResolvesCoreServicesCleanly()
    {
        var services = new ServiceCollection();
        services.AddInfrastructureServices(Path.Combine(_tempRoot, "DiAppData"));
        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<ILogPathProvider>());
        Assert.NotNull(provider.GetRequiredService<IProjectTemplateProvider>());
        Assert.NotNull(provider.GetRequiredService<CreateProjectUseCase>());
        Assert.NotNull(provider.GetRequiredService<LoadProjectUseCase>());
        Assert.NotNull(provider.GetRequiredService<RenameProjectUseCase>());
        Assert.NotNull(provider.GetRequiredService<DeleteProjectUseCase>());
        Assert.NotNull(provider.GetRequiredService<GetRecentProjectsUseCase>());
    }

    [Fact]
    public async Task CreateProjectUseCase_HudCreationWithoutTemplate_SucceedsEvenWithLegacyEmptyPathRecentEntries()
    {
        var recentStorePath = Path.Combine(_pathProvider.AppDataDirectory, "recent-projects.json");
        Directory.CreateDirectory(_pathProvider.AppDataDirectory);
        await File.WriteAllTextAsync(
            recentStorePath,
            """
            [
              {
                "id": "11111111-1111-1111-1111-111111111111",
                "name": "LegacyProject",
                "filePath": "C:\\Legacy\\legacy.tf2studio.json"
              }
            ]
            """);

        var isolatedStart = Path.Combine(_tempRoot, "NoTemplate");
        Directory.CreateDirectory(isolatedStart);
        var templateProvider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [isolatedStart]);

        var createUseCase = new CreateProjectUseCase(_repository, _recentsStore, templateProvider);
        var documentsLikeDir = Path.Combine(_tempRoot, "Documentos");
        Directory.CreateDirectory(documentsLikeDir);

        var result = await createUseCase.ExecuteAsync(
            new CreateProjectRequest("adsad", documentsLikeDir, ProjectType.Hud));

        Assert.True(result.IsSuccess, result.ErrorMessage);
        Assert.False(result.Value!.CopiedFromDefaultTemplate);
        Assert.True(File.Exists(result.Value.ProjectFilePath));
        Assert.True(File.Exists(Path.Combine(result.Value.RootDirectory, "info.vdf")));
        Assert.True(Directory.Exists(Path.Combine(result.Value.RootDirectory, "resource", "ui")));

        var recents = await new GetRecentProjectsUseCase(_recentsStore).ExecuteAsync();
        Assert.True(recents.IsSuccess);
        Assert.Single(recents.Value!);
        Assert.Equal("adsad", recents.Value![0].Name);
    }
}

