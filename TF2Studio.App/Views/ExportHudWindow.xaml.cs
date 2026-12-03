using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal de exportación e instalación segura en tf/custom/ (sin lógica de negocio en code-behind).
/// </summary>
public partial class ExportHudWindow : FluentWindow
{
    private ExportHudViewModel? _subscribedViewModel;

    public ExportHudWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, args) =>
        {
            if (_subscribedViewModel is not null)
            {
                _subscribedViewModel.CloseRequested -= OnCloseRequested;
            }

            _subscribedViewModel = args.NewValue as ExportHudViewModel;
            if (_subscribedViewModel is not null)
            {
                _subscribedViewModel.CloseRequested += OnCloseRequested;
            }
        };
    }

    private void OnCloseRequested(bool accepted)
    {
        DialogResult = accepted;
        Close();
    }
}

