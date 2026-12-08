using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using TF2Studio.Application.Interfaces;
using TF2Studio.Application.UseCases;
using TF2Studio.Core.DTOs;

namespace TF2Studio.App.ViewModels;

public sealed partial class HomeViewModel : ObservableObject
{
    private readonly GetRecentProjectsUseCase _getRecentProjectsUseCase;
    private readonly LoadProjectUseCase _loadProjectUseCase;
    private readonly RenameProjectUseCase _renameProjectUseCase;
    private readonly DeleteProjectUseCase _deleteProjectUseCase;
    private readonly DuplicateProjectUseCase _duplicateProjectUseCase;
    private readonly IRecentProjectsStore _recentProjectsStore;
    private readonly IDialogService _dialogService;
    private readonly IFilePickerService _filePickerService;
    private readonly INavigationService _navigationService;
    private readonly IUpdateCheckService _updateCheckService;
    private readonly ILogger<HomeViewModel> _logger;

    private readonly List<RecentProjectItemViewModel> _allProjects = [];

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private string _updateStatusMessage = string.Empty;

    [ObservableProperty]
    private bool _hasProjects;

    [ObservableProperty]
    private bool _hasFilteredProjects;

    [ObservableProperty]
    private bool _isCheckingUpdates;

    public HomeViewModel(
        GetRecentProjectsUseCase getRecentProjectsUseCase,
        LoadProjectUseCase loadProjectUseCase,
        RenameProjectUseCase renameProjectUseCase,
        DeleteProjectUseCase deleteProjectUseCase,
        DuplicateProjectUseCase duplicateProjectUseCase,
        IRecentProjectsStore recentProjectsStore,
        IDialogService dialogService,
        IFilePickerService filePickerService,
        INavigationService navigationService,
        IAppVersionProvider versionProvider,
        IUpdateCheckService updateCheckService,
        ILogger<HomeViewModel> logger)
    {
        _getRecentProjectsUseCase = getRecentProjectsUseCase;
        _loadProjectUseCase = loadProjectUseCase;
        _renameProjectUseCase = renameProjectUseCase;
        _deleteProjectUseCase = deleteProjectUseCase;
        _duplicateProjectUseCase = duplicateProjectUseCase;
        _recentProjectsStore = recentProjectsStore;
        _dialogService = dialogService;
        _filePickerService = filePickerService;
        _navigationService = navigationService;
        _updateCheckService = updateCheckService;
        _logger = logger;

        VersionLabel = versionProvider.VersionLabel;
    }

    public ObservableCollection<RecentProjectItemViewModel> FilteredProjects { get; } = [];
    public string VersionLabel { get; }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    public async Task RefreshProjectsAsync()
    {
        var result = await _getRecentProjectsUseCase.ExecuteAsync();
        _allProjects.Clear();

        if (result.IsSuccess && result.Value is not null)
        {
            foreach (var entry in result.Value)
            {
                _allProjects.Add(new RecentProjectItemViewModel(entry));
            }
        }
        else if (result.IsFailure)
        {
            _logger.LogWarning("No se pudieron cargar los proyectos recientes: {Error}", result.ErrorMessage);
        }

        HasProjects = _allProjects.Count > 0;
        ApplyFilter();
    }

    [RelayCommand]
    private async Task NewProjectAsync()
    {
        var created = await _dialogService.ShowCreateProjectDialogAsync();
        if (created is null)
        {
            return;
        }

        await RefreshProjectsAsync();
        _navigationService.NavigateToProject(created);
    }

    [RelayCommand]
    private async Task LoadProjectAsync()
    {
        var selectedPath = _filePickerService.PickProjectFile();
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        await OpenPathAsync(selectedPath);
    }

    [RelayCommand]
    private async Task ImportHudFolderAsync()
    {
        var selectedFolder = _dialogService.SelectFolder("Seleccionar carpeta de HUD de TF2 (p. ej. toonhud, budhud, jullxhud)");
        if (string.IsNullOrWhiteSpace(selectedFolder))
        {
            return;
        }

        await OpenPathAsync(selectedFolder);
    }

    [RelayCommand]
    private async Task OpenProjectItemAsync(RecentProjectItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        item.IsMenuOpen = false;
        await OpenPathAsync(item.ProjectFilePath);
    }

