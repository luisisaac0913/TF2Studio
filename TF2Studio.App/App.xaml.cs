using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TF2Studio.Application.Interfaces;
using TF2Studio.Application.Services;
using TF2Studio.App.Services;
using TF2Studio.App.ViewModels;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Localization;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.DependencyInjection;
using TF2Studio.Models.Services;

namespace TF2Studio.App;

/// <summary>
/// Punto de entrada de TF2 Studio con DI, Serilog, tema inicial y MVVM.
/// </summary>
public partial class App : System.Windows.Application
{
    private ServiceProvider? _serviceProvider;

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();

        var logger = _serviceProvider.GetRequiredService<ILogger<App>>();
        logger.LogInformation("Iniciando TF2 Studio (v2.0 Fase 1)");

        var preferencesStore = _serviceProvider.GetRequiredService<IUserPreferencesStore>();
        var prefsResult = await preferencesStore.LoadAsync();
        var initialTheme = prefsResult.IsSuccess && prefsResult.Value is not null
            ? prefsResult.Value.Theme
            : AppTheme.Dark;

        var themeService = _serviceProvider.GetRequiredService<IThemeService>();
        themeService.ApplyTheme(initialTheme, persistPreference: false);

        var mainViewModel = _serviceProvider.GetRequiredService<MainViewModel>();
        await mainViewModel.InitializeAsync();

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        mainWindow.DataContext = mainViewModel;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_serviceProvider is not null)
        {
            var logger = _serviceProvider.GetService<ILogger<App>>();
            logger?.LogInformation("Cerrando TF2 Studio");
            _serviceProvider.GetService<MainViewModel>()?.Dispose();
            _serviceProvider.Dispose();
        }

        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddInfrastructureServices();

        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IFolderPickerService, WpfFolderPickerService>();
        services.AddSingleton<IFilePickerService, WpfFilePickerService>();
        services.AddSingleton<IDialogService, WpfDialogService>();
        services.AddSingleton<IUndoRedoService, UndoRedoService>();

        services.AddSingleton<VdfParser>();
        services.AddSingleton<VdfSerializer>();
        services.AddSingleton<VguiLayoutResolver>();
        services.AddSingleton<HudScreenParser>();
        services.AddSingleton<ClientSchemeService>();
        services.AddSingleton<Tf2LocalizationService>();
        services.AddSingleton<Tf2FontRegistryService>();
        services.AddSingleton<Tf2TextureCacheService>();
        services.AddSingleton<Tf2AudioAssetService>();
        services.AddSingleton<TransparentViewmodelService>();
        services.AddSingleton<HudCrosshairService>();
        services.AddSingleton<HudAnimationsService>();
        services.AddSingleton<MenuBackgroundService>();
        services.AddSingleton<StartupAndMusicService>();
        services.AddSingleton<IImageDecodeService, WpfImageDecodeService>();
        services.AddSingleton<Tf2CfgGeneratorService>();
        services.AddSingleton<IAudioPreviewService, WaveAudioPreviewService>();
        services.AddSingleton<IHudScreenService, HudScreenService>();
        services.AddSingleton<IModelWorkspaceService, ModelWorkspaceService>();
        services.AddSingleton<IStudioMdlCompilerService, StudioMdlCompilerService>();

        services.AddSingleton<HomeViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddTransient<CreateProjectViewModel>();

        services.AddSingleton<MainWindow>();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var logger = _serviceProvider?.GetService<ILogger<App>>();
        logger?.LogCritical(e.Exception, "Excepción no controlada en la interfaz de usuario");
    }
}
