using System.ComponentModel;
using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Ventana modal del menú Proyecto (Sonidos, Viewmodels/Visual, Sensibilidad por clase y Resumen CFG).
/// Libre de lógica de negocio en code-behind (MVVM estricto).
/// </summary>
public partial class ProjectExtrasWindow : FluentWindow
{
    private ProjectExtrasViewModel? _subscribedViewModel;

    public ProjectExtrasWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, args) =>
        {
            if (_subscribedViewModel is not null)
            {
                _subscribedViewModel.CloseRequested -= OnCloseRequested;
            }

            _subscribedViewModel = args.NewValue as ProjectExtrasViewModel;
            if (_subscribedViewModel is not null)
            {
                _subscribedViewModel.CloseRequested += OnCloseRequested;
            }
        };
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _subscribedViewModel?.StopAudioPreview();
        base.OnClosing(e);
    }

    private void OnCloseRequested(bool accepted)
    {
        DialogResult = accepted;
        Close();
    }
}

