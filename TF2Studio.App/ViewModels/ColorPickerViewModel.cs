using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TF2Studio.HUD.Models;

namespace TF2Studio.App.ViewModels;

public sealed record ColorPresetItem(string Name, string RgbaText, Brush SwatchBrush);

/// <summary>
/// Selector visual de color que convierte automáticamente hacia el formato "R G B A" de TF2.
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
    private string _hexText = "#FFFFFFFF";

    [ObservableProperty]
    private string _rgbaText = "255 255 255 255";

    [ObservableProperty]
    private Brush _previewBrush = Brushes.White;

    public ColorPickerViewModel(HudColor? initialColor = null)
    {
        Presets =
        [
            CreatePreset("TanLight", 235, 226, 202, 255),
            CreatePreset("Blanco HUD", 255, 255, 255, 255),
            CreatePreset("Naranja TF2", 207, 106, 50, 255),
            CreatePreset("Rojo Equipo", 180, 92, 77, 255),
            CreatePreset("Azul Equipo", 104, 124, 155, 255),
            CreatePreset("Amarillo", 251, 235, 0, 255),
            CreatePreset("Verde", 76, 107, 34, 255),
            CreatePreset("Oscuro HUD", 46, 43, 42, 255),
            CreatePreset("Fondo Semi", 0, 0, 0, 180),
            CreatePreset("Transparente", 0, 0, 0, 0)
        ];

        var initial = initialColor ?? new HudColor(235, 226, 202, 255);
        ApplyRgb(initial.R, initial.G, initial.B, initial.A);
    }

    public event Action<bool>? CloseRequested;

    public IReadOnlyList<ColorPresetItem> Presets { get; }

    partial void OnRedChanged(byte value) => SyncFromChannels();
    partial void OnGreenChanged(byte value) => SyncFromChannels();
    partial void OnBlueChanged(byte value) => SyncFromChannels();
    partial void OnAlphaChanged(byte value) => SyncFromChannels();

    partial void OnHexTextChanged(string value)
    {
        if (_isUpdating)
        {
            return;
        }

        if (HudColor.TryParseHex(value, out var parsed))
        {
            ApplyRgb(parsed.R, parsed.G, parsed.B, parsed.A);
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
            ApplyRgb(parsed.R, parsed.G, parsed.B, parsed.A);
        }
    }

    [RelayCommand]
    private void Confirm() => CloseRequested?.Invoke(true);

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(false);

    private void ApplyRgb(byte r, byte g, byte b, byte a)
    {
        _isUpdating = true;
        try
        {
            Red = r;
            Green = g;
            Blue = b;
            Alpha = a;
            UpdatePreviewAndStrings();
        }
        finally
        {
            _isUpdating = false;
        }
    }

    private void SyncFromChannels()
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

    private void UpdatePreviewAndStrings()
    {
        var color = new HudColor(Red, Green, Blue, Alpha);
        RgbaText = color.ToRgbaString();
        HexText = color.ToHexString();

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

