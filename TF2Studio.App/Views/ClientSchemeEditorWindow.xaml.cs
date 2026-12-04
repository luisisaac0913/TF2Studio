using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Ventana modal para editar colores y fuentes globales de resource/clientscheme.res.
/// Libre de lógica de negocio en code-behind (MVVM estricto).
/// </summary>
public partial class ClientSchemeEditorWindow : FluentWindow
{
    private ClientSchemeEditorViewModel? _subscribedViewModel;

    public ClientSchemeEditorWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, args) =>
        {
            if (_subscribedViewModel is not null)
            {
                _subscribedViewModel.CloseRequested -= OnCloseRequested;
            }

            _subscribedViewModel = args.NewValue as ClientSchemeEditorViewModel;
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

