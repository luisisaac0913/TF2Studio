using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace TF2Studio.App.Behaviors;

/// <summary>
/// Ejecuta un comando al pulsar Delete/Supr siempre que el foco no esté dentro de un campo de texto editable.
/// </summary>
public static class DeleteKeyCommandBehavior
{
    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.RegisterAttached(
            "Command",
            typeof(ICommand),
            typeof(DeleteKeyCommandBehavior),
            new PropertyMetadata(null, OnCommandChanged));

    public static readonly DependencyProperty CommandParameterProperty =
        DependencyProperty.RegisterAttached(
            "CommandParameter",
            typeof(object),
            typeof(DeleteKeyCommandBehavior),
            new PropertyMetadata(null));

    public static ICommand? GetCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(CommandProperty);

    public static void SetCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(CommandProperty, value);

    public static object? GetCommandParameter(DependencyObject obj) =>
        obj.GetValue(CommandParameterProperty);

    public static void SetCommandParameter(DependencyObject obj, object? value) =>
        obj.SetValue(CommandParameterProperty, value);

    private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element)
        {
            return;
        }

        element.PreviewKeyDown -= OnPreviewKeyDown;
        if (e.NewValue is ICommand)
        {
            element.PreviewKeyDown += OnPreviewKeyDown;
        }
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete || Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        if (IsTextInputFocused(e.OriginalSource as DependencyObject ?? Keyboard.FocusedElement as DependencyObject))
        {
            return;
        }

        if (sender is not DependencyObject target)
        {
            return;
        }

        var command = GetCommand(target);
        var parameter = GetCommandParameter(target);
        if (command is not null && command.CanExecute(parameter))
        {
            e.Handled = true;
            command.Execute(parameter);
        }
    }

    private static bool IsTextInputFocused(DependencyObject? focused)
    {
        var current = focused;
        while (current is not null)
        {
            if (current is TextBoxBase or PasswordBox)
            {
                return true;
            }

            if (current is ComboBox comboBox && comboBox.IsEditable)
            {
                return true;
            }

            current = current is Visual
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return false;
    }
}

