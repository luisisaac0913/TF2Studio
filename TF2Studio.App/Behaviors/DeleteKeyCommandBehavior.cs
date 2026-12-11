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

    private static readonly DependencyProperty AttachedHostProperty =
        DependencyProperty.RegisterAttached(
            "AttachedHost",
            typeof(UIElement),
            typeof(DeleteKeyCommandBehavior),
            new PropertyMetadata(null));

    private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element)
        {
            return;
        }

        DetachHost(element);
        if (element is FrameworkElement fe)
        {
            fe.Loaded -= OnElementLoaded;
            fe.Unloaded -= OnElementUnloaded;
            if (e.NewValue is ICommand)
            {
                fe.Loaded += OnElementLoaded;
                fe.Unloaded += OnElementUnloaded;
                if (fe.IsLoaded)
                {
                    AttachHost(fe);
                }
                else
                {
                    AttachToElement(element, element);
                }
            }
        }
        else if (e.NewValue is ICommand)
        {
            AttachToElement(element, element);
        }
    }

    private static void OnElementLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && GetCommand(fe) is not null)
        {
            AttachHost(fe);
        }
    }

    private static void OnElementUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is UIElement element)
        {
            DetachHost(element);
        }
    }

    private static void AttachHost(FrameworkElement fe)
    {
        var host = (UIElement?)Window.GetWindow(fe) ?? fe;
        AttachToElement(fe, host);
    }

    private static void AttachToElement(UIElement target, UIElement host)
    {
        DetachHost(target);
        target.SetValue(AttachedHostProperty, host);
        host.SetValue(OwnerTargetProperty, target);
        host.PreviewKeyDown += OnHostPreviewKeyDown;
    }

    private static void DetachHost(UIElement target)
    {
        if (target.GetValue(AttachedHostProperty) is UIElement prevHost)
        {
            prevHost.PreviewKeyDown -= OnHostPreviewKeyDown;
            if (ReferenceEquals(prevHost.GetValue(OwnerTargetProperty), target))
            {
                prevHost.ClearValue(OwnerTargetProperty);
            }

            target.ClearValue(AttachedHostProperty);
        }

        target.PreviewKeyDown -= OnHostPreviewKeyDown;
    }

    private static readonly DependencyProperty OwnerTargetProperty =
        DependencyProperty.RegisterAttached(
            "OwnerTarget",
            typeof(UIElement),
            typeof(DeleteKeyCommandBehavior),
            new PropertyMetadata(null));

    private static void OnHostPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete || Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        var target = (sender as DependencyObject)?.GetValue(OwnerTargetProperty) as UIElement
            ?? sender as UIElement;
        if (target is null || !target.IsVisible)
        {
            return;
        }

        if (IsTextInputFocused(e.OriginalSource as DependencyObject) ||
            IsTextInputFocused(Keyboard.FocusedElement as DependencyObject))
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

