using System.Collections.ObjectModel;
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
/// ViewModel modal amigable para editar los colores y estilos de texto globales del HUD.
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

    private readonly List<SchemeColorItemViewModel> _allColors = [];
    private readonly List<SchemeFontItemViewModel> _allFonts = [];

    public ClientSchemeEditorViewModel(
        StudioProject project,
        VdfDocument schemeDocument,
        IHudScreenService hudScreenService,
        ClientSchemeService schemeService,
        IDialogService dialogService,
        Func<Task> onAppliedAsync,
        IFilePickerService? filePickerService = null,
        Tf2FontRegistryService? fontRegistry = null)
    {
        _project = project;
        _schemeDocument = schemeDocument;
        _hudScreenService = hudScreenService;
        _schemeService = schemeService;
        _dialogService = dialogService;
        _onAppliedAsync = onAppliedAsync;
        _filePickerService = filePickerService;
        _fontRegistry = fontRegistry;

        WindowTitle = $"Colores y Fuentes del HUD — {_project.Name}";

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

        FilteredColorsView = CollectionViewSource.GetDefaultView(FilteredColors);
        FilteredColorsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(SchemeColorItemViewModel.Category)));

        FilteredFontsView = CollectionViewSource.GetDefaultView(FilteredFonts);
        FilteredFontsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(SchemeFontItemViewModel.Category)));

        RefreshFilteredColors();
        RefreshFilteredFonts();
        SelectedColor = FilteredColors.FirstOrDefault();
        SelectedFont = FilteredFonts.FirstOrDefault();
        FontSelector.SyncFromUnderlying(SelectedFont?.FamilyName, _schemeDocument);
    }

    public string WindowTitle { get; }
    public string HeaderDescription =>
        "Los cambios realizados aquí son globales para todo el HUD: en Colores ajustas la paleta general y en Fuentes cambias el tamaño y estilo de texto.";

    public CustomFontSelectorState FontSelector { get; }
    public ObservableCollection<string> AvailableFamilies => FontSelector.PrimaryOptions;
    public ObservableCollection<SchemeColorItemViewModel> FilteredColors { get; } = [];
    public ObservableCollection<SchemeFontItemViewModel> FilteredFonts { get; } = [];
    public ICollectionView FilteredColorsView { get; }
    public ICollectionView FilteredFontsView { get; }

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
    private string _statusMessage = "Mostrando los estilos principales del HUD. Activa 'Mostrar todos los estilos' para ver la lista completa.";

    public string ColorFilterSummary => ShowAllStyles
        ? $"Mostrando todos los colores ({FilteredColors.Count})"
        : $"Mostrando estilos principales ({FilteredColors.Count})";

    public string FontFilterSummary => ShowAllStyles
        ? $"Mostrando todas las fuentes ({FilteredFonts.Count})"
        : $"Mostrando estilos principales ({FilteredFonts.Count})";

    public event Action<bool>? CloseRequested;

    partial void OnShowAllStylesChanged(bool value)
    {
        RefreshFilteredColors();
        RefreshFilteredFonts();
    }

    partial void OnColorSearchTextChanged(string value) => RefreshFilteredColors();
    partial void OnFontSearchTextChanged(string value) => RefreshFilteredFonts();
    partial void OnSelectedFontChanged(SchemeFontItemViewModel? value) =>
        FontSelector.SyncFromUnderlying(value?.FamilyName, _schemeDocument);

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

        if (updatedColors == 0 && updatedFonts == 0)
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

        await _onAppliedAsync();
        return true;
    }
}
