using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal para renombrar un proyecto HUD existente (sin lógica de negocio en code-behind).
/// </summary>
public partial class RenameProjectWindow : FluentWindow
{
    public RenameProjectWindow()
    {
        InitializeComponent();
        ModalDialogLifecycle.Attach<RenameProjectViewModel>(
            this,
            (vm, onClose) =>
            {
                vm.CloseRequested += onClose;
                return () => vm.CloseRequested -= onClose;
            });
    }
}
