using System.ComponentModel;
using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal Extras del proyecto: Pantalla de carga, Hitsound, Killsound y VPK (sin lógica de negocio en code-behind).
/// </summary>
public partial class ProjectExtrasWindow : FluentWindow
{
    public ProjectExtrasWindow()
    {
        InitializeComponent();
        ModalDialogLifecycle.Attach<ProjectExtrasViewModel>(
            this,
            (vm, onClose) =>
            {
                vm.CloseRequested += onClose;
                return () => vm.CloseRequested -= onClose;
            });
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        (DataContext as ProjectExtrasViewModel)?.StopAudioPreview();
        base.OnClosing(e);
    }
}
