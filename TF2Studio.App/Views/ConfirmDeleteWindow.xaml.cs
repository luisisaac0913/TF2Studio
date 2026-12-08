using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal de confirmación para eliminar un proyecto HUD (sin lógica de negocio en code-behind).
/// </summary>
public partial class ConfirmDeleteWindow : FluentWindow
{
    public ConfirmDeleteWindow()
    {
        InitializeComponent();
        ModalDialogLifecycle.Attach<ConfirmDeleteViewModel>(
            this,
            (vm, onClose) =>
            {
                vm.CloseRequested += onClose;
                return () => vm.CloseRequested -= onClose;
            });
    }
}
