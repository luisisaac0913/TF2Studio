using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TF2Studio.Core.Validation;

namespace TF2Studio.App.ViewModels;

public sealed partial class RenameProjectViewModel : ObservableObject
{
    [ObservableProperty]
    private string _newName;

    [ObservableProperty]
    private string _validationMessage = string.Empty;

    public RenameProjectViewModel(string currentName)
    {
        _newName = currentName;
    }

    public event Action<bool>? CloseRequested;

    [RelayCommand]
    private void Confirm()
    {
        var validation = ProjectValidator.ValidateProjectName(NewName);
        if (validation.IsFailure)
        {
            ValidationMessage = validation.ErrorMessage!;
            return;
        }

        NewName = validation.Value!;
        ValidationMessage = string.Empty;
        CloseRequested?.Invoke(true);
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(false);
}

