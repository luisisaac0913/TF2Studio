using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal Exportar HUD a TF2 o ZIP (sin lógica de negocio en code-behind).
/// </summary>
public partial class ExportHudWindow : FluentWindow
{
    public ExportHudWindow()
    {
        InitializeComponent();
        ModalDialogLifecycle.Attach<ExportHudViewModel>(
            this,
            (vm, onClose) =>
            {
                vm.CloseRequested += onClose;
                return () => vm.CloseRequested -= onClose;
            });
    }
}
