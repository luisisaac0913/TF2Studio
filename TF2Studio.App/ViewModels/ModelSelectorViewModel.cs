using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TF2Studio.Application.Interfaces;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;

namespace TF2Studio.App.ViewModels;

/// <summary>
/// Pantalla 3 — Selector de Modelo (Arma vs Personaje) al crear o abrir un proyecto de tipo Modelo.
/// </summary>
public sealed partial class ModelSelectorViewModel : ObservableObject
{
    private readonly IProjectRepository _projectRepository;
    private readonly INavigationService _navigationService;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWeaponSelected))]
    [NotifyPropertyChangedFor(nameof(IsCharacterSelected))]
    private ModelCategory? _selectedCategory;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public ModelSelectorViewModel(
        StudioProject project,
        IProjectRepository projectRepository,
        INavigationService navigationService)
    {
        Project = project;
        _projectRepository = projectRepository;
        _navigationService = navigationService;
        _selectedCategory = project.SelectedModelCategory;

        if (_selectedCategory is not null)
        {
            UpdateStatus(_selectedCategory.Value);
        }
    }

    public StudioProject Project { get; }

    public bool IsWeaponSelected => SelectedCategory == ModelCategory.Weapon;
    public bool IsCharacterSelected => SelectedCategory == ModelCategory.Character;

    [RelayCommand]
    private Task SelectWeaponAsync() => SelectCategoryAsync(ModelCategory.Weapon);

    [RelayCommand]
    private Task SelectCharacterAsync() => SelectCategoryAsync(ModelCategory.Character);

    [RelayCommand]
    private void BackToHome() => _navigationService.NavigateToHome();

    private async Task SelectCategoryAsync(ModelCategory category)
    {
        SelectedCategory = category;
        Project.SelectedModelCategory = category;
        Project.UpdatedAtUtc = DateTimeOffset.UtcNow;

        var saveResult = await _projectRepository.SaveAsync(Project);
        if (saveResult.IsFailure)
        {
            StatusMessage = saveResult.ErrorMessage ?? "No se pudo guardar la categoría seleccionada.";
            return;
        }

        UpdateStatus(category);
        _navigationService.NavigateToModelWorkspace(Project);
    }

    private void UpdateStatus(ModelCategory category)
    {
        var label = category == ModelCategory.Weapon ? "Arma" : "Personaje";
        StatusMessage = $"Categoría '{label}' seleccionada.";
    }
}