    [RelayCommand]
    private async Task RenameProjectItemAsync(RecentProjectItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        item.IsMenuOpen = false;
        var newName = await _dialogService.ShowRenameProjectDialogAsync(item.Name);
        if (string.IsNullOrWhiteSpace(newName) ||
            string.Equals(newName, item.Name, StringComparison.Ordinal))
        {
            return;
        }

        var result = await _renameProjectUseCase.ExecuteAsync(
            new RenameProjectRequest(item.ProjectFilePath, newName));

        if (result.IsFailure)
        {
            await _dialogService.ShowMessageAsync("No se pudo renombrar", result.ErrorMessage!, isError: true);
            return;
        }

        await RefreshProjectsAsync();
    }

    [RelayCommand]
    private async Task DeleteProjectItemAsync(RecentProjectItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        item.IsMenuOpen = false;
        var confirmation = await _dialogService.ShowDeleteProjectConfirmationAsync(item.Name, item.ExistsOnDisk);
        if (!confirmation.Confirmed)
        {
            return;
        }

        var result = await _deleteProjectUseCase.ExecuteAsync(
            new DeleteProjectRequest(item.ProjectFilePath, confirmation.DeleteFromDisk));

        if (result.IsFailure)
        {
            await _dialogService.ShowMessageAsync("No se pudo borrar", result.ErrorMessage!, isError: true);
            return;
        }

        await RefreshProjectsAsync();
    }

    [RelayCommand]
    private async Task OpenProjectFolderAsync(RecentProjectItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        item.IsMenuOpen = false;
        if (string.IsNullOrWhiteSpace(item.RootDirectory) || !Directory.Exists(item.RootDirectory))
        {
            await _dialogService.ShowMessageAsync(
                "Carpeta no encontrada",
                $"La carpeta del proyecto ya no existe en disco:\n{item.RootDirectory}",
                isError: true);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = Path.GetFullPath(item.RootDirectory),
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            await _dialogService.ShowMessageAsync("No se pudo abrir la carpeta", ex.Message, isError: true);
        }
    }

    [RelayCommand]
    private async Task DuplicateProjectAsync(RecentProjectItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        item.IsMenuOpen = false;
        var result = await _duplicateProjectUseCase.ExecuteAsync(item.ProjectFilePath);
        if (result.IsFailure)
        {
            await _dialogService.ShowMessageAsync("No se pudo duplicar", result.ErrorMessage!, isError: true);
            return;
        }

        await RefreshProjectsAsync();
    }

    [RelayCommand]
    private async Task RemoveFromRecentAsync(RecentProjectItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        item.IsMenuOpen = false;
        var result = await _recentProjectsStore.RemoveAsync(item.ProjectFilePath);
        if (result.IsFailure)
        {
            await _dialogService.ShowMessageAsync("No se pudo quitar de recientes", result.ErrorMessage!, isError: true);
            return;
        }

        await RefreshProjectsAsync();
    }

    [RelayCommand]
    private async Task CheckUpdatesAsync()
    {
        IsCheckingUpdates = true;
        try
        {
            var result = await _updateCheckService.CheckForUpdatesAsync();
            UpdateStatusMessage = result.IsSuccess && result.Value is not null
                ? result.Value.Message
                : result.ErrorMessage ?? "No se pudo comprobar actualizaciones.";
        }
        finally
        {
            IsCheckingUpdates = false;
        }
    }

    private async Task OpenPathAsync(string path)
    {
        var loadResult = await _loadProjectUseCase.ExecuteAsync(path);
        if (loadResult.IsFailure)
        {
            await _dialogService.ShowMessageAsync("No se pudo abrir el proyecto", loadResult.ErrorMessage!, isError: true);
            await RefreshProjectsAsync();
            return;
        }

        await RefreshProjectsAsync();
        _navigationService.NavigateToProject(loadResult.Value!.Project);
    }

    private void ApplyFilter()
    {
        FilteredProjects.Clear();
        var query = SearchQuery?.Trim();

        IEnumerable<RecentProjectItemViewModel> matches = string.IsNullOrWhiteSpace(query)
            ? _allProjects
            : _allProjects.Where(p =>
                p.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                p.RootDirectory.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                p.TypeBadgeText.Contains(query, StringComparison.OrdinalIgnoreCase));

        foreach (var match in matches)
        {
            FilteredProjects.Add(match);
        }

        HasFilteredProjects = FilteredProjects.Count > 0;
    }
}

