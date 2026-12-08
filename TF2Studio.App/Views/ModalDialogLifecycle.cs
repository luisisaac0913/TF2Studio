using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using TF2Studio.Application.Common;

namespace TF2Studio.App.Views;

/// <summary>
/// Enlaza de forma segura el evento de cierre del ViewModel con el ciclo de vida de una <see cref="Window"/> WPF:
/// desuscribe todos los eventos al cerrarse la ventana y protege la asignación única de <see cref="Window.DialogResult"/>.
/// </summary>
internal static class ModalDialogLifecycle
{
    public static void Attach<TViewModel>(
        Window window,
        Func<TViewModel, Action<bool>, Action> subscribeCloseRequested)
        where TViewModel : class
    {
        var guard = new ModalDialogCloseGuard();
        TViewModel? currentViewModel = null;
        Action? unsubscribeViewModel = null;

        void OnCloseRequested(bool accepted)
        {
            var action = guard.TryBeginClose(
                window.IsLoaded,
                window.IsVisible,
                ComponentDispatcher.IsThreadModal);

            switch (action)
            {
                case ModalCloseAction.SetDialogResult:
                    try
                    {
                        window.DialogResult = accepted;
                    }
                    catch (InvalidOperationException)
                    {
                        if (!guard.IsClosing && !guard.IsClosed)
                        {
                            window.Close();
                        }
                    }
                    break;

                case ModalCloseAction.CloseWindow:
                    window.Close();
                    break;
            }
        }

        void DetachViewModel()
        {
            unsubscribeViewModel?.Invoke();
            unsubscribeViewModel = null;
            currentViewModel = null;
        }

        void BindViewModel(object? dataContext)
        {
            var nextViewModel = dataContext as TViewModel;
            if (ReferenceEquals(currentViewModel, nextViewModel))
            {
                return;
            }

            DetachViewModel();

            if (nextViewModel is not null)
            {
                currentViewModel = nextViewModel;
                unsubscribeViewModel = subscribeCloseRequested(nextViewModel, OnCloseRequested);
            }
        }

        void OnDataContextChanged(object _, DependencyPropertyChangedEventArgs args)
        {
            if (guard.IsClosed)
            {
                return;
            }

            BindViewModel(args.NewValue);
        }

        void OnClosing(object? _, CancelEventArgs args)
        {
            if (args.Cancel)
            {
                guard.NotifyClosingCancelled();
                return;
            }

            guard.NotifyClosing();
        }

        void OnClosed(object? _, EventArgs __)
        {
            guard.NotifyClosed();
            window.DataContextChanged -= OnDataContextChanged;
            window.Closing -= OnClosing;
            window.Closed -= OnClosed;
            DetachViewModel();
        }

        window.DataContextChanged += OnDataContextChanged;
        window.Closing += OnClosing;
        window.Closed += OnClosed;

        BindViewModel(window.DataContext);
    }
}

