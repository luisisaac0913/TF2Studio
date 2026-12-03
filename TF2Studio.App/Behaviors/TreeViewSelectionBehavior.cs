using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TF2Studio.App.Behaviors;

/// <summary>
/// Conecta el cambio de selección de un TreeView a un ICommand MVVM sin usar code-behind.
/// </summary>
public static class TreeViewSelectionBehavior
{
    public static readonly DependencyProperty SelectedItemCommandProperty =
        DependencyProperty.RegisterAttached(
            "SelectedItemCommand",
            typeof(ICommand),
            typeof(TreeViewSelectionBehavior),
            new PropertyMetadata(null, OnSelectedItemCommandChanged));

    public static ICommand? GetSelectedItemCommand(DependencyObject obj) =>
        (ICommand?)obj.GetValue(SelectedItemCommandProperty);

    public static void SetSelectedItemCommand(DependencyObject obj, ICommand? value) =>
        obj.SetValue(SelectedItemCommandProperty, value);

    private static void OnSelectedItemCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TreeView treeView)
        {
            return;
        }

        treeView.SelectedItemChanged -= OnTreeViewSelectedItemChanged;
        if (e.NewValue is ICommand)
        {
            treeView.SelectedItemChanged += OnTreeViewSelectedItemChanged;
        }
    }

    private static void OnTreeViewSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (sender is DependencyObject obj)
        {
            var command = GetSelectedItemCommand(obj);
            if (command?.CanExecute(e.NewValue) == true)
            {
                command.Execute(e.NewValue);
            }
        }
    }
}

