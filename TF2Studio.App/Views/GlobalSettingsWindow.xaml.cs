using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal Ajustes globales del HUD (sin lógica de negocio en code-behind).
/// </summary>
public partial class GlobalSettingsWindow : FluentWindow
{
    private HudWorkspaceViewModel? _subscribedViewModel;

    public GlobalSettingsWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, args) =>
        {
            if (_subscribedViewModel is not null)
            {
                _subscribedViewModel.GlobalSettingsCloseRequested -= OnCloseRequested;
            }

            _subscribedViewModel = args.NewValue as HudWorkspaceViewModel;
            if (_subscribedViewModel is not null)
            {
                _subscribedViewModel.GlobalSettingsCloseRequested += OnCloseRequested;
            }
        };
    }

    private void OnCloseRequested(bool accepted)
    {
        DialogResult = accepted;
        Close();
    }
}

