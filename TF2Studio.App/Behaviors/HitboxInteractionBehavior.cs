using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace TF2Studio.App.Behaviors;

public enum HitboxDragMode
{
    None = 0,
    Move = 1,
    ResizeBottomRight = 2,
    ResizeBottomLeft = 3,
    ResizeTopRight = 4,
    ResizeTopLeft = 5
}

public interface IHudHitboxTarget
{
    double CanvasX { get; }
    double CanvasY { get; }
    double CanvasWidth { get; }
    double CanvasHeight { get; }
    void PreviewBounds(double x, double y, double width, double height);
}

/// <summary>
/// Habilita arrastre y redimensionado de hitboxes mediante Thumb sin lógica en code-behind de la vista.
/// </summary>
public static class HitboxInteractionBehavior
{
    private const double MinHitboxSize = 10.0;

    public static readonly DependencyProperty DragModeProperty =
        DependencyProperty.RegisterAttached(
            "DragMode",
            typeof(HitboxDragMode),
            typeof(HitboxInteractionBehavior),
            new PropertyMetadata(HitboxDragMode.None, OnDragModeChanged));

    public static readonly DependencyProperty SelectCommandProperty =
        DependencyProperty.RegisterAttached(
            "SelectCommand",
            typeof(ICommand),
            typeof(HitboxInteractionBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty CommitTransformCommandProperty =
        DependencyProperty.RegisterAttached(
            "CommitTransformCommand",
            typeof(ICommand),
            typeof(HitboxInteractionBehavior),
            new PropertyMetadata(null));

    private static readonly DependencyProperty StartSnapshotProperty =
        DependencyProperty.RegisterAttached(
            "StartSnapshot",
            typeof(HitboxSnapshot),
            typeof(HitboxInteractionBehavior),
            new PropertyMetadata(null));

    public static HitboxDragMode GetDragMode(DependencyObject obj) =>
        (HitboxDragMode)obj.GetValue(DragModeProperty);

    public static void SetDragMode(DependencyObject obj, HitboxDragMode value) =>
        obj.SetValue(DragModeProperty, value);

    public static ICommand? GetSelectCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(SelectCommandProperty);

    public static void SetSelectCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(SelectCommandProperty, value);

    public static ICommand? GetCommitTransformCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(CommitTransformCommandProperty);

    public static void SetCommitTransformCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(CommitTransformCommandProperty, value);

    private static void OnDragModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Thumb thumb)
        {
            return;
        }

        thumb.DragStarted -= OnDragStarted;
        thumb.DragDelta -= OnDragDelta;
        thumb.DragCompleted -= OnDragCompleted;

        if ((HitboxDragMode)e.NewValue != HitboxDragMode.None)
        {
            thumb.DragStarted += OnDragStarted;
            thumb.DragDelta += OnDragDelta;
            thumb.DragCompleted += OnDragCompleted;
        }
    }

    private static void OnDragStarted(object sender, DragStartedEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.DataContext is not IHudHitboxTarget target)
        {
            return;
        }

        var selectCmd = GetSelectCommand(thumb);
        if (selectCmd?.CanExecute(target) == true)
        {
            selectCmd.Execute(target);
        }

        thumb.SetValue(
            StartSnapshotProperty,
            new HitboxSnapshot(target.CanvasX, target.CanvasY, target.CanvasWidth, target.CanvasHeight));
    }

    private static void OnDragDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.DataContext is not IHudHitboxTarget target)
        {
            return;
        }

        var mode = GetDragMode(thumb);
        var x = target.CanvasX;
        var y = target.CanvasY;
        var w = target.CanvasWidth;
        var h = target.CanvasHeight;

        switch (mode)
        {
            case HitboxDragMode.Move:
                target.PreviewBounds(x + e.HorizontalChange, y + e.VerticalChange, w, h);
                break;

            case HitboxDragMode.ResizeBottomRight:
                target.PreviewBounds(x, y, Math.Max(MinHitboxSize, w + e.HorizontalChange), Math.Max(MinHitboxSize, h + e.VerticalChange));
                break;

            case HitboxDragMode.ResizeBottomLeft:
            {
                var nextW = Math.Max(MinHitboxSize, w - e.HorizontalChange);
                var nextX = x + (w - nextW);
                target.PreviewBounds(nextX, y, nextW, Math.Max(MinHitboxSize, h + e.VerticalChange));
                break;
            }

            case HitboxDragMode.ResizeTopRight:
            {
                var nextH = Math.Max(MinHitboxSize, h - e.VerticalChange);
                var nextY = y + (h - nextH);
                target.PreviewBounds(x, nextY, Math.Max(MinHitboxSize, w + e.HorizontalChange), nextH);
                break;
            }

            case HitboxDragMode.ResizeTopLeft:
            {
                var nextW = Math.Max(MinHitboxSize, w - e.HorizontalChange);
                var nextH = Math.Max(MinHitboxSize, h - e.VerticalChange);
                target.PreviewBounds(x + (w - nextW), y + (h - nextH), nextW, nextH);
                break;
            }
        }
    }

    private static void OnDragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.DataContext is not IHudHitboxTarget target)
        {
            return;
        }

        var snapshot = (HitboxSnapshot?)thumb.GetValue(StartSnapshotProperty);
        thumb.SetValue(StartSnapshotProperty, null);

        if (snapshot is null)
        {
            return;
        }

        var moved = Math.Abs(snapshot.X - target.CanvasX) > 0.01 ||
                    Math.Abs(snapshot.Y - target.CanvasY) > 0.01 ||
                    Math.Abs(snapshot.Width - target.CanvasWidth) > 0.01 ||
                    Math.Abs(snapshot.Height - target.CanvasHeight) > 0.01;

        if (!moved)
        {
            return;
        }

        var commitCmd = GetCommitTransformCommand(thumb);
        var payload = new HitboxTransformCommit(target, snapshot.X, snapshot.Y, snapshot.Width, snapshot.Height);
        if (commitCmd?.CanExecute(payload) == true)
        {
            commitCmd.Execute(payload);
        }
    }

    private sealed record HitboxSnapshot(double X, double Y, double Width, double Height);
}

public sealed record HitboxTransformCommit(
    IHudHitboxTarget Target,
    double OldX,
    double OldY,
    double OldWidth,
    double OldHeight);
