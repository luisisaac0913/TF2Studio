using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using TF2Studio.Application.Interfaces;
using TF2Studio.Application.UseCases;
using TF2Studio.Infrastructure.FileSystem;
using TF2Studio.Infrastructure.Logging;
using TF2Studio.Infrastructure.Persistence;
using TF2Studio.Infrastructure.Services;
using TF2Studio.Infrastructure.Templates;

namespace TF2Studio.Infrastructure.DependencyInjection;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        string? appDataRootOverride = null)
    {
        var pathProvider = new AppDataPathProvider(appDataRootOverride);
        var serilogLogger = SerilogConfiguration.CreateLogger(pathProvider);

        services.AddSingleton<ILogPathProvider>(pathProvider);
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddSerilog(serilogLogger, dispose: true);
        });

        services.AddSingleton<AtomicFileWriter>();
        services.AddSingleton<IProjectRepository, JsonProjectRepository>();
        services.AddSingleton<IRecentProjectsStore, JsonRecentProjectsStore>();
        services.AddSingleton<IUserPreferencesStore, JsonUserPreferencesStore>();
        services.AddSingleton<IProjectTemplateProvider, DefaultHudTemplateProvider>();
        services.AddSingleton<IAppVersionProvider, AssemblyAppVersionProvider>();
        services.AddSingleton<IUpdateCheckService, LocalUpdateCheckService>();
        services.AddSingleton<ITf2InstallationService, Tf2InstallationService>();

        services.AddTransient<CreateProjectUseCase>();
        services.AddTransient<LoadProjectUseCase>();
        services.AddTransient<RenameProjectUseCase>();
        services.AddTransient<DeleteProjectUseCase>();
        services.AddTransient<DuplicateProjectUseCase>();
        services.AddTransient<GetRecentProjectsUseCase>();

        return services;
    }
}

