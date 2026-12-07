using System.Windows;
using System.Windows.Input;

namespace TF2Studio.App.Behaviors;

/// <summary>
/// Conecta eventos MouseEnter / MouseLeave de controles en listas o botones a comandos MVVM
/// sin lógica en el code-behind de la vista.
/// </summary>
public static class HoverCommandBehavior
{
    public static readonly DependencyProperty HoverTargetProperty =
        DependencyProperty.RegisterAttached(
            "HoverTarget",
            typeof(object),
            typeof(HoverCommandBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty HoverEnterCommandProperty =
        DependencyProperty.RegisterAttached(
            "HoverEnterCommand",
            typeof(ICommand),
            typeof(HoverCommandBehavior),
            new PropertyMetadata(null, OnCommandChanged));

    public static readonly DependencyProperty HoverLeaveCommandProperty =
        DependencyProperty.RegisterAttached(
            "HoverLeaveCommand",
            typeof(ICommand),
            typeof(HoverCommandBehavior),
            new PropertyMetadata(null, OnCommandChanged));

    public static object? GetHoverTarget(DependencyObject obj) =>
        obj.GetValue(HoverTargetProperty);

    public static void SetHoverTarget(DependencyObject obj, object? value) =>
        obj.SetValue(HoverTargetProperty, value);

    public static ICommand? GetHoverEnterCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(HoverEnterCommandProperty);

    public static void SetHoverEnterCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(HoverEnterCommandProperty, value);

    public static ICommand? GetHoverLeaveCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(HoverLeaveCommandProperty);

    public static void SetHoverLeaveCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(HoverLeaveCommandProperty, value);

    private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element)
        {
            return;
        }

        element.MouseEnter -= OnMouseEnter;
        element.MouseLeave -= OnMouseLeave;

        if (GetHoverEnterCommand(element) is not null || GetHoverLeaveCommand(element) is not null)
        {
            element.MouseEnter += OnMouseEnter;
            element.MouseLeave += OnMouseLeave;
        }
    }

    private static void OnMouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement element)
        {
            return;
        }

        var command = GetHoverEnterCommand(element);
        var parameter = GetHoverTarget(element) ?? element.DataContext;
        if (command?.CanExecute(parameter) == true)
        {
            command.Execute(parameter);
        }
    }

    private static void OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is not FrameworkElement element)
        {
            return;
        }

        var command = GetHoverLeaveCommand(element);
        var parameter = GetHoverTarget(element) ?? element.DataContext;
        if (command?.CanExecute(parameter) == true)
        {
            command.Execute(parameter);
        }
    }
}

