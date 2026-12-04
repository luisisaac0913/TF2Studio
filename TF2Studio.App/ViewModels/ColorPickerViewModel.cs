using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TF2Studio.HUD.Models;

namespace TF2Studio.App.ViewModels;

public sealed record ColorPresetItem(string Name, string RgbaText, Brush SwatchBrush);

/// <summary>
/// Selector visual de color que sincroniza rueda HSV, sliders R/G/B/A, paleta TF2, formato "R G B A" y hexadecimal.
/// </summary>
public sealed partial class ColorPickerViewModel : ObservableObject
{
    private bool _isUpdating;

    [ObservableProperty]
    private byte _red = 255;

    [ObservableProperty]
    private byte _green = 255;

    [ObservableProperty]
    private byte _blue = 255;

    [ObservableProperty]
    private byte _alpha = 255;

    [ObservableProperty]
    private double _hue;

    [ObservableProperty]
    private double _saturation;

    [ObservableProperty]
    private double _brightness = 1.0;

    [ObservableProperty]
    private string _hexText = "#FFFFFFFF";

    [ObservableProperty]
    private string _rgbaText = "255 255 255 255";

    [ObservableProperty]
    private Brush _previewBrush = Brushes.White;

    public ColorPickerViewModel(HudColor? initialColor = null)
    {
        Presets =
        [
            CreatePreset("Texto claro (TanLight)", 235, 226, 202, 255),
            CreatePreset("Texto secundario (TanDark)", 117, 107, 94, 255),
            CreatePreset("Blanco HUD", 255, 255, 255, 255),
            CreatePreset("Crema HUD (HudOffWhite)", 200, 187, 161, 255),
            CreatePreset("Naranja TF2", 207, 106, 50, 255),

            CreatePreset("Equipo RED", 180, 92, 77, 255),
            CreatePreset("Equipo BLU", 104, 124, 155, 255),
            CreatePreset("Rojo alerta / baja vida", 255, 0, 0, 255),
            CreatePreset("Amarillo alerta", 251, 235, 0, 255),
            CreatePreset("Verde curación", 76, 107, 34, 255),

            CreatePreset("Panel oscuro (TanDarker)", 46, 43, 42, 255),
            CreatePreset("Barra inferior", 52, 48, 55, 255),
            CreatePreset("Negro translúcido", 0, 0, 0, 196),
            CreatePreset("Borde claro", 255, 255, 255, 102),
            CreatePreset("Transparente (Blank)", 0, 0, 0, 0)
        ];

        var initial = initialColor ?? new HudColor(235, 226, 202, 255);
        ApplyRgb(initial.R, initial.G, initial.B, initial.A, syncHsv: true);
    }

    public event Action<bool>? CloseRequested;

    public IReadOnlyList<ColorPresetItem> Presets { get; }

    public int BrightnessPercent => (int)Math.Round(Math.Clamp(Brightness, 0.0, 1.0) * 100.0);

    partial void OnRedChanged(byte value) => SyncFromRgbChannels();
    partial void OnGreenChanged(byte value) => SyncFromRgbChannels();
    partial void OnBlueChanged(byte value) => SyncFromRgbChannels();

    partial void OnAlphaChanged(byte value)
    {
        if (_isUpdating)
        {
            return;
        }

        _isUpdating = true;
        try
        {
            UpdatePreviewAndStrings();
        }
        finally
        {
            _isUpdating = false;
        }
    }

    partial void OnHueChanged(double value) => SyncFromHsv();
    partial void OnSaturationChanged(double value) => SyncFromHsv();

    partial void OnBrightnessChanged(double value)
    {
        OnPropertyChanged(nameof(BrightnessPercent));
        SyncFromHsv();
    }

    partial void OnHexTextChanged(string value)
    {
        if (_isUpdating)
        {
            return;
        }

        if (HudColor.TryParseHex(value, out var parsed))
        {
            ApplyRgb(parsed.R, parsed.G, parsed.B, parsed.A, syncHsv: true, preserveHexInput: true);
        }
    }

    partial void OnRgbaTextChanged(string value)
    {
        if (_isUpdating)
        {
            return;
        }

        if (HudColor.TryParseRgba(value, out var parsed))
        {
            ApplyRgb(parsed.R, parsed.G, parsed.B, parsed.A, syncHsv: true, preserveRgbaInput: true);
        }
    }

    [RelayCommand]
    private void SelectPreset(ColorPresetItem? preset)
    {
        if (preset is null)
        {
            return;
        }

        if (HudColor.TryParseRgba(preset.RgbaText, out var parsed))
        {
            ApplyRgb(parsed.R, parsed.G, parsed.B, parsed.A, syncHsv: true);
        }
    }

    [RelayCommand]
    private void Confirm() => CloseRequested?.Invoke(true);

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(false);

    private void ApplyRgb(
        byte r,
        byte g,
        byte b,
        byte a,
        bool syncHsv,
        bool preserveHexInput = false,
        bool preserveRgbaInput = false)
    {
        _isUpdating = true;
        try
        {
            Red = r;
            Green = g;
            Blue = b;
            Alpha = a;

            if (syncHsv)
            {
                var (h, s, v) = new HudColor(r, g, b, a).ToHsv();
                if (s > 0.001 && v > 0.001)
                {
                    Hue = h;
                }

                Saturation = s;
                Brightness = v;
                OnPropertyChanged(nameof(BrightnessPercent));
            }

            UpdatePreviewAndStrings(preserveHexInput, preserveRgbaInput);
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private void SyncFromRgbChannels()
    {
        if (_isUpdating)
        {
            return;
        }

        ApplyRgb(Red, Green, Blue, Alpha, syncHsv: true);
    }

    private void SyncFromHsv()
    {
        if (_isUpdating)
        {
            return;
        }

        _isUpdating = true;
        try
        {
            var rgb = HudColor.FromHsv(Hue, Saturation, Brightness, Alpha);
            Red = rgb.R;
            Green = rgb.G;
            Blue = rgb.B;
            UpdatePreviewAndStrings();
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private void UpdatePreviewAndStrings(bool preserveHexInput = false, bool preserveRgbaInput = false)
    {
        var color = new HudColor(Red, Green, Blue, Alpha);
        if (!preserveRgbaInput)
        {
            RgbaText = color.ToRgbaString();
        }

        if (!preserveHexInput)
        {
            HexText = color.ToHexString();
        }

        var brush = new SolidColorBrush(Color.FromArgb(Alpha, Red, Green, Blue));
        brush.Freeze();
        PreviewBrush = brush;
    }

    private static ColorPresetItem CreatePreset(string name, byte r, byte g, byte b, byte a)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return new ColorPresetItem(name, $"{r} {g} {b} {a}", brush);
    }
}
