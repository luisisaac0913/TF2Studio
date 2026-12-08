using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal Selector de Color RGBA (sin lógica de negocio en code-behind).
/// </summary>
public partial class ColorPickerWindow : FluentWindow
{
    public ColorPickerWindow()
    {
        InitializeComponent();
        ModalDialogLifecycle.Attach<ColorPickerViewModel>(
            this,
            (vm, onClose) =>
            {
                vm.CloseRequested += onClose;
                return () => vm.CloseRequested -= onClose;
            });
    }
}
