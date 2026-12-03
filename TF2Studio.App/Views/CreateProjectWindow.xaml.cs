using TF2Studio.App.ViewModels;
using Wpf.Ui.Controls;

namespace TF2Studio.App.Views;

/// <summary>
/// Modal Nuevo proyecto (sin lógica de negocio en code-behind).
/// </summary>
public partial class CreateProjectWindow : FluentWindow
{
    private CreateProjectViewModel? _subscribedViewModel;

    public CreateProjectWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, args) =>
        {
            if (_subscribedViewModel is not null)
            {
                _subscribedViewModel.CloseRequested -= OnCloseRequested;
            }

            _subscribedViewModel = args.NewValue as CreateProjectViewModel;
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

