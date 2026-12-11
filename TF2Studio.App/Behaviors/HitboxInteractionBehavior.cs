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
    bool CanMoveOrResize { get; }
    void PreviewBounds(double x, double y, double width, double height);

    bool TryGetMovementBounds(
        double canvasWidth,
        double canvasHeight,
        out double minX,
        out double minY,
        out double maxX,
        out double maxY)
    {
        minX = 0.0;
        minY = 0.0;
        maxX = canvasWidth;
        maxY = canvasHeight;
        return false;
    }
}

/// <summary>
/// Habilita arrastre y redimensionado de hitboxes mediante Thumb sin lógica en code-behind de la vista.
/// </summary>
public static class HitboxInteractionBehavior
{
    private const double MinHitboxSize = 10.0;

    public static readonly DependencyProperty CanvasWidthProperty =
        DependencyProperty.RegisterAttached(
            "CanvasWidth",
            typeof(double),
            typeof(HitboxInteractionBehavior),
            new PropertyMetadata(854.0));

    public static readonly DependencyProperty CanvasHeightProperty =
        DependencyProperty.RegisterAttached(
            "CanvasHeight",
            typeof(double),
            typeof(HitboxInteractionBehavior),
            new PropertyMetadata(480.0));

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

    public static readonly DependencyProperty BatchDragDeltaCommandProperty =
        DependencyProperty.RegisterAttached(
            "BatchDragDeltaCommand",
            typeof(ICommand),
            typeof(HitboxInteractionBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty SnapCommandProperty =
        DependencyProperty.RegisterAttached(
            "SnapCommand",
            typeof(ICommand),
            typeof(HitboxInteractionBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty ClearSnapCommandProperty =
        DependencyProperty.RegisterAttached(
            "ClearSnapCommand",
            typeof(ICommand),
            typeof(HitboxInteractionBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty DragStartedCommandProperty =
        DependencyProperty.RegisterAttached(
            "DragStartedCommand",
            typeof(ICommand),
            typeof(HitboxInteractionBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty DragCompletedCommandProperty =
        DependencyProperty.RegisterAttached(
            "DragCompletedCommand",
            typeof(ICommand),
            typeof(HitboxInteractionBehavior),
            new PropertyMetadata(null));

    private static readonly DependencyProperty StartSnapshotProperty =
        DependencyProperty.RegisterAttached(
            "StartSnapshot",
            typeof(HitboxSnapshot),
            typeof(HitboxInteractionBehavior),
            new PropertyMetadata(null));

    public static double GetCanvasWidth(DependencyObject obj) =>
        (double)obj.GetValue(CanvasWidthProperty);

    public static void SetCanvasWidth(DependencyObject obj, double value) =>
        obj.SetValue(CanvasWidthProperty, value);

    public static double GetCanvasHeight(DependencyObject obj) =>
        (double)obj.GetValue(CanvasHeightProperty);

    public static void SetCanvasHeight(DependencyObject obj, double value) =>
        obj.SetValue(CanvasHeightProperty, value);

    public static ICommand? GetBatchDragDeltaCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(BatchDragDeltaCommandProperty);

    public static void SetBatchDragDeltaCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(BatchDragDeltaCommandProperty, value);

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

    public static ICommand? GetSnapCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(SnapCommandProperty);

    public static void SetSnapCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(SnapCommandProperty, value);

    public static ICommand? GetClearSnapCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(ClearSnapCommandProperty);

    public static void SetClearSnapCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(ClearSnapCommandProperty, value);

    public static ICommand? GetDragStartedCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(DragStartedCommandProperty);

    public static void SetDragStartedCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(DragStartedCommandProperty, value);

    public static ICommand? GetDragCompletedCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(DragCompletedCommandProperty);

    public static void SetDragCompletedCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(DragCompletedCommandProperty, value);

    private static void OnDragModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Thumb thumb)
        {
            return;
        }

        thumb.DragStarted -= OnDragStarted;
        thumb.DragDelta -= OnDragDelta;
        thumb.DragCompleted -= OnDragCompleted;
        thumb.PreviewMouseRightButtonDown -= OnPreviewMouseRightButtonDown;

        if ((HitboxDragMode)e.NewValue != HitboxDragMode.None)
        {
            thumb.DragStarted += OnDragStarted;
            thumb.DragDelta += OnDragDelta;
            thumb.DragCompleted += OnDragCompleted;
            thumb.PreviewMouseRightButtonDown += OnPreviewMouseRightButtonDown;
        }
    }

    private static void OnPreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.DataContext is not IHudHitboxTarget target)
        {
            return;
        }

        ExecuteSelectCommand(thumb, target, isShiftPressed: false);
    }

    private static void ExecuteSelectCommand(Thumb thumb, IHudHitboxTarget target, bool isShiftPressed)
    {
        var selectCmd = GetSelectCommand(thumb);
        if (selectCmd is null)
        {
            return;
        }

        var req = new HitboxSelectRequest(target, isShiftPressed);
        if (selectCmd.CanExecute(req))
        {
            selectCmd.Execute(req);
        }
        else if (selectCmd.CanExecute(target))
        {
            selectCmd.Execute(target);
        }
    }

    private static void OnDragStarted(object sender, DragStartedEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.DataContext is not IHudHitboxTarget target)
        {
            return;
        }

        var isShiftPressed = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        ExecuteSelectCommand(thumb, target, isShiftPressed);

        if (!target.CanMoveOrResize)
        {
            thumb.SetValue(StartSnapshotProperty, null);
            return;
        }

        thumb.SetValue(
            StartSnapshotProperty,
            new HitboxSnapshot(target.CanvasX, target.CanvasY, target.CanvasWidth, target.CanvasHeight)
            {
                VirtualX = target.CanvasX,
                VirtualY = target.CanvasY,
                LastAppliedX = target.CanvasX,
                LastAppliedY = target.CanvasY
            });

        var dragStartedCmd = GetDragStartedCommand(thumb);
        if (dragStartedCmd?.CanExecute(target) == true)
        {
            dragStartedCmd.Execute(target);
        }
    }

    private static void OnDragDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.DataContext is not IHudHitboxTarget target || !target.CanMoveOrResize)
        {
            return;
        }

        var canvasWidth = Math.Max(100.0, GetCanvasWidth(thumb));
        var canvasHeight = Math.Max(100.0, GetCanvasHeight(thumb));
        var hasStrictBounds = target.TryGetMovementBounds(
            canvasWidth,
            canvasHeight,
            out var minX,
            out var minY,
            out var maxX,
            out var maxY);
        if (!hasStrictBounds)
        {
            minX = 0.0;
            minY = 0.0;
            maxX = canvasWidth;
            maxY = canvasHeight;
        }

        var availableW = Math.Max(MinHitboxSize, maxX - minX);
        var availableH = Math.Max(MinHitboxSize, maxY - minY);
        var effectiveMinW = Math.Min(MinHitboxSize, availableW);
        var effectiveMinH = Math.Min(MinHitboxSize, availableH);
        var mode = GetDragMode(thumb);
        var x = target.CanvasX;
        var y = target.CanvasY;
        var w = target.CanvasWidth;
        var h = target.CanvasHeight;

        switch (mode)
        {
            case HitboxDragMode.Move:
            {
                var snapshot = (HitboxSnapshot?)thumb.GetValue(StartSnapshotProperty);
                var baseX = snapshot?.VirtualX ?? x;
                var baseY = snapshot?.VirtualY ?? y;
                var prevAppliedX = snapshot?.LastAppliedX ?? x;
                var prevAppliedY = snapshot?.LastAppliedY ?? y;

                var clampedW = hasStrictBounds ? Math.Clamp(w, effectiveMinW, availableW) : w;
                var clampedH = hasStrictBounds ? Math.Clamp(h, effectiveMinH, availableH) : h;
                var nextX = Math.Clamp(baseX + e.HorizontalChange, minX, Math.Max(minX, maxX - clampedW));
                var nextY = Math.Clamp(baseY + e.VerticalChange, minY, Math.Max(minY, maxY - clampedH));
                if (snapshot is not null)
                {
                    snapshot.VirtualX = nextX;
                    snapshot.VirtualY = nextY;
                }

                var appliedX = nextX;
                var appliedY = nextY;

                var snapCmd = GetSnapCommand(thumb);
                if (snapCmd is not null)
                {
                    var disableSnap = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
                    var request = new HitboxSnapRequest(
                        target,
                        nextX,
                        nextY,
                        clampedW,
                        clampedH,
                        disableSnap,
                        (adjustedX, adjustedY) =>
                        {
                            appliedX = Math.Clamp(adjustedX, minX, Math.Max(minX, maxX - clampedW));
                            appliedY = Math.Clamp(adjustedY, minY, Math.Max(minY, maxY - clampedH));
                            target.PreviewBounds(appliedX, appliedY, clampedW, clampedH);
                        });
                    if (snapCmd.CanExecute(request))
                    {
                        snapCmd.Execute(request);
                    }
                    else
                    {
                        target.PreviewBounds(nextX, nextY, clampedW, clampedH);
                    }
                }
                else
                {
                    target.PreviewBounds(nextX, nextY, clampedW, clampedH);
                }

                var dx = appliedX - prevAppliedX;
                var dy = appliedY - prevAppliedY;
                if (snapshot is not null)
                {
                    snapshot.LastAppliedX = appliedX;
                    snapshot.LastAppliedY = appliedY;
                }

                var batchDeltaCmd = GetBatchDragDeltaCommand(thumb);
                if (batchDeltaCmd is not null && (Math.Abs(dx) > 0.001 || Math.Abs(dy) > 0.001))
                {
                    var deltaPayload = new HitboxBatchDragDelta(target, dx, dy);
                    if (batchDeltaCmd.CanExecute(deltaPayload))
                    {
                        batchDeltaCmd.Execute(deltaPayload);
                    }
                }

                break;
            }

            case HitboxDragMode.ResizeBottomRight:
            {
                var nextW = Math.Clamp(w + e.HorizontalChange, effectiveMinW, Math.Max(effectiveMinW, maxX - x));
                var nextH = Math.Clamp(h + e.VerticalChange, effectiveMinH, Math.Max(effectiveMinH, maxY - y));
                target.PreviewBounds(x, y, nextW, nextH);
                break;
            }

            case HitboxDragMode.ResizeBottomLeft:
            {
                var right = Math.Clamp(x + w, minX + effectiveMinW, maxX);
                var nextX = Math.Clamp(x + e.HorizontalChange, minX, Math.Max(minX, right - effectiveMinW));
                var nextW = Math.Max(effectiveMinW, right - nextX);
                var nextH = Math.Clamp(h + e.VerticalChange, effectiveMinH, Math.Max(effectiveMinH, maxY - y));
                target.PreviewBounds(nextX, y, nextW, nextH);
                break;
            }

            case HitboxDragMode.ResizeTopRight:
            {
                var bottom = Math.Clamp(y + h, minY + effectiveMinH, maxY);
                var nextY = Math.Clamp(y + e.VerticalChange, minY, Math.Max(minY, bottom - effectiveMinH));
                var nextH = Math.Max(effectiveMinH, bottom - nextY);
                var nextW = Math.Clamp(w + e.HorizontalChange, effectiveMinW, Math.Max(effectiveMinW, maxX - x));
                target.PreviewBounds(x, nextY, nextW, nextH);
                break;
            }

            case HitboxDragMode.ResizeTopLeft:
            {
                var right = Math.Clamp(x + w, minX + effectiveMinW, maxX);
                var bottom = Math.Clamp(y + h, minY + effectiveMinH, maxY);
                var nextX = Math.Clamp(x + e.HorizontalChange, minX, Math.Max(minX, right - effectiveMinW));
                var nextY = Math.Clamp(y + e.VerticalChange, minY, Math.Max(minY, bottom - effectiveMinH));
                target.PreviewBounds(nextX, nextY, Math.Max(effectiveMinW, right - nextX), Math.Max(effectiveMinH, bottom - nextY));
                break;
            }
        }
    }

    private static void OnDragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (sender is not Thumb thumb || thumb.DataContext is not IHudHitboxTarget target || !target.CanMoveOrResize)
        {
            return;
        }

        var dragCompletedCmd = GetDragCompletedCommand(thumb);
        if (dragCompletedCmd?.CanExecute(target) == true)
        {
            dragCompletedCmd.Execute(target);
        }

        var snapshot = (HitboxSnapshot?)thumb.GetValue(StartSnapshotProperty);
        thumb.SetValue(StartSnapshotProperty, null);

        var clearSnapCmd = GetClearSnapCommand(thumb);
        if (clearSnapCmd?.CanExecute(null) == true)
        {
            clearSnapCmd.Execute(null);
        }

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

    private sealed record HitboxSnapshot(double X, double Y, double Width, double Height)
    {
        public double VirtualX { get; set; }
        public double VirtualY { get; set; }
        public double LastAppliedX { get; set; }
        public double LastAppliedY { get; set; }
    }
}

public sealed record HitboxSelectRequest(
    IHudHitboxTarget Target,
    bool IsShiftPressed);

public sealed record HitboxBatchDragDelta(
    IHudHitboxTarget PrimaryTarget,
    double DeltaX,
    double DeltaY);

public sealed record HitboxSnapRequest(
    IHudHitboxTarget Target,
    double CandidateX,
    double CandidateY,
    double Width,
    double Height,
    bool DisableSnap,
    Action<double, double> ApplyAdjustedPosition);

public sealed record HitboxTransformCommit(
    IHudHitboxTarget Target,
    double OldX,
    double OldY,
    double OldWidth,
    double OldHeight);
