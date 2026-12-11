using System.Collections.ObjectModel;
using System.Globalization;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TF2Studio.Application.Interfaces;
using TF2Studio.App.Services;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.App.ViewModels;

public sealed partial class SchemeColorItemViewModel : ObservableObject
{
    public SchemeColorItemViewModel(
        string key,
        string rgbaText,
        HudColor initialColor,
        string displayName,
        string description,
        string category,
        bool isPrimaryStyle)
    {
        Key = key;
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? key : displayName;
        Description = description;
        Category = string.IsNullOrWhiteSpace(category) ? "Otros colores" : category;
        IsPrimaryStyle = isPrimaryStyle;
        _rgbaText = rgbaText;
        _swatchBrush = CreateBrush(initialColor);
    }

    public string Key { get; }
    public string DisplayName { get; }
    public string Description { get; }
    public string Category { get; }
    public bool IsPrimaryStyle { get; }
    public bool IsModified { get; private set; }

    [ObservableProperty]
    private string _rgbaText;

    [ObservableProperty]
    private Brush _swatchBrush;

    partial void OnRgbaTextChanged(string value)
    {
        IsModified = true;
        if (HudColor.TryParseRgba(value, out var parsed) ||
            HudColor.TryParseHex(value, out parsed))
        {
            SwatchBrush = CreateBrush(parsed);
        }
    }

    public bool TryGetColor(out HudColor color)
    {
        if (HudColor.TryParseRgba(RgbaText, out color) ||
            HudColor.TryParseHex(RgbaText, out color))
        {
            return true;
        }

        color = default;
        return false;
    }

    public void ResetModifiedFlag() => IsModified = false;

