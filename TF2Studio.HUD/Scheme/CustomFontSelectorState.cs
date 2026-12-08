using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Scheme;

public enum FontPickerTargetMode
{
    /// <summary>
    /// El destino espera un nombre de estilo de la sección Fonts (Inspector, Detalle).
    /// </summary>
    SchemeStyleKey,

    /// <summary>
    /// El destino espera directamente el nombre de familia tipográfica (Ajustes globales, Editor de ClientScheme).
    /// </summary>
    FontFamilyName
}

/// <summary>
/// Estado reutilizable (MVVM en C# puro) para los 4 selectores de fuente del editor:
/// mantiene "Personalizada" en el índice 0, controla el bloque colapsable secundario y
/// resuelve/crea entradas en CustomFontFiles y Fonts sin corromper los archivos .res.
/// </summary>
public sealed class CustomFontSelectorState : INotifyPropertyChanged
{
    private readonly ClientSchemeService _schemeService;
    private readonly Func<VdfDocument?> _getSchemeDocument;
    private readonly Func<string?> _getCurrentUnderlyingValue;
    private readonly Action<string> _commitUnderlyingValue;
    private readonly Action<bool>? _onSchemeModified;

    private bool _isSyncing;
    private bool _isCustomMode;
    private string _primaryText = string.Empty;
    private ProjectCustomFont? _selectedCustomFont;
    private int _customFontSize = 16;

