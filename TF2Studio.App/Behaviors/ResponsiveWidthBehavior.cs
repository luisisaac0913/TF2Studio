using System.Windows;

namespace TF2Studio.App.Behaviors;

/// <summary>
/// Propaga el ancho real del elemento hacia el ViewModel para activar modos compactos sin lógica en code-behind.
/// </summary>
public static class ResponsiveWidthBehavior
{
    public static readonly DependencyProperty ObservedWidthProperty =
        DependencyProperty.RegisterAttached(
            "ObservedWidth",
            typeof(double),
            typeof(ResponsiveWidthBehavior),
            new FrameworkPropertyMetadata(
                1280.0,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(ResponsiveWidthBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static double GetObservedWidth(DependencyObject obj) => (double)obj.GetValue(ObservedWidthProperty);

    public static void SetObservedWidth(DependencyObject obj, double value) => obj.SetValue(ObservedWidthProperty, value);

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        element.SizeChanged -= OnElementSizeChanged;
        element.Loaded -= OnElementLoaded;

        if (e.NewValue is true)
        {
            element.SizeChanged += OnElementSizeChanged;
            element.Loaded += OnElementLoaded;
            UpdateWidth(element);
        }
    }

    private static void OnElementLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            UpdateWidth(element);
        }
    }

    private static void OnElementSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            UpdateWidth(element);
        }
    }

    private static void UpdateWidth(FrameworkElement element)
    {
        if (element.ActualWidth > 0)
        {
            SetObservedWidth(element, element.ActualWidth);
        }
    }
}

