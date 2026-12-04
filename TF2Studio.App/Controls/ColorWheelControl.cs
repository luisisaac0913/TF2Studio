using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TF2Studio.HUD.Models;

namespace TF2Studio.App.Controls;

/// <summary>
/// Rueda cromática interactiva HSV en WPF puro sincronizada bidireccionalmente mediante propiedades enlazables.
/// </summary>
public sealed class ColorWheelControl : FrameworkElement
{
    public static readonly DependencyProperty HueProperty =
        DependencyProperty.Register(
            nameof(Hue),
            typeof(double),
            typeof(ColorWheelControl),
            new FrameworkPropertyMetadata(
                0.0,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SaturationProperty =
        DependencyProperty.Register(
            nameof(Saturation),
            typeof(double),
            typeof(ColorWheelControl),
            new FrameworkPropertyMetadata(
                0.0,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BrightnessProperty =
        DependencyProperty.Register(
            nameof(Brightness),
            typeof(double),
            typeof(ColorWheelControl),
            new FrameworkPropertyMetadata(
                1.0,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.AffectsRender,
                OnBrightnessChanged));

    private WriteableBitmap? _wheelBitmap;
    private int _renderedPixelSize;
    private double _renderedBrightness = -1.0;

    public ColorWheelControl()
    {
        Cursor = Cursors.Cross;
        Focusable = false;
    }

    public double Hue
    {
        get => (double)GetValue(HueProperty);
        set => SetValue(HueProperty, value);
    }

    public double Saturation
    {
        get => (double)GetValue(SaturationProperty);
        set => SetValue(SaturationProperty, value);
    }

    public double Brightness
    {
        get => (double)GetValue(BrightnessProperty);
        set => SetValue(BrightnessProperty, value);
    }

    private static void OnBrightnessChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ColorWheelControl control)
        {
            control.InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 4)
        {
            return;
        }

        var pixelSize = Math.Max(32, (int)Math.Ceiling(size));
        var displayBrightness = Math.Clamp(Brightness <= 0.05 ? 1.0 : Brightness, 0.15, 1.0);

        if (_wheelBitmap is null ||
            _renderedPixelSize != pixelSize ||
            Math.Abs(_renderedBrightness - displayBrightness) > 0.01)
        {
            _wheelBitmap = BuildWheelBitmap(pixelSize, displayBrightness);
            _renderedPixelSize = pixelSize;
            _renderedBrightness = displayBrightness;
        }

        var offsetX = (ActualWidth - size) / 2.0;
        var offsetY = (ActualHeight - size) / 2.0;
        var wheelRect = new Rect(offsetX, offsetY, size, size);

        drawingContext.DrawImage(_wheelBitmap, wheelRect);

        var center = new Point(offsetX + size / 2.0, offsetY + size / 2.0);
        var radius = Math.Max(1.0, size / 2.0 - 2.0);
        drawingContext.DrawEllipse(
            null,
            new Pen(new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)), 1.2),
            center,
            radius,
            radius);

        // Marcador de posición actual
        var angleRad = Hue * Math.PI / 180.0;
        var sat = Math.Clamp(Saturation, 0.0, 1.0);
        var thumbCenter = new Point(
            center.X + Math.Cos(angleRad) * sat * radius,
            center.Y + Math.Sin(angleRad) * sat * radius);

        var selectedRgb = HudColor.FromHsv(Hue, sat, Math.Clamp(Brightness, 0.0, 1.0));
        var selectedFill = new SolidColorBrush(Color.FromRgb(selectedRgb.R, selectedRgb.G, selectedRgb.B));

        drawingContext.DrawEllipse(selectedFill, new Pen(Brushes.Black, 2.5), thumbCenter, 7.0, 7.0);
        drawingContext.DrawEllipse(null, new Pen(Brushes.White, 1.5), thumbCenter, 6.0, 6.0);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        CaptureMouse();
        UpdateFromPointer(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
        {
            UpdateFromPointer(e.GetPosition(this));
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }
    }

    private void UpdateFromPointer(Point point)
    {
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 4)
        {
            return;
        }

        var centerX = ActualWidth / 2.0;
        var centerY = ActualHeight / 2.0;
        var radius = Math.Max(1.0, size / 2.0 - 2.0);

        var dx = point.X - centerX;
        var dy = point.Y - centerY;
        var distance = Math.Sqrt(dx * dx + dy * dy);

        var sat = Math.Clamp(distance / radius, 0.0, 1.0);
        var angleDeg = Math.Atan2(dy, dx) * 180.0 / Math.PI;
        if (angleDeg < 0)
        {
            angleDeg += 360.0;
        }

        if (Brightness < 0.02)
        {
            SetCurrentValue(BrightnessProperty, 1.0);
        }

        SetCurrentValue(HueProperty, angleDeg);
        SetCurrentValue(SaturationProperty, sat);
        InvalidateVisual();
    }

    private static WriteableBitmap BuildWheelBitmap(int size, double brightness)
    {
        var bitmap = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
        var pixels = new byte[size * size * 4];
        var center = (size - 1) / 2.0;
        var radius = Math.Max(1.0, size / 2.0 - 2.0);

        for (var y = 0; y < size; y++)
        {
            var dy = y - center;
            for (var x = 0; x < size; x++)
            {
                var dx = x - center;
                var dist = Math.Sqrt(dx * dx + dy * dy);
                var idx = (y * size + x) * 4;

                if (dist > radius + 1.0)
                {
                    pixels[idx] = 0;
                    pixels[idx + 1] = 0;
                    pixels[idx + 2] = 0;
                    pixels[idx + 3] = 0;
                    continue;
                }

                var sat = Math.Clamp(dist / radius, 0.0, 1.0);
                var angle = Math.Atan2(dy, dx) * 180.0 / Math.PI;
                if (angle < 0)
                {
                    angle += 360.0;
                }

                var rgb = HudColor.FromHsv(angle, sat, brightness);
                var edgeAlpha = dist <= radius ? 1.0 : Math.Clamp(1.0 - (dist - radius), 0.0, 1.0);

                pixels[idx] = rgb.B;
                pixels[idx + 1] = rgb.G;
                pixels[idx + 2] = rgb.R;
                pixels[idx + 3] = (byte)Math.Round(edgeAlpha * 255.0);
            }
        }

        bitmap.WritePixels(new Int32Rect(0, 0, size, size), pixels, size * 4, 0);
        bitmap.Freeze();
        return bitmap;
    }
}

