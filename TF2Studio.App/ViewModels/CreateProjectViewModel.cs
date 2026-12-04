using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TF2Studio.Application.Interfaces;
using TF2Studio.Application.UseCases;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.Core.Validation;

namespace TF2Studio.App.ViewModels;

public sealed partial class CreateProjectViewModel : ObservableObject
{
    private readonly CreateProjectUseCase _createProjectUseCase;
    private readonly IFolderPickerService _folderPickerService;
    private readonly IUserPreferencesStore _preferencesStore;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private string _projectName = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private string _projectLocation = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHudSelected))]
    [NotifyPropertyChangedFor(nameof(IsModelSelected))]
    private ProjectType _selectedType = ProjectType.Hud;

    [ObservableProperty]
    private string _validationMessage = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    private bool _isBusy;

    public CreateProjectViewModel(
        CreateProjectUseCase createProjectUseCase,
        IFolderPickerService folderPickerService,
        IUserPreferencesStore preferencesStore)
    {
        _createProjectUseCase = createProjectUseCase;
        _folderPickerService = folderPickerService;
        _preferencesStore = preferencesStore;

        ProjectLocation = ProjectValidator.GetDefaultProjectsDirectory();

        _ = LoadDefaultDirectoryAsync();
    }

    public event Action<bool>? CloseRequested;
    public StudioProject? CreatedProject { get; private set; }

    public bool IsHudSelected => SelectedType == ProjectType.Hud;
    public bool IsModelSelected => SelectedType == ProjectType.Model;

    partial void OnProjectNameChanged(string value) => ValidateLive();
    partial void OnProjectLocationChanged(string value) => ValidateLive();

    [RelayCommand]
    private void SelectHud() => SelectedType = ProjectType.Hud;

    [RelayCommand]
    private void SelectModel() => SelectedType = ProjectType.Model;

    [RelayCommand]
    private void BrowseLocation()
    {
        var picked = _folderPickerService.PickFolder(
            ProjectLocation,
            "Seleccionar ubicación para el proyecto");

        if (!string.IsNullOrWhiteSpace(picked))
        {
            ProjectLocation = picked;
        }
    }

    private bool CanCreate() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync()
    {
        if (!ValidateLive())
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _createProjectUseCase.ExecuteAsync(
                new CreateProjectRequest(ProjectName, ProjectLocation, SelectedType));

            if (result.IsFailure)
            {
                ValidationMessage = result.ErrorMessage ?? "No se pudo crear el proyecto.";
                return;
            }

            CreatedProject = result.Value;
            await SaveDefaultDirectoryAsync(ProjectLocation);
            CloseRequested?.Invoke(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(false);

    private bool ValidateLive()
    {
        var nameResult = ProjectValidator.ValidateProjectName(ProjectName);
        if (nameResult.IsFailure)
        {
            ValidationMessage = nameResult.ErrorMessage!;
            return false;
        }

        var locationResult = ProjectValidator.ValidateParentDirectory(ProjectLocation);
        if (locationResult.IsFailure)
        {
            ValidationMessage = locationResult.ErrorMessage!;
            return false;
        }

        ValidationMessage = string.Empty;
        return true;
    }

    private async Task LoadDefaultDirectoryAsync()
    {
        var prefsResult = await _preferencesStore.LoadAsync();
        if (prefsResult.IsSuccess && prefsResult.Value is not null)
        {
            ProjectLocation = ProjectValidator.ResolveSafeProjectsDirectory(prefsResult.Value.DefaultProjectsDirectory);
        }
        else
        {
            ProjectLocation = ProjectValidator.GetDefaultProjectsDirectory();
        }
    }

    private async Task SaveDefaultDirectoryAsync(string directory)
    {
        if (ProjectValidator.IsTemporaryDirectory(directory))
        {
            return;
        }

        var prefsResult = await _preferencesStore.LoadAsync();
        var prefs = prefsResult.IsSuccess && prefsResult.Value is not null
            ? prefsResult.Value
            : new UserPreferences();

        prefs.DefaultProjectsDirectory = directory.Trim();
        await _preferencesStore.SaveAsync(prefs);
    }
}
