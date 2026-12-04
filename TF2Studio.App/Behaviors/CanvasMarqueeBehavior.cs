using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace TF2Studio.App.Behaviors;

public sealed record MarqueeUpdateArgs(double X, double Y, double Width, double Height, bool IsActive);

public sealed record MarqueeCommitArgs(double X, double Y, double Width, double Height, bool IsShiftPressed);

/// <summary>
/// Habilita la selección por recuadro de arrastre (marquee) sobre el fondo vacío del lienzo sin lógica en code-behind.
/// </summary>
public static class CanvasMarqueeBehavior
{
    private const double MinDragThreshold = 4.0;

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(CanvasMarqueeBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty UpdateMarqueeCommandProperty =
        DependencyProperty.RegisterAttached(
            "UpdateMarqueeCommand",
            typeof(ICommand),
            typeof(CanvasMarqueeBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty CommitMarqueeCommandProperty =
        DependencyProperty.RegisterAttached(
            "CommitMarqueeCommand",
            typeof(ICommand),
            typeof(CanvasMarqueeBehavior),
            new PropertyMetadata(null));

    private static readonly DependencyProperty MarqueeSessionProperty =
        DependencyProperty.RegisterAttached(
            "MarqueeSession",
            typeof(MarqueeSession),
            typeof(CanvasMarqueeBehavior),
            new PropertyMetadata(null));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    public static ICommand? GetUpdateMarqueeCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(UpdateMarqueeCommandProperty);

    public static void SetUpdateMarqueeCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(UpdateMarqueeCommandProperty, value);

    public static ICommand? GetCommitMarqueeCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(CommitMarqueeCommandProperty);

    public static void SetCommitMarqueeCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(CommitMarqueeCommandProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        element.MouseLeftButtonDown -= OnMouseLeftButtonDown;
        element.MouseMove -= OnMouseMove;
        element.MouseLeftButtonUp -= OnMouseLeftButtonUp;
        element.LostMouseCapture -= OnLostMouseCapture;

        if (e.NewValue is true)
        {
            element.MouseLeftButtonDown += OnMouseLeftButtonDown;
            element.MouseMove += OnMouseMove;
            element.MouseLeftButtonUp += OnMouseLeftButtonUp;
            element.LostMouseCapture += OnLostMouseCapture;
        }
    }

    private static void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement element)
        {
            return;
        }

        // Si el clic ocurrió sobre un Thumb de elemento/manija, no iniciar marquee
        if (HasAncestorOfType<Thumb>(e.OriginalSource as DependencyObject))
        {
            return;
        }

        var start = ClampToBounds(e.GetPosition(element), element);
        element.SetValue(MarqueeSessionProperty, new MarqueeSession(start));
        element.CaptureMouse();

        var updateCmd = GetUpdateMarqueeCommand(element);
        if (updateCmd?.CanExecute(new MarqueeUpdateArgs(start.X, start.Y, 0, 0, true)) == true)
        {
            updateCmd.Execute(new MarqueeUpdateArgs(start.X, start.Y, 0, 0, true));
        }

        e.Handled = true;
    }

    private static void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement element ||
            element.GetValue(MarqueeSessionProperty) is not MarqueeSession session ||
            e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var current = ClampToBounds(e.GetPosition(element), element);
        session.Current = current;

        var rect = BuildRect(session.Start, current);
        var updateCmd = GetUpdateMarqueeCommand(element);
        var args = new MarqueeUpdateArgs(rect.X, rect.Y, rect.Width, rect.Height, true);
        if (updateCmd?.CanExecute(args) == true)
        {
            updateCmd.Execute(args);
        }
    }

    private static void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement element ||
            element.GetValue(MarqueeSessionProperty) is not MarqueeSession session)
        {
            return;
        }

        var current = ClampToBounds(e.GetPosition(element), element);
        element.SetValue(MarqueeSessionProperty, null);
        if (element.IsMouseCaptured)
        {
            element.ReleaseMouseCapture();
        }

        var updateCmd = GetUpdateMarqueeCommand(element);
        var clearArgs = new MarqueeUpdateArgs(0, 0, 0, 0, false);
        if (updateCmd?.CanExecute(clearArgs) == true)
        {
            updateCmd.Execute(clearArgs);
        }

        var rect = BuildRect(session.Start, current);
        if (rect.Width >= MinDragThreshold || rect.Height >= MinDragThreshold)
        {
            var commitCmd = GetCommitMarqueeCommand(element);
            var commitArgs = new MarqueeCommitArgs(
                rect.X,
                rect.Y,
                rect.Width,
                rect.Height,
                Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            if (commitCmd?.CanExecute(commitArgs) == true)
            {
                commitCmd.Execute(commitArgs);
            }
        }

        e.Handled = true;
    }

    private static void OnLostMouseCapture(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement element ||
            element.GetValue(MarqueeSessionProperty) is null)
        {
            return;
        }

        element.SetValue(MarqueeSessionProperty, null);
        var updateCmd = GetUpdateMarqueeCommand(element);
        var clearArgs = new MarqueeUpdateArgs(0, 0, 0, 0, false);
        if (updateCmd?.CanExecute(clearArgs) == true)
        {
            updateCmd.Execute(clearArgs);
        }
    }

    private static Point ClampToBounds(Point pt, FrameworkElement element) =>
        new(Math.Clamp(pt.X, 0.0, element.ActualWidth), Math.Clamp(pt.Y, 0.0, element.ActualHeight));

    private static Rect BuildRect(Point a, Point b)
    {
        var x = Math.Min(a.X, b.X);
        var y = Math.Min(a.Y, b.Y);
        var w = Math.Abs(b.X - a.X);
        var h = Math.Abs(b.Y - a.Y);
        return new Rect(x, y, w, h);
    }

    private static bool HasAncestorOfType<T>(DependencyObject? origin) where T : DependencyObject
    {
        var current = origin;
        while (current is not null)
        {
            if (current is T)
            {
                return true;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return false;
    }

    private sealed class MarqueeSession(Point start)
    {
        public Point Start { get; } = start;
        public Point Current { get; set; } = start;
    }
}

