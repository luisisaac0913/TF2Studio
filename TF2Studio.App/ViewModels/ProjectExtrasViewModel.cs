using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TF2Studio.Application.Interfaces;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Materials;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Models.Parsing;

namespace TF2Studio.App.ViewModels;

public sealed record GameCrosshairOption(string Label, string FileValue);

/// <summary>
/// ViewModel de la ventana Proyecto (Sonidos, Viewmodels/Visual, Sensibilidad por clase, Miras y Resumen CFG).
/// </summary>
public sealed partial class ProjectExtrasViewModel : ObservableObject
{
    private static readonly IReadOnlyDictionary<string, string> ClassDisplayNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["scout"] = "Scout",
            ["soldier"] = "Soldier",
            ["pyro"] = "Pyro",
            ["demoman"] = "Demoman",
            ["heavyweapons"] = "Heavy",
            ["engineer"] = "Engineer",
            ["medic"] = "Medic",
            ["sniper"] = "Sniper",
            ["spy"] = "Spy"
        };

    private readonly StudioProject _project;
    private readonly IProjectRepository _projectRepository;
    private readonly Tf2AudioAssetService _audioAssetService;
    private readonly TransparentViewmodelService _transparentViewmodelService;
    private readonly HudCrosshairService _hudCrosshairService;
    private readonly MenuBackgroundService _menuBackgroundService;
    private readonly StartupAndMusicService _startupAndMusicService;
    private readonly IImageDecodeService _imageDecodeService;
    private readonly Tf2CfgGeneratorService _cfgGeneratorService;
    private readonly IAudioPreviewService _audioPreviewService;
    private readonly IFilePickerService _filePickerService;
    private readonly IDialogService _dialogService;
    private readonly ITf2InstallationService? _tf2InstallationService;
    private readonly VdfDocument? _openHudLayoutDocument;
    private readonly HudScreenDocument? _openMainMenuScreen;

    private readonly ProjectExtrasConfig _workingConfig;
    private readonly Dictionary<Tf2AudioSlot, byte[]> _defaultVpkAudioCache = [];
    private string? _detectedTfDirectory;
    private IReadOnlyDictionary<string, string> _generatedPreviewFiles = new Dictionary<string, string>();
    private DecodedRgbaImage? _pendingBackgroundImage;
    private bool _clearBackgroundRequested;
    private string? _pendingStartupVideoSourcePath;
    private string? _pendingMenuMusicSourcePath;
    private string? _pendingMenuMusicWarning;
    private bool _isBusy;

    [ObservableProperty]
    private int _selectedTabIndex;

    [ObservableProperty]
    private string _statusMessage = "Personaliza sonidos, cámara y controles del proyecto.";

    // --- Pestaña 1: Sonidos ---
    [ObservableProperty]
    private bool _hitsoundEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HitsoundDisplayName))]
    [NotifyPropertyChangedFor(nameof(HasHitsound))]
    [NotifyPropertyChangedFor(nameof(CanPlayHitsoundPreview))]
    [NotifyPropertyChangedFor(nameof(HitsoundPreviewTooltip))]
    private string _hitsoundWavPath = string.Empty;

    [ObservableProperty]
    private string _hitsoundFormatStatus = "Predeterminado";

    [ObservableProperty]
    private bool _hitsoundFormatIsValid = true;

    [ObservableProperty]
    private double _hitsoundVolume;

    [ObservableProperty]
    private int _hitsoundPitchMin;

    [ObservableProperty]
    private int _hitsoundPitchMax;

    [ObservableProperty]
    private bool _killsoundEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KillsoundDisplayName))]
    [NotifyPropertyChangedFor(nameof(HasKillsound))]
    [NotifyPropertyChangedFor(nameof(CanPlayKillsoundPreview))]
    [NotifyPropertyChangedFor(nameof(KillsoundPreviewTooltip))]
    private string _killsoundWavPath = string.Empty;

    [ObservableProperty]
    private string _killsoundFormatStatus = "Predeterminado";

    [ObservableProperty]
    private bool _killsoundFormatIsValid = true;

    [ObservableProperty]
    private double _killsoundVolume;

    [ObservableProperty]
    private int _killsoundPitchMin;

    [ObservableProperty]
    private int _killsoundPitchMax;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonHoverDisplayName))]
    [NotifyPropertyChangedFor(nameof(HasButtonHoverSound))]
    [NotifyPropertyChangedFor(nameof(CanPlayButtonHoverPreview))]
    [NotifyPropertyChangedFor(nameof(ButtonHoverPreviewTooltip))]
    private string _buttonHoverWavPath = string.Empty;

    [ObservableProperty]
    private string _buttonHoverFormatStatus = "Original de TF2 (de fábrica)";

    [ObservableProperty]
    private bool _buttonHoverFormatIsValid = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonClickDisplayName))]
    [NotifyPropertyChangedFor(nameof(HasButtonClickSound))]
    [NotifyPropertyChangedFor(nameof(CanPlayButtonClickPreview))]
    [NotifyPropertyChangedFor(nameof(ButtonClickPreviewTooltip))]
    private string _buttonClickWavPath = string.Empty;

    [ObservableProperty]
    private string _buttonClickFormatStatus = "Original de TF2 (de fábrica)";

    [ObservableProperty]
    private bool _buttonClickFormatIsValid = true;

    // --- Pestaña 2: Viewmodels y Visual ---
    [ObservableProperty]
    private bool _transparentViewmodelsEnabled;

    [ObservableProperty]
    private double _transparentViewmodelOpacity;

    [ObservableProperty]
    private int _viewmodelFov;

    [ObservableProperty]
    private bool _useMinimalViewmodels;

    [ObservableProperty]
    private bool _drawViewmodel;

    [ObservableProperty]
    private int _desiredFov;

    [ObservableProperty]
    private bool _hudMinmode;

    [ObservableProperty]
    private bool _damageNumbersEnabled;

    [ObservableProperty]
    private bool _damageBatching;

    [ObservableProperty]
    private bool _fastWeaponSwitch;

    [ObservableProperty]
    private bool _autoReload;

    // --- Pestaña 3: Sensibilidad y Clases ---
    [ObservableProperty]
    private double _globalSensitivity;

    [ObservableProperty]
    private double _zoomSensitivityRatio;

    [ObservableProperty]
    private bool _rawInput;

    [ObservableProperty]
    private int _mouseAcceleration;

    // --- Pestaña 4: Miras ---
    [ObservableProperty]
    private bool _useHudCrosshair;

    [ObservableProperty]
    private bool _hideGameCrosshairWhenHudActive = true;

    [ObservableProperty]
    private string _crosshairGlyph = "+";

    [ObservableProperty]
    private string _crosshairFontName = "HudFontMediumBold";

    [ObservableProperty]
    private int _crosshairSize = 28;

    [ObservableProperty]
    private string _crosshairColorRgba = "0 255 128 255";

    [ObservableProperty]
    private Brush _crosshairSwatchBrush = Brushes.LimeGreen;

    [ObservableProperty]
    private int _crosshairOpacityPercent = 100;

    [ObservableProperty]
    private double _gameCrosshairScale = 32.0;

    [ObservableProperty]
    private string _gameCrosshairFile = string.Empty;

    [ObservableProperty]
    private string _gameCrosshairColor = "0 255 0 255";

    [ObservableProperty]
    private Brush _gameCrosshairSwatchBrush = Brushes.Lime;

    // --- Pestaña 5: Fondos y Entrada ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BackgroundDisplayName))]
    [NotifyPropertyChangedFor(nameof(HasCustomBackground))]
    private string _customBackgroundPath = string.Empty;

    [ObservableProperty]
    private bool _overrideSeasonalBackgrounds = true;

    [ObservableProperty]
    private string _backgroundStatusText = "Fondo clásico de TF2 (sin archivos personalizados)";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBackgroundPreview))]
    private ImageSource? _backgroundPreviewImageSource;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSelectCustomStartupVideo))]
    private bool _skipStartupVideo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartupVideoDisplayName))]
    private string _customStartupVideoPath = string.Empty;

    [ObservableProperty]
    private string _startupVideoStatusText = "Intro original de Valve activada";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MenuMusicDisplayName))]
    private string _customMenuMusicPath = string.Empty;

    [ObservableProperty]
    private string _menuMusicStatusText = "Música original de TF2";

    // --- Pestaña 6: Resumen CFG ---
    [ObservableProperty]
    private string _selectedCfgFileName = "cfg/tf2studio_base.cfg";

    [ObservableProperty]
    private string _selectedCfgPreviewContent = string.Empty;

    public ProjectExtrasViewModel(
        StudioProject project,
        IProjectRepository projectRepository,
        Tf2AudioAssetService audioAssetService,
        TransparentViewmodelService transparentViewmodelService,
        HudCrosshairService hudCrosshairService,
        MenuBackgroundService menuBackgroundService,
        StartupAndMusicService startupAndMusicService,
        IImageDecodeService imageDecodeService,
        Tf2CfgGeneratorService cfgGeneratorService,
        IAudioPreviewService audioPreviewService,
        IFilePickerService filePickerService,
        IDialogService dialogService,
        VdfDocument? openHudLayoutDocument = null,
        HudScreenDocument? openMainMenuScreen = null,
        int initialTabIndex = 0,
        ITf2InstallationService? tf2InstallationService = null)
    {
        _project = project;
        _projectRepository = projectRepository;
        _audioAssetService = audioAssetService;
        _transparentViewmodelService = transparentViewmodelService;
        _hudCrosshairService = hudCrosshairService;
        _menuBackgroundService = menuBackgroundService;
        _startupAndMusicService = startupAndMusicService;
        _imageDecodeService = imageDecodeService;
        _cfgGeneratorService = cfgGeneratorService;
        _audioPreviewService = audioPreviewService;
        _filePickerService = filePickerService;
        _dialogService = dialogService;
        _tf2InstallationService = tf2InstallationService;
        _openHudLayoutDocument = openHudLayoutDocument;
        _openMainMenuScreen = openMainMenuScreen;

        _workingConfig = (project.Extras ?? new ProjectExtrasConfig()).Clone();
        _workingConfig.Controls.EnsureAllClassesPresent();
        _selectedTabIndex = Math.Clamp(initialTabIndex, 0, 5);

        LoadFieldsFromWorkingConfig();
        RefreshAudioStatus();
        RefreshMenuMediaStatus();
        RefreshCrosshairSwatches();
        RefreshCfgPreview();
        _ = LoadDefaultTf2AudioAvailabilityAsync();
    }

    public event Action<bool>? CloseRequested;

    public string WindowTitle => $"Proyecto — {_project.Name}";
    public string HitsoundDisplayName => string.IsNullOrWhiteSpace(HitsoundWavPath) ? "Predeterminado" : Path.GetFileName(HitsoundWavPath);
    public bool HasHitsound => !string.IsNullOrWhiteSpace(HitsoundWavPath);
    public bool CanPlayHitsoundPreview => HasHitsound || _defaultVpkAudioCache.ContainsKey(Tf2AudioSlot.Hitsound);
    public string HitsoundPreviewTooltip => BuildPreviewTooltip(
        HasHitsound,
        CanPlayHitsoundPreview,
        "Escuchar hitsound con volumen y tono configurados");

    public string KillsoundDisplayName => string.IsNullOrWhiteSpace(KillsoundWavPath) ? "Predeterminado" : Path.GetFileName(KillsoundWavPath);
    public bool HasKillsound => !string.IsNullOrWhiteSpace(KillsoundWavPath);
    public bool CanPlayKillsoundPreview => HasKillsound || _defaultVpkAudioCache.ContainsKey(Tf2AudioSlot.Killsound);
    public string KillsoundPreviewTooltip => BuildPreviewTooltip(
        HasKillsound,
        CanPlayKillsoundPreview,
        "Escuchar killsound con volumen y tono configurados");

    public string ButtonHoverDisplayName => string.IsNullOrWhiteSpace(ButtonHoverWavPath) ? "Original de TF2" : Path.GetFileName(ButtonHoverWavPath);
    public bool HasButtonHoverSound => !string.IsNullOrWhiteSpace(ButtonHoverWavPath);
    public bool CanPlayButtonHoverPreview => HasButtonHoverSound || _defaultVpkAudioCache.ContainsKey(Tf2AudioSlot.ButtonHover);
    public string ButtonHoverPreviewTooltip => BuildPreviewTooltip(
        HasButtonHoverSound,
        CanPlayButtonHoverPreview,
        "Escuchar sonido hover");

    public string ButtonClickDisplayName => string.IsNullOrWhiteSpace(ButtonClickWavPath) ? "Original de TF2" : Path.GetFileName(ButtonClickWavPath);
    public bool HasButtonClickSound => !string.IsNullOrWhiteSpace(ButtonClickWavPath);
    public bool CanPlayButtonClickPreview => HasButtonClickSound || _defaultVpkAudioCache.ContainsKey(Tf2AudioSlot.ButtonClick);
    public string ButtonClickPreviewTooltip => BuildPreviewTooltip(
        HasButtonClickSound,
        CanPlayButtonClickPreview,
        "Escuchar sonido clic");
    public string BackgroundDisplayName => string.IsNullOrWhiteSpace(CustomBackgroundPath) ? "Fondo clásico de TF2" : Path.GetFileName(CustomBackgroundPath);
    public bool HasCustomBackground => !string.IsNullOrWhiteSpace(CustomBackgroundPath);
    public bool HasBackgroundPreview => BackgroundPreviewImageSource is not null;
    public bool CanSelectCustomStartupVideo => !SkipStartupVideo;
    public string StartupVideoDisplayName => SkipStartupVideo
        ? "Omitido (arranque rápido)"
        : string.IsNullOrWhiteSpace(CustomStartupVideoPath)
            ? "Intro original de Valve"
            : Path.GetFileName(CustomStartupVideoPath);
    public string MenuMusicDisplayName => string.IsNullOrWhiteSpace(CustomMenuMusicPath)
        ? "Música original de TF2"
        : Path.GetFileName(CustomMenuMusicPath);
    public ObservableCollection<ClassOverrideItemViewModel> ClassItems { get; } = [];
    public ObservableCollection<string> CfgFileNames { get; } = [];

    public IReadOnlyList<string> CrosshairGlyphPresets { get; } = ["+", "·", "o", "x", "⊕", "¤"];

    public IReadOnlyList<string> CrosshairFontOptions { get; } =
    [
        "HudFontMediumBold",
        "HudFontBig",
        "HudFontGiantBold",
        "HudFontSmallBold",
        "Default"
    ];

    public IReadOnlyList<GameCrosshairOption> GameCrosshairOptions { get; } =
    [
        new("Predeterminada por arma", ""),
        new("Cruz clásica", "crosshair1"),
        new("Cruz con punto", "crosshair2"),
        new("Círculo", "crosshair3"),
        new("Equis (X)", "crosshair4"),
        new("Punto simple", "crosshair5"),
        new("Cruz con anillo", "crosshair6"),
        new("Cruz abierta", "crosshair7")
    ];

    public double HudCrosshairPreviewOpacity => Math.Clamp(CrosshairOpacityPercent / 100.0, 0.1, 1.0);
    public double HudCrosshairPreviewFontSize => Math.Clamp(CrosshairSize, 12, 64);

    public void StopAudioPreview() => _audioPreviewService.Stop();

    public int ViewmodelFovSliderValue
    {
        get => Math.Clamp(ViewmodelFov, 54, 150);
        set
        {
            var clamped = Math.Clamp(value, 54, 150);
            if (ViewmodelFov != clamped)
            {
                ViewmodelFov = clamped;
            }
        }
    }

    partial void OnSelectedCfgFileNameChanged(string value) => UpdateSelectedCfgContent();

    partial void OnHitsoundEnabledChanged(bool value) => RefreshCfgPreview();
    partial void OnHitsoundVolumeChanged(double value) => RefreshCfgPreview();
    partial void OnHitsoundPitchMinChanged(int value) => RefreshCfgPreview();
    partial void OnHitsoundPitchMaxChanged(int value) => RefreshCfgPreview();
    partial void OnKillsoundEnabledChanged(bool value) => RefreshCfgPreview();
    partial void OnKillsoundVolumeChanged(double value) => RefreshCfgPreview();
    partial void OnKillsoundPitchMinChanged(int value) => RefreshCfgPreview();
    partial void OnKillsoundPitchMaxChanged(int value) => RefreshCfgPreview();

    partial void OnTransparentViewmodelsEnabledChanged(bool value) => RefreshCfgPreview();
    partial void OnTransparentViewmodelOpacityChanged(double value) => RefreshCfgPreview();
    partial void OnViewmodelFovChanged(int value)
    {
        OnPropertyChanged(nameof(ViewmodelFovSliderValue));
        RefreshCfgPreview();
    }
    partial void OnUseMinimalViewmodelsChanged(bool value) => RefreshCfgPreview();
    partial void OnDrawViewmodelChanged(bool value) => RefreshCfgPreview();
    partial void OnDesiredFovChanged(int value) => RefreshCfgPreview();
    partial void OnHudMinmodeChanged(bool value) => RefreshCfgPreview();
    partial void OnDamageNumbersEnabledChanged(bool value) => RefreshCfgPreview();
    partial void OnDamageBatchingChanged(bool value) => RefreshCfgPreview();
    partial void OnFastWeaponSwitchChanged(bool value) => RefreshCfgPreview();
    partial void OnAutoReloadChanged(bool value) => RefreshCfgPreview();

    partial void OnGlobalSensitivityChanged(double value) => RefreshCfgPreview();
    partial void OnZoomSensitivityRatioChanged(double value) => RefreshCfgPreview();
    partial void OnRawInputChanged(bool value) => RefreshCfgPreview();
    partial void OnMouseAccelerationChanged(int value) => RefreshCfgPreview();

    partial void OnUseHudCrosshairChanged(bool value) => RefreshCfgPreview();
    partial void OnHideGameCrosshairWhenHudActiveChanged(bool value) => RefreshCfgPreview();
    partial void OnCrosshairGlyphChanged(string value) => RefreshCfgPreview();
    partial void OnCrosshairFontNameChanged(string value) => RefreshCfgPreview();
    partial void OnCrosshairSizeChanged(int value)
    {
        OnPropertyChanged(nameof(HudCrosshairPreviewFontSize));
        RefreshCfgPreview();
    }
    partial void OnCrosshairColorRgbaChanged(string value)
    {
        RefreshCrosshairSwatches();
        RefreshCfgPreview();
    }
    partial void OnCrosshairOpacityPercentChanged(int value)
    {
        OnPropertyChanged(nameof(HudCrosshairPreviewOpacity));
        RefreshCfgPreview();
    }
    partial void OnGameCrosshairScaleChanged(double value) => RefreshCfgPreview();
    partial void OnGameCrosshairFileChanged(string value) => RefreshCfgPreview();
    partial void OnGameCrosshairColorChanged(string value)
    {
        RefreshCrosshairSwatches();
        RefreshCfgPreview();
    }

    [RelayCommand]
    private void SelectCrosshairGlyphPreset(string? glyph)
    {
        if (!string.IsNullOrEmpty(glyph))
        {
            CrosshairGlyph = glyph;
        }
    }

    [RelayCommand]
    private async Task PickHudCrosshairColorAsync()
    {
        var picked = await _dialogService.ShowColorPickerDialogAsync(CrosshairColorRgba);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            CrosshairColorRgba = picked;
        }
    }

    [RelayCommand]
    private async Task PickGameCrosshairColorAsync()
    {
        var picked = await _dialogService.ShowColorPickerDialogAsync(GameCrosshairColor);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            GameCrosshairColor = picked;
        }
    }

    [RelayCommand]
    private async Task BrowseHitsoundAsync() => await ImportSoundAsync(Tf2AudioSlot.Hitsound);

    [RelayCommand]
    private async Task BrowseKillsoundAsync() => await ImportSoundAsync(Tf2AudioSlot.Killsound);

    [RelayCommand]
    private void ClearHitsound()
    {
        _audioAssetService.DeleteProjectAudio(_project, Tf2AudioSlot.Hitsound);
        HitsoundWavPath = string.Empty;
        RefreshAudioStatus();
        StatusMessage = "Hitsound personalizado quitado.";
    }

    [RelayCommand]
    private void ClearKillsound()
    {
        _audioAssetService.DeleteProjectAudio(_project, Tf2AudioSlot.Killsound);
        KillsoundWavPath = string.Empty;
        RefreshAudioStatus();
        StatusMessage = "Killsound personalizado quitado.";
    }

    [RelayCommand]
    private async Task PlayHitsoundPreviewAsync()
    {
        var pitch = (HitsoundPitchMin + HitsoundPitchMax) / 2;
        await PlaySoundPreviewAsync(Tf2AudioSlot.Hitsound, HitsoundVolume, pitch);
    }

    [RelayCommand]
    private async Task PlayKillsoundPreviewAsync()
    {
        var pitch = (KillsoundPitchMin + KillsoundPitchMax) / 2;
        await PlaySoundPreviewAsync(Tf2AudioSlot.Killsound, KillsoundVolume, pitch);
    }

    [RelayCommand]
    private async Task BrowseButtonHoverAsync() => await ImportSoundAsync(Tf2AudioSlot.ButtonHover);

    [RelayCommand]
    private async Task BrowseButtonClickAsync() => await ImportSoundAsync(Tf2AudioSlot.ButtonClick);

    [RelayCommand]
    private void ClearButtonHover()
    {
        _audioAssetService.DeleteProjectAudio(_project, Tf2AudioSlot.ButtonHover);
        ButtonHoverWavPath = string.Empty;
        RefreshAudioStatus();
        StatusMessage = "Sonido hover global restaurado al original de TF2.";
    }

    [RelayCommand]
    private void ClearButtonClick()
    {
        _audioAssetService.DeleteProjectAudio(_project, Tf2AudioSlot.ButtonClick);
        ButtonClickWavPath = string.Empty;
        RefreshAudioStatus();
        StatusMessage = "Sonido clic global restaurado al original de TF2.";
    }

    [RelayCommand]
    private async Task PlayButtonHoverPreviewAsync() =>
        await PlaySoundPreviewAsync(Tf2AudioSlot.ButtonHover, volume: 0.85, pitch: 100);

    [RelayCommand]
    private async Task PlayButtonClickPreviewAsync() =>
        await PlaySoundPreviewAsync(Tf2AudioSlot.ButtonClick, volume: 0.85, pitch: 100);

    [RelayCommand]
    private void StopPreview() => _audioPreviewService.Stop();

    partial void OnSkipStartupVideoChanged(bool value)
    {
        if (value)
        {
            _pendingStartupVideoSourcePath = null;
        }

        OnPropertyChanged(nameof(StartupVideoDisplayName));
        RefreshMenuMediaStatus();
    }

    [RelayCommand]
    private async Task BrowseBackgroundImageAsync()
    {
        var picked = _filePickerService.PickBackgroundImageFile();
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        try
        {
            var decoded = _imageDecodeService.DecodeToRgba(picked);
            _pendingBackgroundImage = decoded;
            _clearBackgroundRequested = false;
            CustomBackgroundPath = Path.GetFileName(picked);
            BackgroundPreviewImageSource = CreateFrozenPreviewBitmap(decoded.Width, decoded.Height, decoded.RgbaPixels);
            BackgroundStatusText = $"Imagen lista ({decoded.Width}×{decoded.Height} px) — se exportará en 1024×1024 y 2048×1024 al guardar.";
            StatusMessage = "Imagen de fondo cargada. Pulsa Aplicar y Guardar para generar las texturas del menú.";
        }
        catch (Exception ex)
        {
            await _dialogService.ShowMessageAsync("No se pudo cargar la imagen", ex.Message, isError: true);
        }
    }

    [RelayCommand]
    private void RestoreClassicBackground()
    {
        _pendingBackgroundImage = null;
        _clearBackgroundRequested = true;
        CustomBackgroundPath = string.Empty;
        BackgroundPreviewImageSource = null;
        BackgroundStatusText = "Se restaurará el fondo clásico de TF2 al guardar.";
        StatusMessage = "Fondo clásico seleccionado.";
    }

    [RelayCommand]
    private void BrowseStartupVideo()
    {
        var picked = _filePickerService.PickStartupVideoFile();
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        SkipStartupVideo = false;
        _pendingStartupVideoSourcePath = picked;
        CustomStartupVideoPath = Path.GetFileName(picked);
        RefreshMenuMediaStatus();
        StatusMessage = $"Video de inicio '{Path.GetFileName(picked)}' listo para aplicarse al guardar.";
    }

    [RelayCommand]
    private void ClearStartupVideo()
    {
        SkipStartupVideo = false;
        _pendingStartupVideoSourcePath = null;
        CustomStartupVideoPath = string.Empty;
        RefreshMenuMediaStatus();
        StatusMessage = "Se restaurará la intro original de Valve al guardar.";
    }

    [RelayCommand]
    private async Task BrowseMenuMusicAsync()
    {
        var picked = _filePickerService.PickMenuMusicFile();
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        var ext = Path.GetExtension(picked).ToLowerInvariant();
        string? mp3ConversionNote = null;
        if (ext == ".mp3")
        {
            var bytes = await File.ReadAllBytesAsync(picked);
            var mp3Inspection = StartupAndMusicService.InspectMp3Bytes(bytes);
            if (!mp3Inspection.IsValidMp3)
            {
                await _dialogService.ShowMessageAsync(
                    "Archivo MP3 no válido",
                    mp3Inspection.WarningMessage ?? "El archivo seleccionado no tiene una cabecera MP3/ID3 válida.",
                    isError: true);
                return;
            }

            if (mp3Inspection.SampleRate > 0 && !mp3Inspection.IsTf2Compatible)
            {
                mp3ConversionNote = $"Pista MP3 a {mp3Inspection.SampleRate} Hz — se convertirá automáticamente a MP3 44100 Hz compatible con TF2 al guardar.";
            }
        }
        else if (ext == ".wav")
        {
            var inspection = _audioAssetService.InspectFile(picked);
            if (!inspection.IsValidWave)
            {
                await _dialogService.ShowMessageAsync(
                    "Archivo WAV no válido",
                    inspection.IssueMessage ?? "El archivo WAV seleccionado no es compatible.",
                    isError: true);
                return;
            }

            mp3ConversionNote = "Pista WAV lista — se convertirá automáticamente a MP3 44100 Hz (33 slots de TF2) al guardar.";
        }
        else
        {
            await _dialogService.ShowMessageAsync(
                "Formato no compatible",
                "Selecciona una pista .mp3 o .wav para la música del menú.",
                isError: true);
            return;
        }

        _pendingMenuMusicSourcePath = picked;
        _pendingMenuMusicWarning = mp3ConversionNote;
        CustomMenuMusicPath = Path.GetFileName(picked);
        RefreshMenuMediaStatus();
        StatusMessage = mp3ConversionNote ??
            $"Pista '{Path.GetFileName(picked)}' lista para copiar en los {StartupAndMusicService.AllMenuMusicBasePaths.Count} slots de TF2 al guardar.";
    }

    [RelayCommand]
    private async Task PlayMenuMusicPreviewAsync()
    {
        try
        {
            string? pathToPlay = null;
            if (!string.IsNullOrWhiteSpace(_pendingMenuMusicSourcePath) && File.Exists(_pendingMenuMusicSourcePath))
            {
                pathToPlay = _pendingMenuMusicSourcePath;
            }
            else if (!string.IsNullOrWhiteSpace(CustomMenuMusicPath) && !string.IsNullOrWhiteSpace(_project.RootDirectory))
            {
                var relPath = CustomMenuMusicPath.Replace('/', Path.DirectorySeparatorChar);
                var candidate = Path.Combine(_project.RootDirectory, relPath);
                if (File.Exists(candidate))
                {
                    pathToPlay = candidate;
                }
            }

            if (string.IsNullOrWhiteSpace(pathToPlay))
            {
                await _dialogService.ShowMessageAsync(
                    "Sin pista personalizada",
                    "Primero elige un archivo .mp3 o .wav para escuchar la vista previa.");
                return;
            }

            _audioPreviewService.PlayMediaFilePreview(pathToPlay, 0.85);
        }
        catch (Exception ex)
        {
            await _dialogService.ShowMessageAsync("Error al reproducir música", ex.Message, isError: true);
        }
    }

    [RelayCommand]
    private void ClearMenuMusic()
    {
        _audioPreviewService.Stop();
        _pendingMenuMusicSourcePath = null;
        _pendingMenuMusicWarning = null;
        CustomMenuMusicPath = string.Empty;
        RefreshMenuMediaStatus();
        StatusMessage = "Se restaurará la música original de TF2 al guardar.";
    }

    [RelayCommand]
    private async Task ApplyAndSaveAsync()
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        try
        {
            _audioPreviewService.Stop();
            SyncFieldsToWorkingConfig();

            if (string.IsNullOrWhiteSpace(_workingConfig.Audio.HitsoundWavPath))
            {
                _audioAssetService.DeleteProjectAudio(_project, Tf2AudioSlot.Hitsound);
            }

            if (string.IsNullOrWhiteSpace(_workingConfig.Audio.KillsoundWavPath))
            {
                _audioAssetService.DeleteProjectAudio(_project, Tf2AudioSlot.Killsound);
            }

            if (string.IsNullOrWhiteSpace(_workingConfig.Audio.ButtonHoverWavPath))
            {
                _audioAssetService.DeleteProjectAudio(_project, Tf2AudioSlot.ButtonHover);
            }

            if (string.IsNullOrWhiteSpace(_workingConfig.Audio.ButtonClickWavPath))
            {
                _audioAssetService.DeleteProjectAudio(_project, Tf2AudioSlot.ButtonClick);
            }

            _project.Extras = _workingConfig.Clone();
            _project.UpdatedAtUtc = DateTimeOffset.UtcNow;

            var saveProjectResult = await _projectRepository.SaveAsync(_project);
            if (saveProjectResult.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error al guardar proyecto", saveProjectResult.ErrorMessage!, isError: true);
                return;
            }

            var vmResult = await _transparentViewmodelService.ApplyAsync(
                _project,
                _project.Extras.Visual,
                _openHudLayoutDocument);
            if (vmResult.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error en Viewmodels", vmResult.ErrorMessage!, isError: true);
                return;
            }

            var crosshairResult = await _hudCrosshairService.ApplyAsync(
                _project,
                _project.Extras.Crosshair,
                _openHudLayoutDocument);
            if (crosshairResult.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error en Mira del HUD", crosshairResult.ErrorMessage!, isError: true);
                return;
            }

            RgbaImage? bgRgba = _pendingBackgroundImage is not null
                ? new RgbaImage(_pendingBackgroundImage.Width, _pendingBackgroundImage.Height, _pendingBackgroundImage.RgbaPixels)
                : null;
            if (_clearBackgroundRequested)
            {
                _project.Extras.MenuMedia.CustomBackgroundImagePath = null;
                bgRgba = null;
            }

            var bgResult = await _menuBackgroundService.ApplyAsync(
                _project,
                _project.Extras.MenuMedia,
                bgRgba,
                _openMainMenuScreen);
            if (bgResult.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error en fondo del menú", bgResult.ErrorMessage!, isError: true);
                return;
            }

            var videoResult = await _startupAndMusicService.ApplyStartupVideoAsync(
                _project,
                _project.Extras.MenuMedia,
                _pendingStartupVideoSourcePath);
            if (videoResult.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error en video de inicio", videoResult.ErrorMessage!, isError: true);
                return;
            }

            if (!string.IsNullOrWhiteSpace(_pendingMenuMusicSourcePath))
            {
                var musicImport = await _startupAndMusicService.ImportMenuMusicAsync(_project, _pendingMenuMusicSourcePath);
                if (musicImport.IsFailure)
                {
                    await _dialogService.ShowMessageAsync("Error en música del menú", musicImport.ErrorMessage!, isError: true);
                    return;
                }

                _project.Extras.MenuMedia.CustomMenuMusicPath = musicImport.Value!.PrimaryRelativePath;
                if (!string.IsNullOrWhiteSpace(musicImport.Value.WarningMessage))
                {
                    await _dialogService.ShowMessageAsync(
                        "Aviso de compatibilidad de música",
                        musicImport.Value.WarningMessage);
                }
            }
            else if (string.IsNullOrWhiteSpace(_project.Extras.MenuMedia.CustomMenuMusicPath))
            {
                _startupAndMusicService.DeleteMenuMusicFiles(_project);
            }

            // Persistir posibles rutas normalizadas generadas en MenuMedia (materials/console/, media/, sound/ui/)
            _project.UpdatedAtUtc = DateTimeOffset.UtcNow;
            await _projectRepository.SaveAsync(_project);

            var cfgResult = await _cfgGeneratorService.GenerateAllAsync(_project, _project.Extras);
            if (cfgResult.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error al generar CFG", cfgResult.ErrorMessage!, isError: true);
                return;
            }

            CloseRequested?.Invoke(true);
        }
        finally
        {
            _isBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        _audioPreviewService.Stop();
        CloseRequested?.Invoke(false);
    }

    private async Task ImportSoundAsync(Tf2AudioSlot slot)
    {
        var picked = _filePickerService.PickAudioFile();
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        var result = await _audioAssetService.ImportAudioAsync(
            _project,
            picked,
            slot,
            autoConvertIncompatibleWav: true);

        if (result.IsFailure)
        {
            await _dialogService.ShowMessageAsync(
                "Archivo de audio no compatible",
                result.ErrorMessage!,
                isError: true);
            return;
        }

        switch (slot)
        {
            case Tf2AudioSlot.Killsound:
                KillsoundWavPath = Tf2AudioAssetService.KillsoundRelativePath;
                KillsoundEnabled = true;
                StatusMessage = "Killsound importado y activado.";
                break;
            case Tf2AudioSlot.Hitsound:
                HitsoundWavPath = Tf2AudioAssetService.HitsoundRelativePath;
                HitsoundEnabled = true;
                StatusMessage = "Hitsound importado y activado.";
                break;
            case Tf2AudioSlot.ButtonHover:
                ButtonHoverWavPath = Tf2AudioAssetService.ButtonHoverRelativePath;
                StatusMessage = "Sonido hover global convertido y guardado en sound/ui/buttonrollover.wav.";
                break;
            case Tf2AudioSlot.ButtonClick:
                ButtonClickWavPath = Tf2AudioAssetService.ButtonClickRelativePath;
                StatusMessage = "Sonido clic global convertido y guardado en sound/ui/buttonclick.wav.";
                break;
        }

        RefreshAudioStatus();
    }

    private async Task LoadDefaultTf2AudioAvailabilityAsync()
    {
        if (_tf2InstallationService is null)
        {
            return;
        }

        try
        {
            var tfInfo = await _tf2InstallationService.DetectAsync();
            if (!tfInfo.IsValid || string.IsNullOrWhiteSpace(tfInfo.TfDirectory))
            {
                return;
            }

            _detectedTfDirectory = tfInfo.TfDirectory;
            var loadedDefaults = await Task.Run(() =>
            {
                var extracted = new Dictionary<Tf2AudioSlot, byte[]>();
                foreach (var slot in new[]
                         {
                             Tf2AudioSlot.Hitsound,
                             Tf2AudioSlot.Killsound,
                             Tf2AudioSlot.ButtonHover,
                             Tf2AudioSlot.ButtonClick
                         })
                {
                    var relativePath = Tf2AudioAssetService.GetRelativePath(slot);
                    var relOs = relativePath.Replace('/', Path.DirectorySeparatorChar);
                    var loosePath = Path.Combine(tfInfo.TfDirectory, relOs);
                    byte[]? bytes = File.Exists(loosePath)
                        ? File.ReadAllBytes(loosePath)
                        : null;

                    if (bytes is null)
                    {
                        var soundVpkPath = Path.Combine(tfInfo.TfDirectory, Tf2AudioAssetService.SoundMiscVpkFileName);
                        if (File.Exists(soundVpkPath))
                        {
                            bytes = VpkDirectoryReader.ReadEntryBytes(soundVpkPath, relativePath);
                        }
                    }

                    if (bytes is { Length: > 44 })
                    {
                        extracted[slot] = bytes;
                    }
                }

                return extracted;
            });

            _defaultVpkAudioCache.Clear();
            foreach (var (slot, bytes) in loadedDefaults)
            {
                _defaultVpkAudioCache[slot] = bytes;
            }

            NotifyPreviewAvailabilityChanged();
        }
        catch
        {
            // Ignorar fallos opcionales al inspeccionar tf2_sound_misc_dir.vpk.
        }
    }

    private void NotifyPreviewAvailabilityChanged()
    {
        OnPropertyChanged(nameof(CanPlayHitsoundPreview));
        OnPropertyChanged(nameof(HitsoundPreviewTooltip));
        OnPropertyChanged(nameof(CanPlayKillsoundPreview));
        OnPropertyChanged(nameof(KillsoundPreviewTooltip));
        OnPropertyChanged(nameof(CanPlayButtonHoverPreview));
        OnPropertyChanged(nameof(ButtonHoverPreviewTooltip));
        OnPropertyChanged(nameof(CanPlayButtonClickPreview));
        OnPropertyChanged(nameof(ButtonClickPreviewTooltip));
    }

    private static string BuildPreviewTooltip(bool hasCustom, bool canPlay, string readyTooltip) =>
        hasCustom || canPlay
            ? readyTooltip
            : "Configura la carpeta de Team Fortress 2 (para leer tf2_sound_misc_dir.vpk) o elige un archivo .wav personalizado";

    private async Task PlaySoundPreviewAsync(Tf2AudioSlot slot, double volume, int pitch)
    {
        try
        {
            byte[]? wavBytes = null;
            var hasCustom = slot switch
            {
                Tf2AudioSlot.Hitsound => HasHitsound,
                Tf2AudioSlot.Killsound => HasKillsound,
                Tf2AudioSlot.ButtonHover => HasButtonHoverSound,
                Tf2AudioSlot.ButtonClick => HasButtonClickSound,
                _ => false
            };

            if (!hasCustom && _defaultVpkAudioCache.TryGetValue(slot, out var cachedDefault))
            {
                wavBytes = cachedDefault;
            }
            else
            {
                wavBytes = await Task.Run(() => _audioAssetService.ResolveAudioBytesForPreview(
                    _project,
                    slot,
                    _detectedTfDirectory,
                    VpkDirectoryReader.ReadEntryBytes));
            }

            if (wavBytes is null || wavBytes.Length == 0)
            {
                await _dialogService.ShowMessageAsync(
                    "Vista previa no disponible",
                    "No hay ningún .wav personalizado en el proyecto ni se detectó tf2_sound_misc_dir.vpk en la carpeta de Team Fortress 2.");
                return;
            }

            _audioPreviewService.PlayWavPreview(wavBytes, volume, pitch);
        }
        catch (Exception ex)
        {
            await _dialogService.ShowMessageAsync("Error al reproducir vista previa", ex.Message, isError: true);
        }
    }

    private void RefreshAudioStatus()
    {
        (HitsoundFormatStatus, HitsoundFormatIsValid) = InspectProjectSound(
            Tf2AudioAssetService.HitsoundRelativePath,
            HitsoundWavPath);
        (KillsoundFormatStatus, KillsoundFormatIsValid) = InspectProjectSound(
            Tf2AudioAssetService.KillsoundRelativePath,
            KillsoundWavPath);
        (ButtonHoverFormatStatus, ButtonHoverFormatIsValid) = InspectProjectSound(
            Tf2AudioAssetService.ButtonHoverRelativePath,
            ButtonHoverWavPath,
            defaultLabel: "Original de TF2 (de fábrica)");
        (ButtonClickFormatStatus, ButtonClickFormatIsValid) = InspectProjectSound(
            Tf2AudioAssetService.ButtonClickRelativePath,
            ButtonClickWavPath,
            defaultLabel: "Original de TF2 (de fábrica)");
    }

    private (string Status, bool Valid) InspectProjectSound(
        string defaultRelativePath,
        string configuredPath,
        string defaultLabel = "Predeterminado")
    {
        if (string.IsNullOrWhiteSpace(_project.RootDirectory))
        {
            return (defaultLabel, true);
        }

        var targetRel = string.IsNullOrWhiteSpace(configuredPath) ? defaultRelativePath : configuredPath;
        var fullPath = Path.Combine(_project.RootDirectory, targetRel.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullPath))
        {
            return (defaultLabel, true);
        }

        var inspection = _audioAssetService.InspectFile(fullPath);
        if (inspection.IsTf2Compatible)
        {
            return ($"Personalizado · {Path.GetFileName(targetRel)} ({inspection.FormatSummary})", true);
        }

        return ($"Formato no compatible: {inspection.IssueMessage ?? inspection.FormatSummary}", false);
    }

    private void LoadFieldsFromWorkingConfig()
    {
        HitsoundEnabled = _workingConfig.Audio.HitsoundEnabled;
        HitsoundWavPath = ResolveConfiguredOrExistingProjectAudioPath(
            _workingConfig.Audio.HitsoundWavPath,
            Tf2AudioAssetService.HitsoundRelativePath);
        HitsoundVolume = _workingConfig.Audio.HitsoundVolume;
        HitsoundPitchMin = _workingConfig.Audio.HitsoundPitchMin;
        HitsoundPitchMax = _workingConfig.Audio.HitsoundPitchMax;

        KillsoundEnabled = _workingConfig.Audio.KillsoundEnabled;
        KillsoundWavPath = ResolveConfiguredOrExistingProjectAudioPath(
            _workingConfig.Audio.KillsoundWavPath,
            Tf2AudioAssetService.KillsoundRelativePath);
        KillsoundVolume = _workingConfig.Audio.KillsoundVolume;
        KillsoundPitchMin = _workingConfig.Audio.KillsoundPitchMin;
        KillsoundPitchMax = _workingConfig.Audio.KillsoundPitchMax;

        ButtonHoverWavPath = ResolveConfiguredOrExistingProjectAudioPath(
            _workingConfig.Audio.ButtonHoverWavPath,
            Tf2AudioAssetService.ButtonHoverRelativePath);
        ButtonClickWavPath = ResolveConfiguredOrExistingProjectAudioPath(
            _workingConfig.Audio.ButtonClickWavPath,
            Tf2AudioAssetService.ButtonClickRelativePath);

        TransparentViewmodelsEnabled = _workingConfig.Visual.TransparentViewmodelsEnabled;
        TransparentViewmodelOpacity = _workingConfig.Visual.TransparentViewmodelOpacity;
        ViewmodelFov = _workingConfig.Visual.ViewmodelFov;
        UseMinimalViewmodels = _workingConfig.Visual.UseMinimalViewmodels;
        DrawViewmodel = _workingConfig.Visual.DrawViewmodel;
        DesiredFov = _workingConfig.Visual.DesiredFov;
        HudMinmode = _workingConfig.Visual.HudMinmode;

        DamageNumbersEnabled = _workingConfig.Gameplay.DamageNumbersEnabled;
        DamageBatching = _workingConfig.Gameplay.DamageBatching;
        FastWeaponSwitch = _workingConfig.Gameplay.FastWeaponSwitch;
        AutoReload = _workingConfig.Gameplay.AutoReload;

        GlobalSensitivity = _workingConfig.Controls.GlobalSensitivity;
        ZoomSensitivityRatio = _workingConfig.Controls.ZoomSensitivityRatio;
        RawInput = _workingConfig.Controls.RawInput;
        MouseAcceleration = _workingConfig.Controls.MouseAcceleration;

        var crosshair = _workingConfig.Crosshair ?? new CrosshairSettings();
        UseHudCrosshair = crosshair.UseHudCrosshair;
        HideGameCrosshairWhenHudActive = crosshair.HideGameCrosshairWhenHudActive;
        CrosshairGlyph = crosshair.CrosshairGlyph;
        CrosshairFontName = crosshair.FontName;
        CrosshairSize = crosshair.Size;
        CrosshairColorRgba = crosshair.ColorRgba;
        CrosshairOpacityPercent = crosshair.OpacityPercent;
        GameCrosshairScale = crosshair.GameCrosshairScale;
        GameCrosshairFile = crosshair.GameCrosshairFile;
        GameCrosshairColor = crosshair.GameCrosshairColor;

        var menuMedia = _workingConfig.MenuMedia ?? new MenuMediaSettings();
        CustomBackgroundPath = menuMedia.CustomBackgroundImagePath ?? string.Empty;
        OverrideSeasonalBackgrounds = menuMedia.OverrideSeasonalBackgrounds;
        SkipStartupVideo = menuMedia.SkipStartupVideo;
        CustomStartupVideoPath = menuMedia.CustomStartupVideoPath ?? string.Empty;
        CustomMenuMusicPath = menuMedia.CustomMenuMusicPath ?? string.Empty;
        LoadExistingBackgroundPreview();

        ClassItems.Clear();
        foreach (var classKey in ClassConfigSettings.AllTf2Classes)
        {
            var model = _workingConfig.Controls.Classes[classKey];
            var displayName = ClassDisplayNames.TryGetValue(classKey, out var name) ? name : classKey;
            var itemVm = new ClassOverrideItemViewModel(
                classKey,
                displayName,
                model,
                () => GlobalSensitivity,
                () => ZoomSensitivityRatio,
                () => ViewmodelFov,
                () => DrawViewmodel,
                RefreshCfgPreview);
            ClassItems.Add(itemVm);
        }
    }

    private void SyncFieldsToWorkingConfig()
    {
        _workingConfig.Audio.HitsoundEnabled = HitsoundEnabled;
        _workingConfig.Audio.HitsoundWavPath = string.IsNullOrWhiteSpace(HitsoundWavPath) ? null : HitsoundWavPath.Trim();
        _workingConfig.Audio.HitsoundVolume = Math.Clamp(HitsoundVolume, 0.0, 1.0);
        _workingConfig.Audio.HitsoundPitchMin = Math.Clamp(HitsoundPitchMin, 1, 255);
        _workingConfig.Audio.HitsoundPitchMax = Math.Clamp(HitsoundPitchMax, 1, 255);

        _workingConfig.Audio.KillsoundEnabled = KillsoundEnabled;
        _workingConfig.Audio.KillsoundWavPath = string.IsNullOrWhiteSpace(KillsoundWavPath) ? null : KillsoundWavPath.Trim();
        _workingConfig.Audio.KillsoundVolume = Math.Clamp(KillsoundVolume, 0.0, 1.0);
        _workingConfig.Audio.KillsoundPitchMin = Math.Clamp(KillsoundPitchMin, 1, 255);
        _workingConfig.Audio.KillsoundPitchMax = Math.Clamp(KillsoundPitchMax, 1, 255);

        _workingConfig.Audio.ButtonHoverWavPath = string.IsNullOrWhiteSpace(ButtonHoverWavPath) ? null : ButtonHoverWavPath.Trim();
        _workingConfig.Audio.ButtonClickWavPath = string.IsNullOrWhiteSpace(ButtonClickWavPath) ? null : ButtonClickWavPath.Trim();

        _workingConfig.Visual.TransparentViewmodelsEnabled = TransparentViewmodelsEnabled;
        _workingConfig.Visual.TransparentViewmodelOpacity = Math.Clamp(TransparentViewmodelOpacity, 0.30, 0.90);
        _workingConfig.Visual.ViewmodelFov = Math.Clamp(ViewmodelFov, 54, 180);
        _workingConfig.Visual.UseMinimalViewmodels = UseMinimalViewmodels;
        _workingConfig.Visual.DrawViewmodel = DrawViewmodel;
        _workingConfig.Visual.DesiredFov = Math.Clamp(DesiredFov, 75, 90);
        _workingConfig.Visual.HudMinmode = HudMinmode;

        _workingConfig.Gameplay.DamageNumbersEnabled = DamageNumbersEnabled;
        _workingConfig.Gameplay.DamageBatching = DamageBatching;
        _workingConfig.Gameplay.FastWeaponSwitch = FastWeaponSwitch;
        _workingConfig.Gameplay.AutoReload = AutoReload;

        _workingConfig.Controls.GlobalSensitivity = Math.Clamp(GlobalSensitivity, 0.1, 20.0);
        _workingConfig.Controls.ZoomSensitivityRatio = Math.Clamp(ZoomSensitivityRatio, 0.1, 5.0);
        _workingConfig.Controls.RawInput = RawInput;
        _workingConfig.Controls.MouseAcceleration = Math.Clamp(MouseAcceleration, 0, 4);

        foreach (var item in ClassItems)
        {
            item.WriteBackToModel();
        }

        _workingConfig.Crosshair = new CrosshairSettings
        {
            UseHudCrosshair = UseHudCrosshair,
            HideGameCrosshairWhenHudActive = HideGameCrosshairWhenHudActive,
            CrosshairGlyph = string.IsNullOrEmpty(CrosshairGlyph) ? "+" : CrosshairGlyph,
            FontName = string.IsNullOrWhiteSpace(CrosshairFontName) ? "HudFontMediumBold" : CrosshairFontName.Trim(),
            Size = Math.Clamp(CrosshairSize, 10, 128),
            ColorRgba = string.IsNullOrWhiteSpace(CrosshairColorRgba) ? "0 255 128 255" : CrosshairColorRgba.Trim(),
            OpacityPercent = Math.Clamp(CrosshairOpacityPercent, 10, 100),
            GameCrosshairScale = Math.Clamp(GameCrosshairScale, 8.0, 96.0),
            GameCrosshairFile = GameCrosshairFile?.Trim() ?? string.Empty,
            GameCrosshairColor = string.IsNullOrWhiteSpace(GameCrosshairColor) ? "0 255 0 255" : GameCrosshairColor.Trim()
        };

        _workingConfig.MenuMedia = new MenuMediaSettings
        {
            CustomBackgroundImagePath = _clearBackgroundRequested || string.IsNullOrWhiteSpace(CustomBackgroundPath)
                ? null
                : CustomBackgroundPath.Trim(),
            OverrideSeasonalBackgrounds = OverrideSeasonalBackgrounds,
            SkipStartupVideo = SkipStartupVideo,
            CustomStartupVideoPath = SkipStartupVideo || string.IsNullOrWhiteSpace(CustomStartupVideoPath)
                ? null
                : CustomStartupVideoPath.Trim(),
            CustomMenuMusicPath = string.IsNullOrWhiteSpace(CustomMenuMusicPath)
                ? null
                : CustomMenuMusicPath.Trim()
        };
    }

    private string ResolveConfiguredOrExistingProjectAudioPath(string? configuredPath, string defaultRelativePath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            return configuredPath;
        }

        if (!string.IsNullOrWhiteSpace(_project.RootDirectory))
        {
            var fullPath = Path.Combine(_project.RootDirectory, defaultRelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(fullPath))
            {
                return defaultRelativePath;
            }
        }

        return string.Empty;
    }

    private void LoadExistingBackgroundPreview()
    {
        var existingRgba = _menuBackgroundService.TryLoadCurrentBackgroundPreview(_project);
        if (existingRgba is not null)
        {
            BackgroundPreviewImageSource = CreateFrozenPreviewBitmap(existingRgba.Width, existingRgba.Height, existingRgba.Pixels);
            if (string.IsNullOrWhiteSpace(CustomBackgroundPath))
            {
                CustomBackgroundPath = MenuBackgroundService.DefaultSavedBackgroundRelativePath;
            }
        }
    }

    private void RefreshMenuMediaStatus()
    {
        if (_pendingBackgroundImage is not null)
        {
            BackgroundStatusText = $"Imagen lista ({_pendingBackgroundImage.Width}×{_pendingBackgroundImage.Height} px) — pendiente de guardar.";
        }
        else if (!string.IsNullOrWhiteSpace(CustomBackgroundPath) && _menuBackgroundService.HasCustomBackgroundFiles(_project))
        {
            BackgroundStatusText = "Activo en materials/console/ (6 pares estándar + widescreen).";
        }
        else
        {
            BackgroundStatusText = "Fondo clásico de TF2 (sin archivos personalizados).";
        }

        if (SkipStartupVideo)
        {
            StartupVideoStatusText = "Se escribirá media/startupvids.txt vacío para abrir el juego sin intro.";
        }
        else if (!string.IsNullOrWhiteSpace(_pendingStartupVideoSourcePath))
        {
            StartupVideoStatusText = $"Video propio listo para copiar: {Path.GetFileName(_pendingStartupVideoSourcePath)}";
        }
        else if (!string.IsNullOrWhiteSpace(CustomStartupVideoPath))
        {
            StartupVideoStatusText = $"Video personalizado activo: {CustomStartupVideoPath}";
        }
        else
        {
            StartupVideoStatusText = "Intro original de Valve activada.";
        }

        if (!string.IsNullOrWhiteSpace(_pendingMenuMusicSourcePath))
        {
            MenuMusicStatusText = _pendingMenuMusicWarning is not null
                ? _pendingMenuMusicWarning
                : $"Pista lista para replicar en {StartupAndMusicService.AllMenuMusicBasePaths.Count} slots: {Path.GetFileName(_pendingMenuMusicSourcePath)}";
        }
        else if (!string.IsNullOrWhiteSpace(CustomMenuMusicPath))
        {
            var warning = GetSavedMenuMp3Warning();
            MenuMusicStatusText = warning is not null
                ? $"⚠ {warning}"
                : $"Pista activa replicada en {StartupAndMusicService.AllMenuMusicBasePaths.Count} slots ({CustomMenuMusicPath})";
        }
        else
        {
            MenuMusicStatusText = "Música original de TF2.";
        }
    }

    private string? GetSavedMenuMp3Warning()
    {
        if (string.IsNullOrWhiteSpace(_project.RootDirectory) ||
            !CustomMenuMusicPath.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var full = Path.Combine(_project.RootDirectory, CustomMenuMusicPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(full))
        {
            return null;
        }

        var inspection = StartupAndMusicService.InspectMp3File(full);
        return inspection.IsValidMp3 && inspection.SampleRate > 0 && !inspection.IsTf2Compatible
            ? inspection.WarningMessage
            : null;
    }

    private static BitmapSource CreateFrozenPreviewBitmap(int width, int height, byte[] rgbaPixels)
    {
        var bgra = new byte[rgbaPixels.Length];
        for (var i = 0; i < rgbaPixels.Length; i += 4)
        {
            bgra[i] = rgbaPixels[i + 2];
            bgra[i + 1] = rgbaPixels[i + 1];
            bgra[i + 2] = rgbaPixels[i];
            bgra[i + 3] = rgbaPixels[i + 3];
        }

        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, bgra, width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private void RefreshCrosshairSwatches()
    {
        var hudColor = HudColor.TryParseRgba(CrosshairColorRgba, out var c1) ? c1 : new HudColor(0, 255, 128, 255);
        var b1 = new SolidColorBrush(Color.FromArgb(hudColor.A, hudColor.R, hudColor.G, hudColor.B));
        b1.Freeze();
        CrosshairSwatchBrush = b1;

        var gameColor = HudColor.TryParseRgba(GameCrosshairColor, out var c2) ? c2 : new HudColor(0, 255, 0, 255);
        var b2 = new SolidColorBrush(Color.FromArgb(gameColor.A, gameColor.R, gameColor.G, gameColor.B));
        b2.Freeze();
        GameCrosshairSwatchBrush = b2;
    }

    private void RefreshCfgPreview()
    {
        if (ClassItems.Count == 0)
        {
            return;
        }

        SyncFieldsToWorkingConfig();
        _generatedPreviewFiles = _cfgGeneratorService.BuildPreviewFiles(_workingConfig);

        if (CfgFileNames.Count == 0)
        {
            foreach (var key in _generatedPreviewFiles.Keys)
            {
                CfgFileNames.Add(key);
            }

            if (!CfgFileNames.Contains(SelectedCfgFileName) && CfgFileNames.Count > 0)
            {
                SelectedCfgFileName = CfgFileNames[0];
            }
        }

        UpdateSelectedCfgContent();
    }

    private void UpdateSelectedCfgContent()
    {
        if (_generatedPreviewFiles.TryGetValue(SelectedCfgFileName, out var text))
        {
            SelectedCfgPreviewContent = text;
        }
        else if (_generatedPreviewFiles.Count > 0)
        {
            var first = _generatedPreviewFiles.First();
            SelectedCfgFileName = first.Key;
            SelectedCfgPreviewContent = first.Value;
        }
    }
}

public sealed partial class ClassOverrideItemViewModel : ObservableObject
{
    private readonly ClassOverrideSettings _model;
    private readonly Func<double> _globalSensitivity;
    private readonly Func<double> _globalZoom;
    private readonly Func<int> _globalViewmodelFov;
    private readonly Func<bool> _globalDrawViewmodel;
    private readonly Action _onChanged;

    [ObservableProperty]
    private bool _overrideSensitivity;

    [ObservableProperty]
    private double _sensitivity;

    [ObservableProperty]
    private bool _overrideZoomSensitivityRatio;

    [ObservableProperty]
    private double _zoomSensitivityRatio;

    [ObservableProperty]
    private bool _overrideViewmodelFov;

    [ObservableProperty]
    private int _viewmodelFov;

    [ObservableProperty]
    private bool _overrideDrawViewmodel;

    [ObservableProperty]
    private bool _drawViewmodel;

    [ObservableProperty]
    private bool _overrideAutoHeal;

    [ObservableProperty]
    private bool _autoHeal;

    [ObservableProperty]
    private bool _overrideAutoReload;

    [ObservableProperty]
    private bool _autoReload;

    public ClassOverrideItemViewModel(
        string classKey,
        string displayName,
        ClassOverrideSettings model,
        Func<double> globalSensitivity,
        Func<double> globalZoom,
        Func<int> globalViewmodelFov,
        Func<bool> globalDrawViewmodel,
        Action onChanged)
    {
        ClassKey = classKey;
        DisplayName = displayName;
        _model = model;
        _globalSensitivity = globalSensitivity;
        _globalZoom = globalZoom;
        _globalViewmodelFov = globalViewmodelFov;
        _globalDrawViewmodel = globalDrawViewmodel;
        _onChanged = onChanged;

        _overrideSensitivity = model.OverrideSensitivity;
        _sensitivity = model.Sensitivity;
        _overrideZoomSensitivityRatio = model.OverrideZoomSensitivityRatio;
        _zoomSensitivityRatio = model.ZoomSensitivityRatio;
        _overrideViewmodelFov = model.OverrideViewmodelFov;
        _viewmodelFov = model.ViewmodelFov;
        _overrideDrawViewmodel = model.OverrideDrawViewmodel;
        _drawViewmodel = model.DrawViewmodel;
        _overrideAutoHeal = model.AutoHeal.HasValue;
        _autoHeal = model.AutoHeal ?? true;
        _overrideAutoReload = model.AutoReload.HasValue;
        _autoReload = model.AutoReload ?? true;
    }

    public string ClassKey { get; }
    public string DisplayName { get; }
    public bool IsMedic => string.Equals(ClassKey, "medic", StringComparison.OrdinalIgnoreCase);
    public bool IsSniper => string.Equals(ClassKey, "sniper", StringComparison.OrdinalIgnoreCase);

    partial void OnOverrideSensitivityChanged(bool value) => _onChanged();
    partial void OnSensitivityChanged(double value) => _onChanged();
    partial void OnOverrideZoomSensitivityRatioChanged(bool value) => _onChanged();
    partial void OnZoomSensitivityRatioChanged(double value) => _onChanged();
    partial void OnOverrideViewmodelFovChanged(bool value) => _onChanged();
    public int ViewmodelFovSliderValue
    {
        get => Math.Clamp(ViewmodelFov, 54, 150);
        set
        {
            var clamped = Math.Clamp(value, 54, 150);
            if (ViewmodelFov != clamped)
            {
                ViewmodelFov = clamped;
            }
        }
    }

    partial void OnViewmodelFovChanged(int value)
    {
        OnPropertyChanged(nameof(ViewmodelFovSliderValue));
        _onChanged();
    }
    partial void OnOverrideDrawViewmodelChanged(bool value) => _onChanged();
    partial void OnDrawViewmodelChanged(bool value) => _onChanged();
    partial void OnOverrideAutoHealChanged(bool value) => _onChanged();
    partial void OnAutoHealChanged(bool value) => _onChanged();
    partial void OnOverrideAutoReloadChanged(bool value) => _onChanged();
    partial void OnAutoReloadChanged(bool value) => _onChanged();

    [RelayCommand]
    private void ResetToGlobal()
    {
        OverrideSensitivity = false;
        Sensitivity = _globalSensitivity();
        OverrideZoomSensitivityRatio = false;
        ZoomSensitivityRatio = _globalZoom();
        OverrideViewmodelFov = false;
        ViewmodelFov = _globalViewmodelFov();
        OverrideDrawViewmodel = false;
        DrawViewmodel = _globalDrawViewmodel();
        OverrideAutoHeal = false;
        OverrideAutoReload = false;
        _onChanged();
    }

    public void WriteBackToModel()
    {
        _model.OverrideSensitivity = OverrideSensitivity;
        _model.Sensitivity = Math.Clamp(Sensitivity, 0.1, 20.0);
        _model.OverrideZoomSensitivityRatio = OverrideZoomSensitivityRatio;
        _model.ZoomSensitivityRatio = Math.Clamp(ZoomSensitivityRatio, 0.1, 5.0);
        _model.OverrideViewmodelFov = OverrideViewmodelFov;
        _model.ViewmodelFov = Math.Clamp(ViewmodelFov, 54, 180);
        _model.OverrideDrawViewmodel = OverrideDrawViewmodel;
        _model.DrawViewmodel = DrawViewmodel;
        _model.AutoHeal = IsMedic && OverrideAutoHeal ? AutoHeal : null;
        _model.AutoReload = OverrideAutoReload ? AutoReload : null;
    }
}

