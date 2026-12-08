using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal Propiedades de elemento VDF (sin lógica de negocio en code-behind).
/// </summary>
public partial class ElementDetailWindow : FluentWindow
{
    public ElementDetailWindow()
    {
        InitializeComponent();
        ModalDialogLifecycle.Attach<ElementDetailViewModel>(
            this,
            (vm, onClose) =>
            {
                vm.CloseRequested += onClose;
                return () => vm.CloseRequested -= onClose;
            });
    }
}
