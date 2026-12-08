using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TF2Studio.HUD.Scheme;

namespace TF2Studio.App.Controls;

/// <summary>
/// Bloque colapsable reutilizable para elegir o importar una fuente personalizada (.ttf / .otf)
/// sin lógica de negocio en code-behind.
/// </summary>
public partial class CustomFontSectionControl : UserControl
{
    public static readonly DependencyProperty SelectorProperty =
        DependencyProperty.Register(
            nameof(Selector),
            typeof(CustomFontSelectorState),
            typeof(CustomFontSectionControl),
            new PropertyMetadata(null));

    public static readonly DependencyProperty ImportCommandProperty =
        DependencyProperty.Register(
            nameof(ImportCommand),
            typeof(ICommand),
            typeof(CustomFontSectionControl),
            new PropertyMetadata(null));

    public static readonly DependencyProperty ShowFontSizeProperty =
        DependencyProperty.Register(
            nameof(ShowFontSize),
            typeof(bool),
            typeof(CustomFontSectionControl),
            new PropertyMetadata(true));

    public CustomFontSectionControl()
    {
        InitializeComponent();
    }

    public CustomFontSelectorState? Selector
    {
        get => (CustomFontSelectorState?)GetValue(SelectorProperty);
        set => SetValue(SelectorProperty, value);
    }

    public ICommand? ImportCommand
    {
        get => (ICommand?)GetValue(ImportCommandProperty);
        set => SetValue(ImportCommandProperty, value);
    }

    public bool ShowFontSize
    {
        get => (bool)GetValue(ShowFontSizeProperty);
        set => SetValue(ShowFontSizeProperty, value);
    }
}