    public CustomFontSelectorState(
        FontPickerTargetMode targetMode,
        ClientSchemeService schemeService,
        Func<VdfDocument?> getSchemeDocument,
        Func<string?> getCurrentUnderlyingValue,
        Action<string> commitUnderlyingValue,
        Action<bool>? onSchemeModified = null)
    {
        TargetMode = targetMode;
        _schemeService = schemeService;
        _getSchemeDocument = getSchemeDocument;
        _getCurrentUnderlyingValue = getCurrentUnderlyingValue;
        _commitUnderlyingValue = commitUnderlyingValue;
        _onSchemeModified = onSchemeModified;

        PrimaryOptions.Add(ClientSchemeService.CustomFontOptionLabel);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public FontPickerTargetMode TargetMode { get; }
    public ObservableCollection<string> PrimaryOptions { get; } = [];
    public ObservableCollection<ProjectCustomFont> CustomFonts { get; } = [];

    public bool HasCustomFonts => CustomFonts.Count > 0;
    public bool HasNoCustomFonts => CustomFonts.Count == 0;
    public string CustomFontsEmptyHint => "Sin fuentes cargadas";

    public bool IsCustomSectionVisible => _isCustomMode || SelectedCustomFont is not null;

    public int CustomFontSize
    {
        get => _customFontSize;
        set
        {
            var clamped = Math.Clamp(value, 6, 160);
            if (_customFontSize == clamped && !_isSyncing)
            {
                return;
            }

            _customFontSize = clamped;
            OnPropertyChanged();

            if (_isSyncing)
            {
                return;
            }

            ApplyCustomFontSizeChange(clamped);
        }
    }

    public string PrimaryText
    {
        get => _primaryText;
        set
        {
            var next = value ?? string.Empty;
            if (string.Equals(_primaryText, next, StringComparison.Ordinal) && !_isSyncing)
            {
                return;
            }

            _primaryText = next;
            OnPropertyChanged();

            if (_isSyncing)
            {
                return;
            }

            HandleUserPrimaryTextChanged(next);
        }
    }

    public ProjectCustomFont? SelectedCustomFont
    {
        get => _selectedCustomFont;
        set
        {
            if (ReferenceEquals(_selectedCustomFont, value) &&
                (!_isSyncing || value is not null))
            {
                return;
            }

            _selectedCustomFont = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsCustomSectionVisible));

            if (_isSyncing || value is null)
            {
                return;
            }

            HandleUserCustomFontSelected(value);
        }
    }

    public void LoadOptions(
        string? projectRootDirectory,
        VdfDocument? schemeDocument,
        Func<string, string?>? familyNameResolver = null,
        IReadOnlyList<string>? fallbackPresets = null)
    {
        var previousUnderlying = _getCurrentUnderlyingValue();
        var previousSelectedCustomPath = SelectedCustomFont?.RelativeFontPath;
        var wasCustomMode = _isCustomMode;

        _isSyncing = true;
        try
        {
            var projectCustomFonts = _schemeService.GetProjectCustomFonts(
                projectRootDirectory,
                schemeDocument,
                familyNameResolver);

            CustomFonts.Clear();
            foreach (var font in projectCustomFonts)
            {
                CustomFonts.Add(font);
            }

            OnPropertyChanged(nameof(HasCustomFonts));
            OnPropertyChanged(nameof(HasNoCustomFonts));

            IReadOnlyList<string> presets = TargetMode == FontPickerTargetMode.SchemeStyleKey
                ? (schemeDocument is not null
                    ? _schemeService.GetPresetSchemeFontKeys(schemeDocument)
                    : (fallbackPresets ?? ["Default", "HudFontSmallBold", "HudFontMedium", "HudFontMediumBold", "HudFontBig", "HudFontGiant"]))
                : (schemeDocument is not null
                    ? _schemeService.GetPresetFontFamilies(schemeDocument, projectCustomFonts)
                    : (fallbackPresets ?? ["Verdana", "TF2 Build", "TF2 Secondary", "TF2", "Segoe UI", "Arial", "Tahoma", "Consolas"]));

            SyncPrimaryOptionsCollection(presets);

            if (!string.IsNullOrWhiteSpace(previousSelectedCustomPath))
            {
                _selectedCustomFont = CustomFonts.FirstOrDefault(f =>
                    string.Equals(f.RelativeFontPath, previousSelectedCustomPath, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                _selectedCustomFont = null;
            }

            _isCustomMode = wasCustomMode;
            OnPropertyChanged(nameof(SelectedCustomFont));
            OnPropertyChanged(nameof(IsCustomSectionVisible));
        }
        finally
        {
            _isSyncing = false;
        }

        SyncFromUnderlying(previousUnderlying, schemeDocument, preserveExplicitCustomMode: wasCustomMode);
    }

    public void SyncFromUnderlying(
        string? underlyingValue,
        VdfDocument? schemeDocument,
        bool preserveExplicitCustomMode = false)
    {
        _isSyncing = true;
        try
        {
            var matched = _schemeService.TryMatchProjectCustomFont(schemeDocument, underlyingValue, CustomFonts);
            if (matched is not null)
            {
                _isCustomMode = true;
                _selectedCustomFont = matched;

                var raw = underlyingValue?.Trim() ?? string.Empty;
                var isCustomStyleKey = raw.StartsWith(ClientSchemeService.CustomSchemeFontPrefix, StringComparison.OrdinalIgnoreCase);
                var isListedPreset = !isCustomStyleKey &&
                    PrimaryOptions.Skip(1).Contains(raw, StringComparer.OrdinalIgnoreCase);

                _primaryText = TargetMode == FontPickerTargetMode.FontFamilyName || !isListedPreset
                    ? ClientSchemeService.CustomFontOptionLabel
                    : raw;
            }
            else if (preserveExplicitCustomMode)
            {
                _isCustomMode = true;
                _selectedCustomFont = null;
                _primaryText = ClientSchemeService.CustomFontOptionLabel;
            }
            else
            {
                _isCustomMode = false;
                _selectedCustomFont = null;
                _primaryText = underlyingValue ?? string.Empty;
            }

            OnPropertyChanged(nameof(PrimaryText));
            OnPropertyChanged(nameof(SelectedCustomFont));
            OnPropertyChanged(nameof(IsCustomSectionVisible));
            _customFontSize = ResolveCurrentCustomFontSize(schemeDocument, underlyingValue);
            OnPropertyChanged(nameof(CustomFontSize));
        }
        finally
        {
            _isSyncing = false;
        }
    }

    public string ApplyCustomFontSelection(ProjectCustomFont font, VdfDocument? schemeDocument)
    {
        ArgumentNullException.ThrowIfNull(font);

        _isSyncing = true;
        try
        {
            _isCustomMode = true;
            _selectedCustomFont = CustomFonts.FirstOrDefault(f =>
                string.Equals(f.RelativeFontPath, font.RelativeFontPath, StringComparison.OrdinalIgnoreCase))
                ?? font;
            _primaryText = ClientSchemeService.CustomFontOptionLabel;

            OnPropertyChanged(nameof(PrimaryText));
            OnPropertyChanged(nameof(SelectedCustomFont));
            OnPropertyChanged(nameof(IsCustomSectionVisible));
        }
        finally
        {
            _isSyncing = false;
        }

        return ApplyAndCommitCustomFont(font, schemeDocument);
    }

    private void HandleUserPrimaryTextChanged(string rawValue)
    {
        var trimmed = rawValue.Trim();
        var schemeDocument = _getSchemeDocument();

        if (string.Equals(trimmed, ClientSchemeService.CustomFontOptionLabel, StringComparison.OrdinalIgnoreCase))
        {
            _isSyncing = true;
            try
            {
                _isCustomMode = true;
                _selectedCustomFont ??= _schemeService.TryMatchProjectCustomFont(
                    schemeDocument,
                    _getCurrentUnderlyingValue(),
                    CustomFonts);
                OnPropertyChanged(nameof(SelectedCustomFont));
                OnPropertyChanged(nameof(IsCustomSectionVisible));
            }
            finally
            {
                _isSyncing = false;
            }

            return;
        }

        var matched = _schemeService.TryMatchProjectCustomFont(schemeDocument, trimmed, CustomFonts);
        _isSyncing = true;
        try
        {
            _isCustomMode = matched is not null;
            _selectedCustomFont = matched;
            OnPropertyChanged(nameof(SelectedCustomFont));
            OnPropertyChanged(nameof(IsCustomSectionVisible));
        }
        finally
        {
            _isSyncing = false;
        }

        _commitUnderlyingValue(trimmed);
    }

    private void HandleUserCustomFontSelected(ProjectCustomFont selected)
    {
        _isSyncing = true;
        try
        {
            _isCustomMode = true;
            _primaryText = ClientSchemeService.CustomFontOptionLabel;
            OnPropertyChanged(nameof(PrimaryText));
            OnPropertyChanged(nameof(IsCustomSectionVisible));
        }
        finally
        {
            _isSyncing = false;
        }

        ApplyAndCommitCustomFont(selected, _getSchemeDocument());
    }

    private string ApplyAndCommitCustomFont(ProjectCustomFont selected, VdfDocument? schemeDocument)
    {
        string valueToCommit;
        if (TargetMode == FontPickerTargetMode.SchemeStyleKey)
        {
            var referenceKey = _getCurrentUnderlyingValue();
            valueToCommit = _schemeService.EnsureCustomSchemeFontStyle(
                schemeDocument,
                selected.FamilyName,
                referenceKey,
                defaultTall: _customFontSize);
            _schemeService.UpdateFontTall(schemeDocument, valueToCommit, _customFontSize);
            _isSyncing = true;
            _customFontSize = _schemeService.ResolveFontTall(schemeDocument, valueToCommit, _customFontSize);
            OnPropertyChanged(nameof(CustomFontSize));
            _isSyncing = false;
            _onSchemeModified?.Invoke(true);
        }
        else
        {
            valueToCommit = selected.FamilyName;
            _isSyncing = true;
            _customFontSize = ResolveCurrentCustomFontSize(schemeDocument, valueToCommit);
            OnPropertyChanged(nameof(CustomFontSize));
            _isSyncing = false;
            _onSchemeModified?.Invoke(false);
        }

        _commitUnderlyingValue(valueToCommit);
        return valueToCommit;
    }

    private int ResolveCurrentCustomFontSize(VdfDocument? schemeDocument, string? underlyingValue)
    {
        if (TargetMode == FontPickerTargetMode.SchemeStyleKey)
        {
            return _schemeService.ResolveFontTall(schemeDocument, underlyingValue, _customFontSize);
        }

        var family = _selectedCustomFont?.FamilyName ?? underlyingValue?.Trim();
        if (!string.IsNullOrWhiteSpace(family) && schemeDocument is not null)
        {
            var matchingFont = _schemeService.ListFonts(schemeDocument)
                .FirstOrDefault(f => string.Equals(f.FamilyName, family, StringComparison.OrdinalIgnoreCase));
            if (matchingFont is not null)
            {
                return Math.Clamp(matchingFont.Tall, 6, 160);
            }
        }

        return _schemeService.ResolveFontTall(schemeDocument, "HudFontMediumBold", 16);
    }

    private void ApplyCustomFontSizeChange(int newTall)
    {
        var schemeDocument = _getSchemeDocument();
        if (schemeDocument is null)
        {
            return;
        }

        if (TargetMode == FontPickerTargetMode.SchemeStyleKey)
        {
            var underlying = _getCurrentUnderlyingValue()?.Trim();
            if (!string.IsNullOrWhiteSpace(underlying) &&
                _schemeService.UpdateFontTall(schemeDocument, underlying, newTall))
            {
                _onSchemeModified?.Invoke(true);
                return;
            }

            if (SelectedCustomFont is not null)
            {
                var styleKey = _schemeService.EnsureCustomSchemeFontStyle(
                    schemeDocument,
                    SelectedCustomFont.FamilyName,
                    underlying,
                    defaultTall: newTall);
                _schemeService.UpdateFontTall(schemeDocument, styleKey, newTall);
                _onSchemeModified?.Invoke(true);
                _commitUnderlyingValue(styleKey);
            }

            return;
        }

        var targetFamily = SelectedCustomFont?.FamilyName ?? _getCurrentUnderlyingValue()?.Trim();
        var updatedAny = false;
        foreach (var fontEntry in _schemeService.ListFonts(schemeDocument))
        {
            if (string.Equals(fontEntry.FamilyName, targetFamily, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fontEntry.Name, "HudFontMediumBold", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(fontEntry.Name, "Default", StringComparison.OrdinalIgnoreCase))
            {
                updatedAny |= _schemeService.UpdateFontTall(schemeDocument, fontEntry.Name, newTall);
            }
        }

        if (updatedAny)
        {
            _onSchemeModified?.Invoke(true);
        }
    }

    private void SyncPrimaryOptionsCollection(IReadOnlyList<string> presets)
    {
        var desired = new List<string>(presets.Count + 1)
        {
            ClientSchemeService.CustomFontOptionLabel
        };

        foreach (var preset in presets)
        {
            if (!string.IsNullOrWhiteSpace(preset) &&
                !string.Equals(preset.Trim(), ClientSchemeService.CustomFontOptionLabel, StringComparison.OrdinalIgnoreCase) &&
                !desired.Contains(preset.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                desired.Add(preset.Trim());
            }
        }

        if (PrimaryOptions.Count == desired.Count &&
            PrimaryOptions.SequenceEqual(desired, StringComparer.Ordinal))
        {
            return;
        }

        while (PrimaryOptions.Count > 1)
        {
            PrimaryOptions.RemoveAt(PrimaryOptions.Count - 1);
        }

        if (PrimaryOptions.Count == 0)
        {
            PrimaryOptions.Add(ClientSchemeService.CustomFontOptionLabel);
        }
        else if (!string.Equals(PrimaryOptions[0], ClientSchemeService.CustomFontOptionLabel, StringComparison.Ordinal))
        {
            PrimaryOptions[0] = ClientSchemeService.CustomFontOptionLabel;
        }

        for (var i = 1; i < desired.Count; i++)
        {
            PrimaryOptions.Add(desired[i]);
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

