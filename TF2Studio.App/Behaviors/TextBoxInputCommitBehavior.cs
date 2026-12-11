using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace TF2Studio.App.Behaviors;

/// <summary>
/// Habilita confirmación inmediata en cuadros numéricos (Enter, LostFocus y actualización en vivo sin
/// interrumpir escritura intermedia como "-", ".", campos vacíos ni valores menores a MinLiveValue).
/// </summary>
public static class TextBoxInputCommitBehavior
{
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(TextBoxInputCommitBehavior),
            new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty EnableLiveNumericUpdateProperty =
        DependencyProperty.RegisterAttached(
            "EnableLiveNumericUpdate",
            typeof(bool),
            typeof(TextBoxInputCommitBehavior),
            new PropertyMetadata(false));

    public static readonly DependencyProperty MinLiveValueProperty =
        DependencyProperty.RegisterAttached(
            "MinLiveValue",
            typeof(double),
            typeof(TextBoxInputCommitBehavior),
            new PropertyMetadata(double.NegativeInfinity));

    public static readonly DependencyProperty CommitCommandProperty =
        DependencyProperty.RegisterAttached(
            "CommitCommand",
            typeof(ICommand),
            typeof(TextBoxInputCommitBehavior),
            new PropertyMetadata(null));

    public static readonly DependencyProperty CommitCommandParameterProperty =
        DependencyProperty.RegisterAttached(
            "CommitCommandParameter",
            typeof(object),
            typeof(TextBoxInputCommitBehavior),
            new PropertyMetadata(null));

    private static readonly DependencyProperty IsLiveSyncingProperty =
        DependencyProperty.RegisterAttached(
            "IsLiveSyncing",
            typeof(bool),
            typeof(TextBoxInputCommitBehavior),
            new PropertyMetadata(false));

    public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

    public static bool GetEnableLiveNumericUpdate(DependencyObject obj) => (bool)obj.GetValue(EnableLiveNumericUpdateProperty);
    public static void SetEnableLiveNumericUpdate(DependencyObject obj, bool value) => obj.SetValue(EnableLiveNumericUpdateProperty, value);

    public static double GetMinLiveValue(DependencyObject obj) => (double)obj.GetValue(MinLiveValueProperty);
    public static void SetMinLiveValue(DependencyObject obj, double value) => obj.SetValue(MinLiveValueProperty, value);

    public static ICommand? GetCommitCommand(DependencyObject obj) => (ICommand?)obj.GetValue(CommitCommandProperty);
    public static void SetCommitCommand(DependencyObject obj, ICommand? value) => obj.SetValue(CommitCommandProperty, value);

    public static object? GetCommitCommandParameter(DependencyObject obj) => obj.GetValue(CommitCommandParameterProperty);
    public static void SetCommitCommandParameter(DependencyObject obj, object? value) => obj.SetValue(CommitCommandParameterProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox tb)
        {
            return;
        }

        tb.PreviewKeyDown -= OnPreviewKeyDown;
        tb.TextChanged -= OnTextChanged;
        tb.LostFocus -= OnLostFocus;

        if ((bool)e.NewValue)
        {
            tb.PreviewKeyDown += OnPreviewKeyDown;
            tb.TextChanged += OnTextChanged;
            tb.LostFocus += OnLostFocus;
        }
    }

    private static void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox tb ||
            !tb.IsKeyboardFocusWithin ||
            !GetEnableLiveNumericUpdate(tb) ||
            (bool)tb.GetValue(IsLiveSyncingProperty))
        {
            return;
        }

        var text = tb.Text;
        if (!TryParseCommitReadyNumber(text, GetMinLiveValue(tb), out _))
        {
            return;
        }

        var caret = tb.CaretIndex;
        tb.SetValue(IsLiveSyncingProperty, true);
        try
        {
            var binding = BindingOperations.GetBindingExpression(tb, TextBox.TextProperty);
            binding?.UpdateSource();
        }
        finally
        {
            tb.SetValue(IsLiveSyncingProperty, false);
        }

        if (tb.IsKeyboardFocusWithin && caret <= tb.Text.Length)
        {
            tb.CaretIndex = caret;
        }
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox tb || e.Key != Key.Enter)
        {
            return;
        }

        CommitTextBoxBindingAndCommand(tb);
        tb.SelectAll();
        e.Handled = true;
    }

    private static void OnLostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox tb)
        {
            return;
        }

        CommitTextBoxBindingAndCommand(tb);
    }

    private static void CommitTextBoxBindingAndCommand(TextBox tb)
    {
        tb.SetValue(IsLiveSyncingProperty, true);
        try
        {
            var binding = BindingOperations.GetBindingExpression(tb, TextBox.TextProperty);
            binding?.UpdateSource();

            var command = GetCommitCommand(tb);
            var param = GetCommitCommandParameter(tb) ?? tb.DataContext;
            if (command?.CanExecute(param) == true)
            {
                command.Execute(param);
            }

            binding?.UpdateTarget();
        }
        finally
        {
            tb.SetValue(IsLiveSyncingProperty, false);
        }
    }

    private static bool TryParseCommitReadyNumber(string? raw, double minValue, out double parsed)
    {
        parsed = 0;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var trimmed = raw.Trim();
        if (trimmed is "-" or "+" or "." or "-." or "+." or "," or "-," or "+,")
        {
            return false;
        }

        if (trimmed.EndsWith('.') || trimmed.EndsWith(','))
        {
            return false;
        }

        var normalized = trimmed.Replace(',', '.');
        var dotIdx = normalized.IndexOf('.');
        if (dotIdx >= 0 && normalized.EndsWith('0'))
        {
            // Evita borrar ".0" en mitad de escritura como "12.05"
            return false;
        }

        if (!double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) ||
            double.IsNaN(parsed) ||
            double.IsInfinity(parsed))
        {
            return false;
        }

        return parsed >= minValue;
    }
}

