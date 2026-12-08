namespace TF2Studio.Application.Common;

/// <summary>
/// Acción segura que debe ejecutar una ventana modal ante una petición de cierre.
/// </summary>
public enum ModalCloseAction
{
    None,
    SetDialogResult,
    CloseWindow
}

/// <summary>
/// Máquina de estados pura para proteger el ciclo de vida de cierre en ventanas modales WPF,
/// evitando asignar <c>DialogResult</c> más de una vez, fuera de contexto modal o tras cerrar.
/// </summary>
public sealed class ModalDialogCloseGuard
{
    public bool IsClosing { get; private set; }
    public bool IsClosed { get; private set; }
    public bool HasHandledClose { get; private set; }

    public ModalCloseAction TryBeginClose(bool isLoaded, bool isVisible, bool isShowingModally)
    {
        if (IsClosed || IsClosing || HasHandledClose || !isLoaded || !isVisible)
        {
            return ModalCloseAction.None;
        }

        HasHandledClose = true;
        return isShowingModally ? ModalCloseAction.SetDialogResult : ModalCloseAction.CloseWindow;
    }

    public void NotifyClosing()
    {
        if (!IsClosed)
        {
            IsClosing = true;
        }
    }

    public void NotifyClosingCancelled()
    {
        if (!IsClosed)
        {
            IsClosing = false;
            HasHandledClose = false;
        }
    }

    public void NotifyClosed()
    {
        IsClosing = false;
        IsClosed = true;
    }
}

