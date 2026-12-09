using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using TF2Studio.Application.Interfaces;
using TF2Studio.Application.UseCases;
using TF2Studio.App.Services;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Localization;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Services;
using TF2Studio.Models.Services;

namespace TF2Studio.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly INavigationService _navigationService;
    private readonly IThemeService _themeService;
    private readonly HomeViewModel _homeViewModel;
    private readonly IProjectRepository _projectRepository;
    private readonly IHudScreenService _hudScreenService;
    private readonly ClientSchemeService _schemeService;
    private readonly VguiLayoutResolver _layoutResolver;
    private readonly IUndoRedoService _undoRedoService;
    private readonly IDialogService _dialogService;
    private readonly IFilePickerService _filePickerService;
    private readonly IFolderPickerService _folderPickerService;
    private readonly ITf2InstallationService _tf2InstallationService;
    private readonly IModelWorkspaceService _modelWorkspaceService;
    private readonly IStudioMdlCompilerService _studioMdlCompilerService;
    private readonly Tf2FontRegistryService _fontRegistry;
    private readonly Tf2TextureCacheService _textureCache;
    private readonly Tf2LocalizationService _localizationService;
    private readonly Tf2AudioAssetService _audioAssetService;
    private readonly TransparentViewmodelService _transparentViewmodelService;
    private readonly HudCrosshairService _hudCrosshairService;
    private readonly HudAnimationsService _hudAnimationsService;
    private readonly MenuBackgroundService _menuBackgroundService;
    private readonly StartupAndMusicService _startupAndMusicService;
    private readonly IImageDecodeService _imageDecodeService;
    private readonly Tf2CfgGeneratorService _cfgGeneratorService;
    private readonly IAudioPreviewService _audioPreviewService;
    private readonly LoadProjectUseCase _loadProjectUseCase;
    private readonly ILoggerFactory _loggerFactory;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHudWorkspaceActive))]
    [NotifyPropertyChangedFor(nameof(IsNotHudWorkspace))]
    private ObservableObject _currentViewModel;

    [ObservableProperty]
    private string _activeThemeLabel = string.Empty;

    public bool IsHudWorkspaceActive => CurrentViewModel is HudWorkspaceViewModel;
    public bool IsNotHudWorkspace => CurrentViewModel is not HudWorkspaceViewModel;

    public MainViewModel(
        INavigationService navigationService,
        IThemeService themeService,
        HomeViewModel homeViewModel,
        IProjectRepository projectRepository,
        IHudScreenService hudScreenService,
        ClientSchemeService schemeService,
        VguiLayoutResolver layoutResolver,
        IUndoRedoService undoRedoService,
        IDialogService dialogService,
        IFilePickerService filePickerService,
        IFolderPickerService folderPickerService,
        ITf2InstallationService tf2InstallationService,
        IModelWorkspaceService modelWorkspaceService,
        IStudioMdlCompilerService studioMdlCompilerService,
        Tf2FontRegistryService fontRegistry,
        Tf2TextureCacheService textureCache,
        Tf2LocalizationService localizationService,
        Tf2AudioAssetService audioAssetService,
        TransparentViewmodelService transparentViewmodelService,
        HudCrosshairService hudCrosshairService,
        HudAnimationsService hudAnimationsService,
        MenuBackgroundService menuBackgroundService,
        StartupAndMusicService startupAndMusicService,
        IImageDecodeService imageDecodeService,
        Tf2CfgGeneratorService cfgGeneratorService,
        IAudioPreviewService audioPreviewService,
        LoadProjectUseCase loadProjectUseCase,
        ILoggerFactory loggerFactory)
    {
        _navigationService = navigationService;
        _themeService = themeService;
        _homeViewModel = homeViewModel;
        _projectRepository = projectRepository;
        _hudScreenService = hudScreenService;
        _schemeService = schemeService;
        _layoutResolver = layoutResolver;
        _undoRedoService = undoRedoService;
        _dialogService = dialogService;
        _filePickerService = filePickerService;
        _folderPickerService = folderPickerService;
        _tf2InstallationService = tf2InstallationService;
        _modelWorkspaceService = modelWorkspaceService;
        _studioMdlCompilerService = studioMdlCompilerService;
        _fontRegistry = fontRegistry;
        _textureCache = textureCache;
        _localizationService = localizationService;
        _audioAssetService = audioAssetService;
        _transparentViewmodelService = transparentViewmodelService;
        _hudCrosshairService = hudCrosshairService;
        _hudAnimationsService = hudAnimationsService;
        _menuBackgroundService = menuBackgroundService;
        _startupAndMusicService = startupAndMusicService;
        _imageDecodeService = imageDecodeService;
        _cfgGeneratorService = cfgGeneratorService;
        _audioPreviewService = audioPreviewService;
        _loadProjectUseCase = loadProjectUseCase;
        _loggerFactory = loggerFactory;

        _currentViewModel = _homeViewModel;
        UpdateThemeLabel(_themeService.CurrentTheme);

        _navigationService.NavigationChanged += OnNavigationChanged;
        _themeService.ThemeChanged += OnThemeChanged;
    }

    public async Task InitializeAsync()
    {
        await _homeViewModel.RefreshProjectsAsync();
    }

    [RelayCommand]
    private void ToggleTheme() => _themeService.ToggleTheme();

    private async void OnNavigationChanged(object? sender, EventArgs e)
    {
        switch (_navigationService.CurrentScreen)
        {
            case AppScreen.Home:
                CurrentViewModel = _homeViewModel;
                await _homeViewModel.RefreshProjectsAsync();
                break;

            case AppScreen.HudWorkspace when _navigationService.ActiveProject is not null:
                _undoRedoService.Clear();
                CurrentViewModel = new HudWorkspaceViewModel(
                    _navigationService.ActiveProject,
                    _hudScreenService,
                    _schemeService,
                    _layoutResolver,
                    _undoRedoService,
                    _dialogService,
                    _filePickerService,
                    _folderPickerService,
                    _themeService,
                    _navigationService,
                    _tf2InstallationService,
                    _loadProjectUseCase,
                    _projectRepository,
                    _audioAssetService,
                    _transparentViewmodelService,
                    _hudCrosshairService,
                    _hudAnimationsService,
                    _menuBackgroundService,
                    _startupAndMusicService,
                    _imageDecodeService,
                    _cfgGeneratorService,
                    _audioPreviewService,
                    _fontRegistry,
                    _textureCache,
                    _localizationService,
                    _loggerFactory.CreateLogger<HudWorkspaceViewModel>());
                break;

            case AppScreen.ModelSelector when _navigationService.ActiveProject is not null:
                CurrentViewModel = new ModelSelectorViewModel(
                    _navigationService.ActiveProject,
                    _projectRepository,
                    _navigationService);
                break;

            case AppScreen.ModelWorkspace when _navigationService.ActiveProject is not null:
                CurrentViewModel = new ModelWorkspaceViewModel(
                    _navigationService.ActiveProject,
                    _modelWorkspaceService,
                    _studioMdlCompilerService,
                    _tf2InstallationService,
                    _filePickerService,
                    _folderPickerService,
                    _dialogService,
                    _navigationService,
                    _loggerFactory.CreateLogger<ModelWorkspaceViewModel>());
                break;
        }
    }

    partial void OnCurrentViewModelChanged(ObservableObject? oldValue, ObservableObject newValue)
    {
        if (oldValue is IDisposable disposable && !ReferenceEquals(oldValue, _homeViewModel))
        {
            disposable.Dispose();
        }
    }

    public void Dispose()
    {
        if (CurrentViewModel is IDisposable disposable && !ReferenceEquals(CurrentViewModel, _homeViewModel))
        {
            disposable.Dispose();
        }
    }

    private void OnThemeChanged(object? sender, AppTheme theme) => UpdateThemeLabel(theme);

    private void UpdateThemeLabel(AppTheme theme)
    {
        ActiveThemeLabel = theme == AppTheme.Dark ? "Tema oscuro" : "Tema claro";
    }
}
