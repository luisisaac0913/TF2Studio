using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal de edición en detalle de un único elemento (sin lógica de negocio en code-behind).
/// </summary>
public partial class ElementDetailWindow : FluentWindow
{
    private ElementDetailViewModel? _subscribedViewModel;

    public ElementDetailWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, args) =>
        {
            if (_subscribedViewModel is not null)
            {
                _subscribedViewModel.CloseRequested -= OnCloseRequested;
            }

            _subscribedViewModel = args.NewValue as ElementDetailViewModel;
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