    private static Brush CreateBrush(HudColor color)
    {
        var brush = new SolidColorBrush(Color.FromArgb(color.A, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }
}

public sealed partial class SchemeFontItemViewModel : ObservableObject
{
    private readonly Func<string, FontFamily>? _resolveFontFamily;

    public SchemeFontItemViewModel(
        string name,
        string familyName,
        int tall,
        int weight,
        string displayName,
        string description,
        string category,
        bool isPrimaryStyle,
        Func<string, FontFamily>? resolveFontFamily = null)
    {
        _resolveFontFamily = resolveFontFamily;
        Name = name;
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        Description = description;
        Category = string.IsNullOrWhiteSpace(category) ? "Otros estilos" : category;
        IsPrimaryStyle = isPrimaryStyle;
        _familyName = familyName;
        _tall = tall;
        _tallText = tall.ToString(CultureInfo.InvariantCulture);
        _weight = weight;
        _previewFontFamily = _resolveFontFamily?.Invoke(familyName) ?? new FontFamily(familyName);
    }

    public string Name { get; }
    public string DisplayName { get; }
    public string Description { get; }
    public string Category { get; }
    public bool IsPrimaryStyle { get; }
    public bool IsModified { get; private set; }

    [ObservableProperty]
    private string _familyName;

    [ObservableProperty]
    private int _tall;

    [ObservableProperty]
    private string _tallText = "16";

    private bool _isSyncingTallText;

    [ObservableProperty]
    private int _weight;

    [ObservableProperty]
    private FontFamily _previewFontFamily;

    public double PreviewFontSize => Math.Clamp(Tall, 10, 42);
    public FontWeight PreviewFontWeight => Weight >= 700 ? FontWeights.Bold : (Weight >= 550 ? FontWeights.SemiBold : FontWeights.Normal);
    public string WeightLabel => Weight switch
    {
        <= 300 => $"{Weight} (Ligera)",
        <= 550 => $"{Weight} (Normal)",
        <= 699 => $"{Weight} (Seminegrita)",
        _ => $"{Weight} (Negrita)"
    };

    partial void OnFamilyNameChanged(string value)
    {
        IsModified = true;
        RefreshPreviewFontFamily();
    }

    public void RefreshPreviewFontFamily()
    {
        if (!string.IsNullOrWhiteSpace(FamilyName))
        {
            PreviewFontFamily = _resolveFontFamily?.Invoke(FamilyName.Trim()) ?? new FontFamily(FamilyName.Trim());
        }
    }

    partial void OnTallChanged(int value)
    {
        IsModified = true;
        OnPropertyChanged(nameof(PreviewFontSize));
        if (!_isSyncingTallText)
        {
            _isSyncingTallText = true;
            TallText = value.ToString(CultureInfo.InvariantCulture);
            _isSyncingTallText = false;
        }
    }

    partial void OnTallTextChanged(string value)
    {
        if (_isSyncingTallText)
        {
            return;
        }

        if (int.TryParse(value?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) &&
            parsed >= 6)
        {
            _isSyncingTallText = true;
            Tall = Math.Clamp(parsed, 6, 160);
            _isSyncingTallText = false;
        }
    }

    [RelayCommand]
    private void CommitTallText()
    {
        var clamped = int.TryParse(TallText?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? Math.Clamp(parsed, 6, 160)
            : Math.Clamp(Tall, 6, 160);

        _isSyncingTallText = true;
        try
        {
            Tall = clamped;
            TallText = clamped.ToString(CultureInfo.InvariantCulture);
        }
        finally
        {
            _isSyncingTallText = false;
        }
    }

    partial void OnWeightChanged(int value)
    {
        IsModified = true;
        OnPropertyChanged(nameof(PreviewFontWeight));
        OnPropertyChanged(nameof(WeightLabel));
    }

    public void ResetModifiedFlag() => IsModified = false;
}

/// <summary>
public sealed record SchemeBorderStyleKindOption(SchemeBorderStyleKind Kind, string Label);

public sealed partial class SchemeBorderItemViewModel : ObservableObject
{
    private readonly Func<string?, HudColor?> _resolveColor;
    private readonly Func<string, int, int, HudColor?, ImageSource?>? _resolveNineSliceImage;

    public SchemeBorderItemViewModel(
        SchemeBorderEntry entry,
        Func<string?, HudColor?> resolveColor,
        Func<string, int, int, HudColor?, ImageSource?>? resolveNineSliceImage = null,
        bool? isPrimaryOverride = null)
    {
        _resolveColor = resolveColor;
        _resolveNineSliceImage = resolveNineSliceImage;
        Name = entry.Name;
        DisplayName = string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.Name : entry.DisplayName;
        Description = entry.Description;
        Category = string.IsNullOrWhiteSpace(entry.Category) ? "Otros bordes" : entry.Category;
        IsPrimaryStyle = isPrimaryOverride ?? entry.IsPrimaryStyle;

        _styleKind = entry.StyleKind;
        _roundedCorners = entry.BackgroundType == 2;
        _fillOrTintColorText = entry.FillOrTintColorRaw;
        _outlineColorText = entry.OutlineColorRaw;
        _thickness = Math.Clamp(entry.Thickness, 0, 12);
        _insetText = string.IsNullOrWhiteSpace(entry.InsetRaw) ? "0 0 0 0" : entry.InsetRaw;
        _imageName = entry.ImageName;
        _srcCornerSize = entry.SrcCornerWidth > 0 ? entry.SrcCornerWidth : 23;
        _drawCornerSize = entry.DrawCornerWidth > 0 ? entry.DrawCornerWidth : 8;

        RefreshPreview();
        ResetModifiedFlag();
    }

    public string Name { get; }
    public string DisplayName { get; }
    public string Description { get; }
    public string Category { get; }
    public bool IsPrimaryStyle { get; }
    public bool IsModified { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSolidOrRounded))]
    [NotifyPropertyChangedFor(nameof(IsLineSides))]
    [NotifyPropertyChangedFor(nameof(IsScalableImage))]
    [NotifyPropertyChangedFor(nameof(StyleKindSummary))]
    private SchemeBorderStyleKind _styleKind;

    [ObservableProperty]
    private bool _roundedCorners;

    [ObservableProperty]
    private string _fillOrTintColorText = string.Empty;

    [ObservableProperty]
    private string _outlineColorText = string.Empty;

    [ObservableProperty]
    private int _thickness;

    [ObservableProperty]
    private string _insetText = "0 0 0 0";

    [ObservableProperty]
    private string _imageName = string.Empty;

    [ObservableProperty]
    private int _srcCornerSize = 23;

    [ObservableProperty]
    private int _drawCornerSize = 8;

    [ObservableProperty]
    private Brush _previewBackgroundBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _previewBorderBrush = Brushes.Transparent;

    [ObservableProperty]
    private Thickness _previewBorderThickness = new(0);

    [ObservableProperty]
    private CornerRadius _previewCornerRadius = new(0);

    [ObservableProperty]
    private Brush _fillSwatchBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _outlineSwatchBrush = Brushes.Transparent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreviewBorderImage))]
    private ImageSource? _previewBorderImageSource;

    public bool IsSolidOrRounded => StyleKind == SchemeBorderStyleKind.SolidOrRounded;
    public bool IsLineSides => StyleKind == SchemeBorderStyleKind.LineSides;
    public bool IsScalableImage => StyleKind == SchemeBorderStyleKind.ScalableImage;
    public bool HasPreviewBorderImage => PreviewBorderImageSource is not null;

    public string StyleKindSummary => StyleKind switch
    {
        SchemeBorderStyleKind.LineSides => "4 líneas",
        SchemeBorderStyleKind.ScalableImage => string.Equals(ImageName.Trim(), "White", StringComparison.OrdinalIgnoreCase)
            ? "White tintable (9-slice)"
            : "Imagen 9-slice",
        _ => RoundedCorners ? "Caja redondeada" : "Caja sólida"
    };

    partial void OnStyleKindChanged(SchemeBorderStyleKind value)
    {
        IsModified = true;
        RefreshPreview();
    }

    partial void OnRoundedCornersChanged(bool value)
    {
        IsModified = true;
        OnPropertyChanged(nameof(StyleKindSummary));
        RefreshPreview();
    }

    partial void OnFillOrTintColorTextChanged(string value)
    {
        IsModified = true;
        RefreshPreview();
    }

    partial void OnOutlineColorTextChanged(string value)
    {
        IsModified = true;
        RefreshPreview();
    }

    partial void OnThicknessChanged(int value)
    {
        IsModified = true;
        RefreshPreview();
    }

    partial void OnInsetTextChanged(string value)
    {
        IsModified = true;
        RefreshPreview();
    }

    partial void OnImageNameChanged(string value)
    {
        IsModified = true;
        OnPropertyChanged(nameof(StyleKindSummary));
        RefreshPreview();
    }

    partial void OnSrcCornerSizeChanged(int value)
    {
        IsModified = true;
        RefreshPreview();
    }

    partial void OnDrawCornerSizeChanged(int value)
    {
        IsModified = true;
        RefreshPreview();
    }

    public void RefreshPreview()
    {
        var fillColor = _resolveColor(FillOrTintColorText);
        var outlineColor = _resolveColor(OutlineColorText);

        FillSwatchBrush = fillColor is not null ? CreateBrush(fillColor.Value) : Brushes.Transparent;
        OutlineSwatchBrush = outlineColor is not null ? CreateBrush(outlineColor.Value) : Brushes.Transparent;

        switch (StyleKind)
        {
            case SchemeBorderStyleKind.LineSides:
                PreviewBorderImageSource = null;
                PreviewBackgroundBrush = fillColor is { A: > 0 } lineFill
                    ? CreateBrush(lineFill)
                    : Brushes.Transparent;
                PreviewBorderBrush = outlineColor is { A: > 0 } lineOutline
                    ? CreateBrush(lineOutline)
                    : Brushes.Transparent;
                PreviewBorderThickness = new Thickness(Math.Clamp(Thickness, 0, 8));
                PreviewCornerRadius = new CornerRadius(0);
                break;

            case SchemeBorderStyleKind.ScalableImage:
                PreviewBorderImageSource = _resolveNineSliceImage?.Invoke(
                    ImageName,
                    Math.Max(1, SrcCornerSize),
                    Math.Max(1, DrawCornerSize),
                    fillColor);
                PreviewBackgroundBrush = PreviewBorderImageSource is null && fillColor is { A: > 0 } tintFill
                    ? CreateBrush(tintFill)
                    : Brushes.Transparent;
                PreviewBorderBrush = outlineColor is { A: > 0 } imgOutline && Thickness > 0
                    ? CreateBrush(imgOutline)
                    : Brushes.Transparent;
                PreviewBorderThickness = Thickness > 0 && outlineColor is { A: > 0 }
                    ? new Thickness(Math.Clamp(Thickness, 1, 6))
                    : new Thickness(0);
                PreviewCornerRadius = new CornerRadius(0);
                break;

            default:
                PreviewBorderImageSource = null;
                PreviewBackgroundBrush = fillColor is { A: > 0 } solidFill
                    ? CreateBrush(solidFill)
                    : Brushes.Transparent;
                PreviewBorderBrush = Brushes.Transparent;
                PreviewBorderThickness = new Thickness(0);
                PreviewCornerRadius = new CornerRadius(RoundedCorners ? 8 : 0);
                break;
        }
    }

    public SchemeBorderUpdateRequest ToUpdateRequest() => new(
        StyleKind,
        RoundedCorners,
        FillOrTintColorText,
        OutlineColorText,
        Math.Clamp(Thickness, 0, 12),
        InsetText,
        ImageName,
        Math.Max(1, SrcCornerSize),
        Math.Max(1, DrawCornerSize));

    public void ResetModifiedFlag() => IsModified = false;

    private static Brush CreateBrush(HudColor color)
    {
        var brush = new SolidColorBrush(Color.FromArgb(color.A, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }
}

/// <summary>
/// ViewModel modal amigable para editar los colores, fuentes y bordes globales del HUD.
/// </summary>
public sealed partial class ClientSchemeEditorViewModel : ObservableObject
{
    private readonly StudioProject _project;
    private readonly VdfDocument _schemeDocument;
    private readonly IHudScreenService _hudScreenService;
    private readonly ClientSchemeService _schemeService;
    private readonly IDialogService _dialogService;
    private readonly Func<Task> _onAppliedAsync;
    private readonly IFilePickerService? _filePickerService;
    private readonly Tf2FontRegistryService? _fontRegistry;
    private readonly Tf2TextureCacheService? _textureCache;

    private readonly List<SchemeColorItemViewModel> _allColors = [];
    private readonly List<SchemeFontItemViewModel> _allFonts = [];
    private readonly List<SchemeBorderItemViewModel> _allBorders = [];
    private bool _hasPendingBorderStructuralChanges;

    public ClientSchemeEditorViewModel(
        StudioProject project,
        VdfDocument schemeDocument,
        IHudScreenService hudScreenService,
        ClientSchemeService schemeService,
        IDialogService dialogService,
        Func<Task> onAppliedAsync,
        IFilePickerService? filePickerService = null,
        Tf2FontRegistryService? fontRegistry = null,
        Tf2TextureCacheService? textureCache = null)
    {
        _project = project;
        _schemeDocument = schemeDocument;
        _hudScreenService = hudScreenService;
        _schemeService = schemeService;
        _dialogService = dialogService;
        _onAppliedAsync = onAppliedAsync;
        _filePickerService = filePickerService;
        _fontRegistry = fontRegistry;
        _textureCache = textureCache;

        WindowTitle = $"Colores, Fuentes y Bordes del HUD — {_project.Name}";

        FontSelector = new CustomFontSelectorState(
            FontPickerTargetMode.FontFamilyName,
            _schemeService,
            () => _schemeDocument,
            () => SelectedFont?.FamilyName,
            committedFamily =>
            {
                if (SelectedFont is not null &&
                    !string.Equals(SelectedFont.FamilyName, committedFamily, StringComparison.Ordinal))
                {
                    SelectedFont.FamilyName = committedFamily;
                }
            });

        FontSelector.LoadOptions(
            _project.RootDirectory,
            _schemeDocument,
            _fontRegistry is not null ? _fontRegistry.ReadFontFamilyName : null);

        foreach (var entry in _schemeService.ListNamedColors(_schemeDocument))
        {
            var meta = string.IsNullOrWhiteSpace(entry.DisplayName)
                ? ClientSchemeService.GetColorStyleInfo(entry.Key)
                : new SchemeStyleMetadata(entry.Category, entry.DisplayName, entry.Description, entry.IsPrimaryStyle);

            var vm = new SchemeColorItemViewModel(
                entry.Key,
                entry.Color.ToRgbaString(),
                entry.Color,
                meta.DisplayName,
                meta.Description,
                meta.Category,
                meta.IsPrimaryStyle);
            vm.ResetModifiedFlag();
            _allColors.Add(vm);
            AvailableNamedColorKeys.Add(entry.Key);
        }

        foreach (var font in _schemeService.ListFonts(_schemeDocument))
        {
            var meta = string.IsNullOrWhiteSpace(font.DisplayName)
                ? ClientSchemeService.GetFontStyleInfo(font.Name)
                : new SchemeStyleMetadata(font.Category, font.DisplayName, font.Description, font.IsPrimaryStyle);

            var vm = new SchemeFontItemViewModel(
                font.Name,
                font.FamilyName,
                font.Tall,
                font.Weight,
                meta.DisplayName,
                meta.Description,
                meta.Category,
                meta.IsPrimaryStyle,
                ResolvePreviewFontFamily);
            vm.ResetModifiedFlag();
            _allFonts.Add(vm);
        }

        foreach (var border in _schemeService.ListBorders(_schemeDocument))
        {
            var borderVm = new SchemeBorderItemViewModel(
                border,
                raw => _schemeService.ResolveColor(_schemeDocument, raw),
                ResolveBorderPreviewImage);
            borderVm.ResetModifiedFlag();
            _allBorders.Add(borderVm);
        }

        FilteredColorsView = CollectionViewSource.GetDefaultView(FilteredColors);
        FilteredColorsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(SchemeColorItemViewModel.Category)));

        FilteredFontsView = CollectionViewSource.GetDefaultView(FilteredFonts);
        FilteredFontsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(SchemeFontItemViewModel.Category)));

        FilteredBordersView = CollectionViewSource.GetDefaultView(FilteredBorders);
        FilteredBordersView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(SchemeBorderItemViewModel.Category)));

        RefreshFilteredColors();
        RefreshFilteredFonts();
        RefreshFilteredBorders();
        SelectedColor = FilteredColors.FirstOrDefault();
        SelectedFont = FilteredFonts.FirstOrDefault();
        SelectedBorder = FilteredBorders.FirstOrDefault();
        FontSelector.SyncFromUnderlying(SelectedFont?.FamilyName, _schemeDocument);
    }

    public string WindowTitle { get; }
    public string HeaderDescription =>
        "Los cambios realizados aquí son globales para todo el HUD: en Colores ajustas la paleta general, en Fuentes cambias la tipografía y en Bordes diseñas marcos y estilos reutilizables.";

    public CustomFontSelectorState FontSelector { get; }
    public ObservableCollection<string> AvailableFamilies => FontSelector.PrimaryOptions;
    public ObservableCollection<string> AvailableNamedColorKeys { get; } = [];
    public IReadOnlyList<SchemeBorderStyleKindOption> BorderStyleKindOptions { get; } =
    [
        new(SchemeBorderStyleKind.SolidOrRounded, "Caja sólida o redondeada"),
        new(SchemeBorderStyleKind.LineSides, "4 líneas (bordes clásico)"),
        new(SchemeBorderStyleKind.ScalableImage, "Imagen 9-slice / Textura tintable")
    ];
    public ObservableCollection<SchemeColorItemViewModel> FilteredColors { get; } = [];
    public ObservableCollection<SchemeFontItemViewModel> FilteredFonts { get; } = [];
    public ObservableCollection<SchemeBorderItemViewModel> FilteredBorders { get; } = [];
    public ICollectionView FilteredColorsView { get; }
    public ICollectionView FilteredFontsView { get; }
    public ICollectionView FilteredBordersView { get; }

    [ObservableProperty]
    private int _selectedTabIndex;

    [ObservableProperty]
    private bool _showAllStyles;

    [ObservableProperty]
    private string _colorSearchText = string.Empty;

    [ObservableProperty]
    private SchemeColorItemViewModel? _selectedColor;

    [ObservableProperty]
    private string _fontSearchText = string.Empty;

    [ObservableProperty]
    private SchemeFontItemViewModel? _selectedFont;

    [ObservableProperty]
    private string _borderSearchText = string.Empty;

    [ObservableProperty]
    private string _newBorderName = string.Empty;

    [ObservableProperty]
    private SchemeBorderItemViewModel? _selectedBorder;

    [ObservableProperty]
    private string _statusMessage = "Mostrando los estilos principales del HUD. Activa 'Mostrar todos los estilos' para ver la lista completa.";

    public string ColorFilterSummary => ShowAllStyles
        ? $"Mostrando todos los colores ({FilteredColors.Count})"
        : $"Mostrando estilos principales ({FilteredColors.Count})";

    public string FontFilterSummary => ShowAllStyles
        ? $"Mostrando todas las fuentes ({FilteredFonts.Count})"
        : $"Mostrando estilos principales ({FilteredFonts.Count})";

    public string BorderFilterSummary => ShowAllStyles
        ? $"Mostrando todos los bordes ({FilteredBorders.Count})"
        : $"Mostrando bordes principales ({FilteredBorders.Count})";

    public event Action<bool>? CloseRequested;

    partial void OnShowAllStylesChanged(bool value)
    {
        RefreshFilteredColors();
        RefreshFilteredFonts();
        RefreshFilteredBorders();
    }

    partial void OnColorSearchTextChanged(string value) => RefreshFilteredColors();
    partial void OnFontSearchTextChanged(string value) => RefreshFilteredFonts();
    partial void OnBorderSearchTextChanged(string value) => RefreshFilteredBorders();
    partial void OnSelectedFontChanged(SchemeFontItemViewModel? value) =>
        FontSelector.SyncFromUnderlying(value?.FamilyName, _schemeDocument);

    private ImageSource? ResolveBorderPreviewImage(string imageName, int srcCorner, int drawCorner, HudColor? tint)
    {
        if (_textureCache is null || string.IsNullOrWhiteSpace(imageName))
        {
            return null;
        }

        return _textureCache.ResolveNineSliceBorder(
            _project.RootDirectory,
            imageName,
            240,
            82,
            srcCorner,
            srcCorner,
            drawCorner,
            drawCorner,
            tint);
    }

    private FontFamily ResolvePreviewFontFamily(string familyName) =>
        _fontRegistry is not null
            ? _fontRegistry.ResolveWpfFontFamily(_schemeDocument, familyName)
            : new FontFamily(familyName);

    [RelayCommand]
    private async Task ImportCustomFontAsync()
    {
        var sourcePath = _filePickerService?.PickCustomFontFile();
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return;
        }

        Core.Results.Result<ProjectCustomFont> result;
        if (_fontRegistry is not null)
        {
            result = await _fontRegistry.ImportAndRegisterCustomFontAsync(
                _project,
                sourcePath,
                _schemeDocument,
                _hudScreenService);
        }
        else
        {
            var rawImport = _schemeService.ImportCustomFont(_project.RootDirectory, sourcePath, _schemeDocument);
            result = rawImport.IsSuccess && rawImport.Value is not null
                ? Core.Results.Result<ProjectCustomFont>.Success(rawImport.Value.CustomFont)
                : Core.Results.Result<ProjectCustomFont>.Failure(
                    rawImport.ErrorCode ?? "Font.ImportFailed",
                    rawImport.ErrorMessage ?? "No se pudo importar la fuente.");

            if (result.IsSuccess)
            {
                await _hudScreenService.SaveClientSchemeAsync(_project, _schemeDocument);
            }
        }

        if (result.IsFailure || result.Value is null)
        {
            await _dialogService.ShowMessageAsync(
                "Error al cargar fuente personalizada",
                result.ErrorMessage ?? "No se pudo importar la fuente seleccionada.",
                isError: true);
            return;
        }

        var imported = result.Value;
        FontSelector.LoadOptions(
            _project.RootDirectory,
            _schemeDocument,
            _fontRegistry is not null ? _fontRegistry.ReadFontFamilyName : null);

        foreach (var fontItem in _allFonts)
        {
            fontItem.RefreshPreviewFontFamily();
        }

        if (SelectedFont is not null)
        {
            FontSelector.ApplyCustomFontSelection(imported, _schemeDocument);
            SelectedFont.RefreshPreviewFontFamily();
        }

        await _onAppliedAsync();
        StatusMessage = $"Fuente '{imported.FamilyName}' importada a resource/fonts/ y registrada en CustomFontFiles.";
    }

    private void RefreshFilteredColors()
    {
        var prevKey = SelectedColor?.Key;
        var filter = ColorSearchText.Trim();
        FilteredColors.Clear();
        foreach (var item in _allColors)
        {
            if (!ShowAllStyles && !item.IsPrimaryStyle)
            {
                continue;
            }

            if (string.IsNullOrEmpty(filter) ||
                item.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.Description.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.Category.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.Key.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                FilteredColors.Add(item);
            }
        }

        SelectedColor = prevKey is not null
            ? FilteredColors.FirstOrDefault(c => string.Equals(c.Key, prevKey, StringComparison.OrdinalIgnoreCase)) ?? FilteredColors.FirstOrDefault()
            : FilteredColors.FirstOrDefault();

        OnPropertyChanged(nameof(ColorFilterSummary));
    }

    private void RefreshFilteredFonts()
    {
        var prevName = SelectedFont?.Name;
        var filter = FontSearchText.Trim();
        FilteredFonts.Clear();
        foreach (var item in _allFonts)
        {
            if (!ShowAllStyles && !item.IsPrimaryStyle)
            {
                continue;
            }

            if (string.IsNullOrEmpty(filter) ||
                item.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.Description.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.Category.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.FamilyName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                FilteredFonts.Add(item);
            }
        }

        SelectedFont = prevName is not null
            ? FilteredFonts.FirstOrDefault(f => string.Equals(f.Name, prevName, StringComparison.OrdinalIgnoreCase)) ?? FilteredFonts.FirstOrDefault()
            : FilteredFonts.FirstOrDefault();

        OnPropertyChanged(nameof(FontFilterSummary));
    }

    private void RefreshFilteredBorders()
    {
        var prevName = SelectedBorder?.Name;
        var filter = BorderSearchText.Trim();
        FilteredBorders.Clear();
        foreach (var item in _allBorders)
        {
            if (!ShowAllStyles && !item.IsPrimaryStyle)
            {
                continue;
            }

            if (string.IsNullOrEmpty(filter) ||
                item.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.Description.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.Category.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                item.ImageName.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                FilteredBorders.Add(item);
            }
        }

        SelectedBorder = prevName is not null
            ? FilteredBorders.FirstOrDefault(b => string.Equals(b.Name, prevName, StringComparison.OrdinalIgnoreCase)) ?? FilteredBorders.FirstOrDefault()
            : FilteredBorders.FirstOrDefault();

        OnPropertyChanged(nameof(BorderFilterSummary));
    }

    [RelayCommand]
    private async Task CreateNewBorderAsync()
    {
        var requested = string.IsNullOrWhiteSpace(NewBorderName) ? null : NewBorderName.Trim();
        var created = _schemeService.CreateOrDuplicateBorder(_schemeDocument, requested, sourceBorderToDuplicate: null);
        if (created.IsFailure || created.Value is null)
        {
            await _dialogService.ShowMessageAsync(
                "No se pudo crear el borde",
                created.ErrorMessage ?? "No se pudo añadir el nuevo borde en ClientScheme.res.",
                isError: true);
            return;
        }

        var vm = new SchemeBorderItemViewModel(
            created.Value,
            raw => _schemeService.ResolveColor(_schemeDocument, raw),
            ResolveBorderPreviewImage,
            isPrimaryOverride: true);
        _allBorders.Insert(0, vm);
        _hasPendingBorderStructuralChanges = true;
        NewBorderName = string.Empty;
        RefreshFilteredBorders();
        SelectedBorder = vm;
        StatusMessage = $"Borde '{vm.Name}' creado. Ajusta su estilo y pulsa 'Aplicar' para guardarlo.";
    }

    [RelayCommand]
    private async Task DuplicateSelectedBorderAsync()
    {
        if (SelectedBorder is null)
        {
            return;
        }

        // Persist pending tweaks on the source border before duplicating it cleanly.
        if (SelectedBorder.IsModified)
        {
            _schemeService.UpdateBorder(_schemeDocument, SelectedBorder.Name, SelectedBorder.ToUpdateRequest());
        }

        var requested = string.IsNullOrWhiteSpace(NewBorderName) ? null : NewBorderName.Trim();
        var duplicated = _schemeService.CreateOrDuplicateBorder(
            _schemeDocument,
            requested,
            sourceBorderToDuplicate: SelectedBorder.Name);
        if (duplicated.IsFailure || duplicated.Value is null)
        {
            await _dialogService.ShowMessageAsync(
                "No se pudo duplicar el borde",
                duplicated.ErrorMessage ?? "No se pudo duplicar el borde seleccionado.",
                isError: true);
            return;
        }

        var vm = new SchemeBorderItemViewModel(
            duplicated.Value,
            raw => _schemeService.ResolveColor(_schemeDocument, raw),
            ResolveBorderPreviewImage,
            isPrimaryOverride: true);
        _allBorders.Insert(0, vm);
        _hasPendingBorderStructuralChanges = true;
        NewBorderName = string.Empty;
        RefreshFilteredBorders();
        SelectedBorder = vm;
        StatusMessage = $"Borde '{vm.Name}' duplicado a partir de '{SelectedBorder.Name}'.";
    }

    [RelayCommand]
    private async Task PickBorderFillColorAsync()
    {
        if (SelectedBorder is null)
        {
            return;
        }

        var initial = _schemeService.ResolveColor(_schemeDocument, SelectedBorder.FillOrTintColorText)?.ToRgbaString()
            ?? SelectedBorder.FillOrTintColorText;
        var picked = await _dialogService.ShowColorPickerDialogAsync(initial);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            SelectedBorder.FillOrTintColorText = picked;
        }
    }

    [RelayCommand]
    private async Task PickBorderOutlineColorAsync()
    {
        if (SelectedBorder is null)
        {
            return;
        }

        var initial = _schemeService.ResolveColor(_schemeDocument, SelectedBorder.OutlineColorText)?.ToRgbaString()
            ?? SelectedBorder.OutlineColorText;
        var picked = await _dialogService.ShowColorPickerDialogAsync(initial);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            SelectedBorder.OutlineColorText = picked;
        }
    }

    [RelayCommand]
    private void UseWhiteTintImageForBorder()
    {
        if (SelectedBorder is null)
        {
            return;
        }

        SelectedBorder.StyleKind = SchemeBorderStyleKind.ScalableImage;
        SelectedBorder.ImageName = "White";
        if (string.IsNullOrWhiteSpace(SelectedBorder.FillOrTintColorText))
        {
            SelectedBorder.FillOrTintColorText = "TanDark";
        }
    }

    [RelayCommand]
    private async Task PickBorderImageAsync()
    {
        if (SelectedBorder is null || _filePickerService is null)
        {
            return;
        }

        var sourceFile = _filePickerService.PickMediaFile(isGif: false);
        if (string.IsNullOrWhiteSpace(sourceFile))
        {
            return;
        }

        var imported = await _hudScreenService.ImportMediaAssetAsync(_project, sourceFile);
        if (imported.IsFailure || imported.Value is null)
        {
            await _dialogService.ShowMessageAsync(
                "Error al importar imagen 9-slice",
                imported.ErrorMessage ?? "No se pudo importar el archivo PNG seleccionado.",
                isError: true);
            return;
        }

        SelectedBorder.StyleKind = SchemeBorderStyleKind.ScalableImage;
        SelectedBorder.ImageName = imported.Value.VguiImageValue;
        if (string.IsNullOrWhiteSpace(SelectedBorder.FillOrTintColorText))
        {
            SelectedBorder.FillOrTintColorText = "White";
        }

        StatusMessage = $"Imagen '{imported.Value.VguiImageValue}' importada para el borde '{SelectedBorder.Name}'.";
    }

    [RelayCommand]
    private async Task PickSelectedColorAsync(SchemeColorItemViewModel? target)
    {
        var item = target ?? SelectedColor;
        if (item is null)
        {
            return;
        }

        SelectedColor = item;
        var picked = await _dialogService.ShowColorPickerDialogAsync(item.RgbaText);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            item.RgbaText = picked;
        }
    }

    [RelayCommand]
    private async Task ApplyChangesAsync()
    {
        var ok = await SaveAndRefreshAsync();
        if (ok)
        {
            StatusMessage = "Cambios aplicados a todo el HUD y reflejados en el lienzo.";
        }
    }

    [RelayCommand]
    private async Task SaveAndCloseAsync()
    {
        if (await SaveAndRefreshAsync())
        {
            CloseRequested?.Invoke(true);
        }
    }

    [RelayCommand]
    private void CloseWindow()
    {
        CloseRequested?.Invoke(false);
    }

    private async Task<bool> SaveAndRefreshAsync()
    {
        var updatedColors = 0;
        foreach (var colorItem in _allColors)
        {
            if (!colorItem.IsModified)
            {
                continue;
            }

            if (!colorItem.TryGetColor(out var parsed))
            {
                await _dialogService.ShowMessageAsync(
                    "Color no válido",
                    $"El color '{colorItem.DisplayName}' ('{colorItem.RgbaText}') debe usar cuatro números entre 0 y 255 (por ejemplo: 235 226 202 255).",
                    isError: true);
                return false;
            }

            if (_schemeService.UpdateNamedColor(_schemeDocument, colorItem.Key, parsed))
            {
                colorItem.ResetModifiedFlag();
                updatedColors++;
            }
        }

        var updatedFonts = 0;
        foreach (var fontItem in _allFonts)
        {
            if (!fontItem.IsModified)
            {
                continue;
            }

            if (_schemeService.UpdateFontTallAndWeight(
                    _schemeDocument,
                    fontItem.Name,
                    fontItem.Tall,
                    fontItem.Weight,
                    fontItem.FamilyName))
            {
                fontItem.ResetModifiedFlag();
                updatedFonts++;
            }
        }

        var updatedBorders = 0;
        foreach (var borderItem in _allBorders)
        {
            if (!borderItem.IsModified)
            {
                continue;
            }

            if (_schemeService.UpdateBorder(_schemeDocument, borderItem.Name, borderItem.ToUpdateRequest()))
            {
                borderItem.ResetModifiedFlag();
                updatedBorders++;
            }
        }

        if (updatedColors == 0 && updatedFonts == 0 && updatedBorders == 0 && !_hasPendingBorderStructuralChanges)
        {
            StatusMessage = "No hay cambios pendientes por aplicar.";
            return true;
        }

        var saveResult = await _hudScreenService.SaveClientSchemeAsync(_project, _schemeDocument);
        if (saveResult.IsFailure)
        {
            await _dialogService.ShowMessageAsync(
                "No se pudieron guardar los cambios",
                saveResult.ErrorMessage ?? "Ocurrió un error al guardar los estilos del HUD.",
                isError: true);
            return false;
        }

        _hasPendingBorderStructuralChanges = false;
        foreach (var borderItem in _allBorders)
        {
            borderItem.RefreshPreview();
        }

        await _onAppliedAsync();
        return true;
    }
}
