using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal Editor de ClientScheme (sin lógica de negocio en code-behind).
/// </summary>
public partial class ClientSchemeEditorWindow : FluentWindow
{
    public ClientSchemeEditorWindow()
    {
        InitializeComponent();
        ModalDialogLifecycle.Attach<ClientSchemeEditorViewModel>(
            this,
            (vm, onClose) =>
            {
                vm.CloseRequested += onClose;
                return () => vm.CloseRequested -= onClose;
            });
    }
}
