using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TF2Studio.App.ViewModels;

public sealed partial class ConfirmDeleteViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _deleteFromDisk;

    public ConfirmDeleteViewModel(string projectName, bool existsOnDisk)
    {
        ProjectName = projectName;
        ExistsOnDisk = existsOnDisk;
    }

    public string ProjectName { get; }
    public bool ExistsOnDisk { get; }

    public event Action<bool>? CloseRequested;

    [RelayCommand]
    private void Confirm() => CloseRequested?.Invoke(true);

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(false);
}

