using System.Windows;
using System.Windows.Input;
using TF2Studio.HUD.Layout;

namespace TF2Studio.App.Behaviors;

/// <summary>
/// Habilita Zoom con rueda del ratón y Pan arrastrando con botón derecho (> 4 px) o botón central
/// sobre el lienzo sin lógica en code-behind, conservando el menú contextual si fue clic sin arrastre.
/// </summary>
public static class CanvasViewportBehavior
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(CanvasViewportBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty ZoomDeltaCommandProperty =
        DependencyProperty.RegisterAttached(
            "ZoomDeltaCommand",
            typeof(ICommand),
            typeof(CanvasViewportBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty PanDeltaCommandProperty =
        DependencyProperty.RegisterAttached(
            "PanDeltaCommand",
            typeof(ICommand),
            typeof(CanvasViewportBehavior),
            new PropertyMetadata(null));

    private static readonly DependencyProperty DragSessionProperty =
        DependencyProperty.RegisterAttached(
            "DragSession",
            typeof(PanSession),
            typeof(CanvasViewportBehavior),
            new PropertyMetadata(null));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    public static ICommand? GetZoomDeltaCommand(DependencyObject obj) => (ICommand?)obj.GetValue(ZoomDeltaCommandProperty);
    public static void SetZoomDeltaCommand(DependencyObject obj, ICommand? value) => obj.SetValue(ZoomDeltaCommandProperty, value);

    public static ICommand? GetPanDeltaCommand(DependencyObject obj) => (ICommand?)obj.GetValue(PanDeltaCommandProperty);
    public static void SetPanDeltaCommand(DependencyObject obj, ICommand? value) => obj.SetValue(PanDeltaCommandProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        element.PreviewMouseWheel -= OnPreviewMouseWheel;
        element.PreviewMouseRightButtonDown -= OnPreviewMouseRightButtonDown;
        element.PreviewMouseDown -= OnPreviewMouseDown;
        element.PreviewMouseMove -= OnPreviewMouseMove;
        element.PreviewMouseRightButtonUp -= OnPreviewMouseRightButtonUp;
        element.PreviewMouseUp -= OnPreviewMouseUp;
        element.LostMouseCapture -= OnLostMouseCapture;
        element.ContextMenuOpening -= OnContextMenuOpening;

        if (e.NewValue is true)
        {
            element.PreviewMouseWheel += OnPreviewMouseWheel;
            element.PreviewMouseRightButtonDown += OnPreviewMouseRightButtonDown;
            element.PreviewMouseDown += OnPreviewMouseDown;
            element.PreviewMouseMove += OnPreviewMouseMove;
            element.PreviewMouseRightButtonUp += OnPreviewMouseRightButtonUp;
            element.PreviewMouseUp += OnPreviewMouseUp;
            element.LostMouseCapture += OnLostMouseCapture;
            element.ContextMenuOpening += OnContextMenuOpening;
        }
    }

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not DependencyObject d)
        {
            return;
        }

        var cmd = GetZoomDeltaCommand(d);
        if (cmd?.CanExecute(e.Delta) == true)
        {
            cmd.Execute(e.Delta);
            e.Handled = true;
        }
    }

    private static void OnPreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement viewport)
        {
            return;
        }

        var pos = e.GetPosition(viewport);
        viewport.SetValue(DragSessionProperty, new PanSession
        {
            Button = MouseButton.Right,
            StartPoint = pos,
            LastPoint = pos,
            IsTracking = true,
            IsPanning = false,
            SuppressNextContextMenu = false
        });
    }

    private static void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle || sender is not FrameworkElement viewport)
        {
            return;
        }

        var pos = e.GetPosition(viewport);
        viewport.SetValue(DragSessionProperty, new PanSession
        {
            Button = MouseButton.Middle,
            StartPoint = pos,
            LastPoint = pos,
            IsTracking = true,
            IsPanning = true,
            PreviousCursor = viewport.Cursor
        });

        viewport.Cursor = Cursors.SizeAll;
        viewport.CaptureMouse();
        e.Handled = true;
    }

    private static void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement viewport ||
            viewport.GetValue(DragSessionProperty) is not PanSession session ||
            !session.IsTracking)
        {
            return;
        }

        var isButtonStillDown = session.Button == MouseButton.Right
            ? e.RightButton == MouseButtonState.Pressed
            : e.MiddleButton == MouseButtonState.Pressed;

        if (!isButtonStillDown)
        {
            EndPanSession(viewport, session);
            return;
        }

        var current = e.GetPosition(viewport);
        if (!session.IsPanning)
        {
            var dxTotal = current.X - session.StartPoint.X;
            var dyTotal = current.Y - session.StartPoint.Y;
            if (!HudCanvasViewportState.IsPanDragDistance(dxTotal, dyTotal))
            {
                return;
            }

            session.IsPanning = true;
            session.SuppressNextContextMenu = true;
            session.PreviousCursor = viewport.Cursor;
            viewport.Cursor = Cursors.SizeAll;
            viewport.CaptureMouse();
            session.LastPoint = current;
            e.Handled = true;
            return;
        }

        var dx = current.X - session.LastPoint.X;
        var dy = current.Y - session.LastPoint.Y;
        session.LastPoint = current;

        var cmd = GetPanDeltaCommand(viewport);
        var delta = new Vector(dx, dy);
        if (cmd?.CanExecute(delta) == true)
        {
            cmd.Execute(delta);
        }

        e.Handled = true;
    }

    private static void OnPreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement viewport ||
            viewport.GetValue(DragSessionProperty) is not PanSession session ||
            session.Button != MouseButton.Right)
        {
            return;
        }

        var wasPanning = session.IsPanning;
        EndPanSession(viewport, session);

        if (wasPanning)
        {
            session.SuppressNextContextMenu = true;
            e.Handled = true;
        }
    }

    private static void OnPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Middle ||
            sender is not FrameworkElement viewport ||
            viewport.GetValue(DragSessionProperty) is not PanSession session ||
            session.Button != MouseButton.Middle)
        {
            return;
        }

        EndPanSession(viewport, session);
        e.Handled = true;
    }

    private static void OnLostMouseCapture(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement viewport &&
            viewport.GetValue(DragSessionProperty) is PanSession session &&
            session.IsPanning)
        {
            EndPanSession(viewport, session);
        }
    }

    private static void OnContextMenuOpening(object sender, System.Windows.Controls.ContextMenuEventArgs e)
    {
        if (sender is FrameworkElement viewport &&
            viewport.GetValue(DragSessionProperty) is PanSession session &&
            session.SuppressNextContextMenu)
        {
            session.SuppressNextContextMenu = false;
            e.Handled = true;
        }
    }

    private static void EndPanSession(FrameworkElement viewport, PanSession session)
    {
        if (session.IsPanning)
        {
            viewport.Cursor = session.PreviousCursor;
            if (viewport.IsMouseCaptured)
            {
                viewport.ReleaseMouseCapture();
            }
        }

        session.IsTracking = false;
        session.IsPanning = false;
    }

    private sealed class PanSession
    {
        public MouseButton Button { get; init; }
        public Point StartPoint { get; init; }
        public Point LastPoint { get; set; }
        public bool IsTracking { get; set; }
        public bool IsPanning { get; set; }
        public bool SuppressNextContextMenu { get; set; }
        public Cursor? PreviousCursor { get; set; }
    }
}
