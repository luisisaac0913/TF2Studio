using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace TF2Studio.App.Behaviors;

public readonly record struct CanvasNudgeRequest(double DeltaX, double DeltaY);

/// <summary>
/// Conecta atajos de teclado del lienzo (Ctrl+C, Ctrl+V, Ctrl+D y flechas / Shift+Flecha)
/// a comandos MVVM sin lógica en code-behind ni interferir con campos de texto.
/// </summary>
public static class CanvasKeyboardShortcutsBehavior
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(CanvasKeyboardShortcutsBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty CopyCommandProperty =
        DependencyProperty.RegisterAttached(
            "CopyCommand",
            typeof(ICommand),
            typeof(CanvasKeyboardShortcutsBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty PasteCommandProperty =
        DependencyProperty.RegisterAttached(
            "PasteCommand",
            typeof(ICommand),
            typeof(CanvasKeyboardShortcutsBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty DuplicateCommandProperty =
        DependencyProperty.RegisterAttached(
            "DuplicateCommand",
            typeof(ICommand),
            typeof(CanvasKeyboardShortcutsBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty NudgeCommandProperty =
        DependencyProperty.RegisterAttached(
            "NudgeCommand",
            typeof(ICommand),
            typeof(CanvasKeyboardShortcutsBehavior),
            new PropertyMetadata(null));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    public static ICommand? GetCopyCommand(DependencyObject obj) => (ICommand?)obj.GetValue(CopyCommandProperty);
    public static void SetCopyCommand(DependencyObject obj, ICommand? value) => obj.SetValue(CopyCommandProperty, value);

    public static ICommand? GetPasteCommand(DependencyObject obj) => (ICommand?)obj.GetValue(PasteCommandProperty);
    public static void SetPasteCommand(DependencyObject obj, ICommand? value) => obj.SetValue(PasteCommandProperty, value);

    public static ICommand? GetDuplicateCommand(DependencyObject obj) => (ICommand?)obj.GetValue(DuplicateCommandProperty);
    public static void SetDuplicateCommand(DependencyObject obj, ICommand? value) => obj.SetValue(DuplicateCommandProperty, value);

    public static ICommand? GetNudgeCommand(DependencyObject obj) => (ICommand?)obj.GetValue(NudgeCommandProperty);
    public static void SetNudgeCommand(DependencyObject obj, ICommand? value) => obj.SetValue(NudgeCommandProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element)
        {
            return;
        }

        element.PreviewKeyDown -= OnPreviewKeyDown;
        if (e.NewValue is true)
        {
            element.PreviewKeyDown += OnPreviewKeyDown;
        }
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not DependencyObject owner)
        {
            return;
        }

        if (IsEditingTextControl(e.OriginalSource as DependencyObject ?? Keyboard.FocusedElement as DependencyObject))
        {
            return;
        }

        var modifiers = Keyboard.Modifiers;
        if ((modifiers & ModifierKeys.Control) == ModifierKeys.Control &&
            (modifiers & ModifierKeys.Alt) == 0)
        {
            ICommand? cmd = e.Key switch
            {
                Key.C => GetCopyCommand(owner),
                Key.V => GetPasteCommand(owner),
                Key.D => GetDuplicateCommand(owner),
                _ => null
            };

            if (cmd is not null)
            {
                if (cmd.CanExecute(null))
                {
                    cmd.Execute(null);
                }

                e.Handled = true;
                return;
            }
        }

        if ((modifiers & ModifierKeys.Control) == 0 && (modifiers & ModifierKeys.Alt) == 0)
        {
            var step = (modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? 10.0 : 1.0;
            CanvasNudgeRequest? request = e.Key switch
            {
                Key.Left => new CanvasNudgeRequest(-step, 0),
                Key.Right => new CanvasNudgeRequest(step, 0),
                Key.Up => new CanvasNudgeRequest(0, -step),
                Key.Down => new CanvasNudgeRequest(0, step),
                _ => null
            };

            if (request is not null)
            {
                var nudgeCmd = GetNudgeCommand(owner);
                if (nudgeCmd?.CanExecute(request.Value) == true)
                {
                    nudgeCmd.Execute(request.Value);
                    e.Handled = true;
                }
            }
        }
    }

    private static bool IsEditingTextControl(DependencyObject? focused)
    {
        while (focused is not null)
        {
            if (focused is TextBoxBase or PasswordBox)
            {
                return true;
            }

            if (focused is ComboBox { IsEditable: true })
            {
                return true;
            }

            focused = VisualTreeHelper.GetParent(focused);
        }

        return false;
    }
}

