using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TF2Studio.Application.Interfaces;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.App.ViewModels;

/// <summary>
/// ViewModel de la ventana Proyecto (Sonidos, Viewmodels/Visual, Sensibilidad por clase y Resumen CFG).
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
    private readonly Tf2CfgGeneratorService _cfgGeneratorService;
    private readonly IAudioPreviewService _audioPreviewService;
    private readonly IFilePickerService _filePickerService;
    private readonly IDialogService _dialogService;
    private readonly VdfDocument? _openHudLayoutDocument;

    private readonly ProjectExtrasConfig _workingConfig;
    private IReadOnlyDictionary<string, string> _generatedPreviewFiles = new Dictionary<string, string>();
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

    // --- Pestaña 4: Resumen CFG ---
    [ObservableProperty]
    private string _selectedCfgFileName = "cfg/tf2studio_base.cfg";

    [ObservableProperty]
    private string _selectedCfgPreviewContent = string.Empty;

    public ProjectExtrasViewModel(
        StudioProject project,
        IProjectRepository projectRepository,
        Tf2AudioAssetService audioAssetService,
        TransparentViewmodelService transparentViewmodelService,
        Tf2CfgGeneratorService cfgGeneratorService,
        IAudioPreviewService audioPreviewService,
        IFilePickerService filePickerService,
        IDialogService dialogService,
        VdfDocument? openHudLayoutDocument = null,
        int initialTabIndex = 0)
    {
        _project = project;
        _projectRepository = projectRepository;
        _audioAssetService = audioAssetService;
        _transparentViewmodelService = transparentViewmodelService;
        _cfgGeneratorService = cfgGeneratorService;
        _audioPreviewService = audioPreviewService;
        _filePickerService = filePickerService;
        _dialogService = dialogService;
        _openHudLayoutDocument = openHudLayoutDocument;

        _workingConfig = (project.Extras ?? new ProjectExtrasConfig()).Clone();
        _workingConfig.Controls.EnsureAllClassesPresent();
        _selectedTabIndex = Math.Clamp(initialTabIndex, 0, 3);

        LoadFieldsFromWorkingConfig();
        RefreshAudioStatus();
        RefreshCfgPreview();
    }

    public event Action<bool>? CloseRequested;

    public string WindowTitle => $"Proyecto — {_project.Name}";
    public string HitsoundDisplayName => string.IsNullOrWhiteSpace(HitsoundWavPath) ? "Predeterminado" : Path.GetFileName(HitsoundWavPath);
    public string KillsoundDisplayName => string.IsNullOrWhiteSpace(KillsoundWavPath) ? "Predeterminado" : Path.GetFileName(KillsoundWavPath);
    public ObservableCollection<ClassOverrideItemViewModel> ClassItems { get; } = [];
    public ObservableCollection<string> CfgFileNames { get; } = [];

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

    [RelayCommand]
    private async Task BrowseHitsoundAsync() => await ImportSoundAsync(isKillsound: false);

    [RelayCommand]
    private async Task BrowseKillsoundAsync() => await ImportSoundAsync(isKillsound: true);

    [RelayCommand]
    private void ClearHitsound()
    {
        DeleteProjectAudioIfExists(Tf2AudioAssetService.HitsoundRelativePath);
        HitsoundWavPath = string.Empty;
        RefreshAudioStatus();
        StatusMessage = "Hitsound personalizado quitado.";
    }

    [RelayCommand]
    private void ClearKillsound()
    {
        DeleteProjectAudioIfExists(Tf2AudioAssetService.KillsoundRelativePath);
        KillsoundWavPath = string.Empty;
        RefreshAudioStatus();
        StatusMessage = "Killsound personalizado quitado.";
    }

    [RelayCommand]
    private async Task PlayHitsoundPreviewAsync()
    {
        var pitch = (HitsoundPitchMin + HitsoundPitchMax) / 2;
        await PlaySoundPreviewAsync(Tf2AudioAssetService.HitsoundRelativePath, HitsoundVolume, pitch, defaultFreqHz: 587.33);
    }

    [RelayCommand]
    private async Task PlayKillsoundPreviewAsync()
    {
        var pitch = (KillsoundPitchMin + KillsoundPitchMax) / 2;
        await PlaySoundPreviewAsync(Tf2AudioAssetService.KillsoundRelativePath, KillsoundVolume, pitch, defaultFreqHz: 880.0);
    }

    [RelayCommand]
    private void StopPreview() => _audioPreviewService.Stop();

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

    private async Task ImportSoundAsync(bool isKillsound)
    {
        var picked = _filePickerService.PickAudioFile();
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        var result = await _audioAssetService.ImportAudioAsync(
            _project,
            picked,
            isKillsound,
            autoConvertIncompatibleWav: true);

        if (result.IsFailure)
        {
            await _dialogService.ShowMessageAsync(
                "Archivo de audio no compatible",
                result.ErrorMessage!,
                isError: true);
            return;
        }

        if (isKillsound)
        {
            KillsoundWavPath = Tf2AudioAssetService.KillsoundRelativePath;
            KillsoundEnabled = true;
            StatusMessage = "Killsound importado y activado.";
        }
        else
        {
            HitsoundWavPath = Tf2AudioAssetService.HitsoundRelativePath;
            HitsoundEnabled = true;
            StatusMessage = "Hitsound importado y activado.";
        }

        RefreshAudioStatus();
    }

    private async Task PlaySoundPreviewAsync(string relativePath, double volume, int pitch, double defaultFreqHz)
    {
        try
        {
            var fullPath = Path.Combine(_project.RootDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
            byte[] wavBytes;
            if (File.Exists(fullPath))
            {
                wavBytes = await File.ReadAllBytesAsync(fullPath);
            }
            else
            {
                wavBytes = CreateDefaultDingWav(defaultFreqHz);
            }

            _audioPreviewService.PlayWavPreview(wavBytes, volume, pitch);
        }
        catch (Exception ex)
        {
            await _dialogService.ShowMessageAsync("Error al reproducir vista previa", ex.Message, isError: true);
        }
    }

    private static byte[] CreateDefaultDingWav(double freqHz)
    {
        const int sampleRate = 44100;
        const int sampleCount = sampleRate / 4; // 250 ms
        var samples = new short[sampleCount];
        for (var i = 0; i < sampleCount; i++)
        {
            var t = (double)i / sampleRate;
            var envelope = Math.Exp(-8.0 * t);
            var wave = Math.Sin(2.0 * Math.PI * freqHz * t);
            samples[i] = (short)(wave * envelope * 20000.0);
        }

        return Tf2AudioAssetService.BuildPcm16WavBytes(samples, channels: 1, sampleRate);
    }

    private void DeleteProjectAudioIfExists(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(_project.RootDirectory))
        {
            return;
        }

        var fullPath = Path.Combine(_project.RootDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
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
    }

    private (string Status, bool Valid) InspectProjectSound(string defaultRelativePath, string configuredPath)
    {
        if (string.IsNullOrWhiteSpace(_project.RootDirectory))
        {
            return ("Predeterminado", true);
        }

        var targetRel = string.IsNullOrWhiteSpace(configuredPath) ? defaultRelativePath : configuredPath;
        var fullPath = Path.Combine(_project.RootDirectory, targetRel.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullPath))
        {
            return ("Predeterminado", true);
        }

        var inspection = _audioAssetService.InspectFile(fullPath);
        if (inspection.IsTf2Compatible)
        {
            return ($"Personalizado · {Path.GetFileName(targetRel)}", true);
        }

        return ($"Formato no compatible: {inspection.IssueMessage ?? inspection.FormatSummary}", false);
    }

    private void LoadFieldsFromWorkingConfig()
    {
        HitsoundEnabled = _workingConfig.Audio.HitsoundEnabled;
        HitsoundWavPath = _workingConfig.Audio.HitsoundWavPath ?? string.Empty;
        HitsoundVolume = _workingConfig.Audio.HitsoundVolume;
        HitsoundPitchMin = _workingConfig.Audio.HitsoundPitchMin;
        HitsoundPitchMax = _workingConfig.Audio.HitsoundPitchMax;

        KillsoundEnabled = _workingConfig.Audio.KillsoundEnabled;
        KillsoundWavPath = _workingConfig.Audio.KillsoundWavPath ?? string.Empty;
        KillsoundVolume = _workingConfig.Audio.KillsoundVolume;
        KillsoundPitchMin = _workingConfig.Audio.KillsoundPitchMin;
        KillsoundPitchMax = _workingConfig.Audio.KillsoundPitchMax;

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

