using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal Ajustes globales del HUD (sin lógica de negocio en code-behind).
/// </summary>
public partial class GlobalSettingsWindow : FluentWindow
{
    public GlobalSettingsWindow()
    {
        InitializeComponent();
        ModalDialogLifecycle.Attach<HudWorkspaceViewModel>(
            this,
            (vm, onClose) =>
            {
                vm.GlobalSettingsCloseRequested += onClose;
                return () => vm.GlobalSettingsCloseRequested -= onClose;
            });
    }
}
