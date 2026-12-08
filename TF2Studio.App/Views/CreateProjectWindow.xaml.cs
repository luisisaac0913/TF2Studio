using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal para crear un nuevo proyecto HUD (sin lógica de negocio en code-behind).
/// </summary>
public partial class CreateProjectWindow : FluentWindow
{
    public CreateProjectWindow()
    {
        InitializeComponent();
        ModalDialogLifecycle.Attach<CreateProjectViewModel>(
            this,
            (vm, onClose) =>
            {
                vm.CloseRequested += onClose;
                return () => vm.CloseRequested -= onClose;
            });
    }
}
