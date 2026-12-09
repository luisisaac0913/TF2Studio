using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TF2Studio.Application.Interfaces;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Services;

namespace TF2Studio.App.ViewModels;

/// <summary>
/// ViewModel para Exportar a carpeta e Instalar / Desinstalar de forma segura en tf/custom/.
/// </summary>
public sealed partial class ExportHudViewModel : ObservableObject
{
    private readonly StudioProject _project;
    private readonly IHudScreenService _hudScreenService;
    private readonly ITf2InstallationService _tf2InstallationService;
    private readonly IFolderPickerService _folderPickerService;
    private readonly IFilePickerService _filePickerService;
    private readonly IDialogService _dialogService;

    [ObservableProperty]
    private string _validationStatusText = "Validando proyecto HUD...";

    [ObservableProperty]
    private bool _isHudValidForExport;

    [ObservableProperty]
    private string _gifWarningText = string.Empty;

    [ObservableProperty]
    private string _customDirectoryText = string.Empty;

    [ObservableProperty]
    private string _tf2DetectionSourceText = string.Empty;

    [ObservableProperty]
    private string _conflictingHudsWarningText = string.Empty;

    [ObservableProperty]
    private string _operationStatusText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallToCustomCommand))]
    [NotifyCanExecuteChangedFor(nameof(UninstallFromCustomCommand))]
    private bool _isInstalledInCustom;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportToFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportToZipCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallToCustomCommand))]
    [NotifyCanExecuteChangedFor(nameof(UninstallFromCustomCommand))]
    [NotifyCanExecuteChangedFor(nameof(BrowseTf2FolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(DetectTf2FolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(CloseCommand))]
    [NotifyPropertyChangedFor(nameof(CanChangeExportOptions))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportToFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportToZipCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallToCustomCommand))]
    [NotifyCanExecuteChangedFor(nameof(UninstallFromCustomCommand))]
    [NotifyCanExecuteChangedFor(nameof(BrowseTf2FolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(DetectTf2FolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(CloseCommand))]
    [NotifyPropertyChangedFor(nameof(CanChangeExportOptions))]
    private bool _isExporting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DifferentialSummaryText))]
    private bool _useDifferentialExport = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DifferentialSummaryText))]
    private int _differentialTotalFiles;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DifferentialSummaryText))]
    private int _differentialIncludedFiles;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DifferentialSummaryText))]
    private int _differentialSkippedFiles;

    [ObservableProperty]
    private int _exportProgressPercentage;

    [ObservableProperty]
    private string _exportProgressStage = string.Empty;

    public ExportHudViewModel(
        StudioProject project,
        IHudScreenService hudScreenService,
        ITf2InstallationService tf2InstallationService,
        IFolderPickerService folderPickerService,
        IFilePickerService filePickerService,
        IDialogService dialogService)
    {
        _project = project;
        _hudScreenService = hudScreenService;
        _tf2InstallationService = tf2InstallationService;
        _folderPickerService = folderPickerService;
        _filePickerService = filePickerService;
        _dialogService = dialogService;

        _ = InitializeAsync();
    }

    public event Action<bool>? CloseRequested;

    public string ProjectName => _project.Name;
    public bool CanChangeExportOptions => !IsBusy && !IsExporting;
    public string DifferentialSummaryText
    {
        get
        {
            if (DifferentialTotalFiles <= 0)
            {
                return "Analizando archivos del proyecto respecto a DefaultTF2...";
            }

            return UseDifferentialExport
                ? $"{DifferentialIncludedFiles} archivos modificados/propios · {DifferentialSkippedFiles} sin cambios omitidos"
                : $"{DifferentialTotalFiles} archivos completos · {DifferentialSkippedFiles} sin cambios disponibles para omitir";
        }
    }
    public string InstallTargetPreview => string.IsNullOrWhiteSpace(CustomDirectoryText)
        ? $"tf/custom/{_project.Name}/"
        : Path.Combine(CustomDirectoryText, _project.Name);

    partial void OnCustomDirectoryTextChanged(string value)
    {
        OnPropertyChanged(nameof(InstallTargetPreview));
        RefreshCustomFolderInspection();
    }

    private bool CanModifyDirectory() => !IsBusy && !IsExporting;

    [RelayCommand(CanExecute = nameof(CanModifyDirectory))]
    private async Task BrowseTf2FolderAsync()
    {
        var picked = _folderPickerService.PickFolder(
            string.IsNullOrWhiteSpace(CustomDirectoryText) ? null : CustomDirectoryText,
            "Seleccionar carpeta 'tf' o 'tf/custom' de Team Fortress 2");

        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        var saveResult = await _tf2InstallationService.SaveManualDirectoryAsync(picked);
        if (saveResult.IsFailure)
        {
            await _dialogService.ShowMessageAsync("Carpeta de TF2 no válida", saveResult.ErrorMessage!, isError: true);
            return;
        }

        CustomDirectoryText = saveResult.Value!.CustomDirectory;
        Tf2DetectionSourceText = saveResult.Value.DetectionSource;
        OperationStatusText = "Ruta de Team Fortress 2 guardada en preferencias.";
    }

    [RelayCommand(CanExecute = nameof(CanModifyDirectory))]
    private async Task DetectTf2FolderAsync()
    {
        var info = await _tf2InstallationService.DetectAsync();
        if (info.IsValid)
        {
            CustomDirectoryText = info.CustomDirectory;
            Tf2DetectionSourceText = info.DetectionSource;
            OperationStatusText = $"Carpeta detectada: {info.CustomDirectory}";
        }
        else
        {
            Tf2DetectionSourceText = "No detectado automáticamente. Usa Examinar... para elegir 'tf' o 'tf/custom'.";
        }
    }

    private bool CanExport() => !IsBusy && !IsExporting && IsHudValidForExport;

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportToFolderAsync()
    {
        var targetDir = _folderPickerService.PickFolder(title: "Seleccionar carpeta destino para exportar el HUD");
        if (string.IsNullOrWhiteSpace(targetDir))
        {
            return;
        }

        IsBusy = true;
        IsExporting = true;
        ExportProgressPercentage = 0;
        ExportProgressStage = "Validando proyecto HUD...";
        try
        {
            var result = await _hudScreenService.ExportHudAsync(
                _project,
                targetDir,
                progress: CreateProgressReporter(),
                differentialOnly: UseDifferentialExport);
            IsExporting = false;
            if (result.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error al exportar", result.ErrorMessage!, isError: true);
                return;
            }

            var message = $"HUD exportado en:\n{result.Value!.OutputDirectory}\n\nArchivos copiados: {result.Value.FilesExported}";
            if (UseDifferentialExport)
            {
                message += $"\nSin cambios omitidos: {result.Value.SkippedUnchangedCount}";
            }

            if (result.Value.Warnings.Count > 0)
            {
                message += "\n\nAdvertencias:\n" + string.Join("\n", result.Value.Warnings);
            }

            OperationStatusText = UseDifferentialExport
                ? $"Exportado a {result.Value.OutputDirectory} ({result.Value.FilesExported} archivos · {result.Value.SkippedUnchangedCount} omitidos)."
                : $"Exportado a {result.Value.OutputDirectory} ({result.Value.FilesExported} archivos).";
            await _dialogService.ShowMessageAsync("Exportación completada", message);
        }
        finally
        {
            IsExporting = false;
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportToZipAsync()
    {
        var targetZip = _filePickerService.PickSaveZipFile(
            $"{_project.Name}.zip",
            title: "Exportar HUD como archivo .zip compartible");
        if (string.IsNullOrWhiteSpace(targetZip))
        {
            return;
        }

        IsBusy = true;
        IsExporting = true;
        ExportProgressPercentage = 0;
        ExportProgressStage = "Validando proyecto HUD...";
        try
        {
            var result = await _hudScreenService.ExportHudToZipAsync(
                _project,
                targetZip,
                progress: CreateProgressReporter(),
                differentialOnly: UseDifferentialExport);
            IsExporting = false;
            if (result.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error al exportar .zip", result.ErrorMessage!, isError: true);
                return;
            }

            var message = $"Archivo .zip generado en:\n{result.Value!.OutputDirectory}\n\n" +
                          $"Carpeta raíz dentro del paquete: {_project.Name}/\n" +
                          $"Archivos empaquetados: {result.Value.FilesExported}";
            if (UseDifferentialExport)
            {
                message += $"\nSin cambios omitidos: {result.Value.SkippedUnchangedCount}";
            }

            if (result.Value.Warnings.Count > 0)
            {
                message += "\n\nAdvertencias:\n" + string.Join("\n", result.Value.Warnings);
            }

            OperationStatusText = UseDifferentialExport
                ? $"Paquete .zip creado en {result.Value.OutputDirectory} ({result.Value.FilesExported} archivos · {result.Value.SkippedUnchangedCount} omitidos)."
                : $"Paquete .zip creado en {result.Value.OutputDirectory} ({result.Value.FilesExported} archivos).";
            await _dialogService.ShowMessageAsync("Paquete .zip completado", message);
        }
        finally
        {
            IsExporting = false;
            IsBusy = false;
        }
    }

    private bool CanInstall() => !IsBusy && !IsExporting && IsHudValidForExport && !string.IsNullOrWhiteSpace(CustomDirectoryText);

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallToCustomAsync()
    {
        var conflicts = _hudScreenService.DetectConflictingCustomHuds(CustomDirectoryText, _project.Name);
        if (conflicts.Count > 0)
        {
            var conflictConfirm = await _dialogService.ConfirmActionAsync(
                "Otro HUD detectado en tf/custom/",
                $"Se encontró otro HUD instalado en tf/custom: {string.Join(", ", conflicts)}.\n\n" +
                $"Tener más de un HUD activo en tf/custom/ puede causar conflictos visuales dentro de Team Fortress 2.\n\n" +
                $"¿Deseas instalar '{_project.Name}' de todas formas?");

            if (!conflictConfirm)
            {
                return;
            }
        }

        var targetDir = Path.Combine(CustomDirectoryText, _project.Name);
        if (Directory.Exists(targetDir))
        {
            var overwriteConfirm = await _dialogService.ConfirmActionAsync(
                "Sobrescribir HUD en tf/custom/",
                $"Ya existe '{_project.Name}' en:\n{targetDir}\n\n" +
                "Se creará automáticamente una copia de seguridad en Backups/ antes de sobrescribirlo.\n\n" +
                "¿Deseas continuar?");

            if (!overwriteConfirm)
            {
                return;
            }
        }

        IsBusy = true;
        IsExporting = true;
        ExportProgressPercentage = 0;
        ExportProgressStage = "Validando proyecto HUD...";
        try
        {
            var installResult = await _hudScreenService.InstallToCustomAsync(
                _project,
                CustomDirectoryText,
                progress: CreateProgressReporter(),
                differentialOnly: UseDifferentialExport);
            IsExporting = false;
            if (installResult.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error al instalar en TF2", installResult.ErrorMessage!, isError: true);
                return;
            }

            RefreshCustomFolderInspection();
            var info = installResult.Value!;
            var extraNotes = new List<string>();

            if (File.Exists(Path.Combine(info.InstalledDirectory, "cfg", "tf2studio_autoexec.cfg")))
            {
                var conflictReport = _hudScreenService.InspectAutoexecConflicts(CustomDirectoryText, _project.Name);
                if (conflictReport.TfCfgAutoexecExists && !conflictReport.TfCfgAutoexecAlreadyExecsTf2Studio)
                {
                    var updateTfAutoexec = await _dialogService.ConfirmActionAsync(
                        "Conflicto potencial con tf/cfg/autoexec.cfg",
                        $"Se detectó un 'autoexec.cfg' previo en:\n{conflictReport.TfCfgAutoexecPath}\n\n" +
                        "Para asegurar que los comandos de TF2 Studio (viewmodels transparentes, hitsounds y sensibilidad por clase) se ejecuten al abrir TF2 sin perder tu configuración previa, ¿deseas añadir 'exec tf2studio_autoexec' protegido con marcadores (con copia .bak)?");

                    if (updateTfAutoexec)
                    {
                        var ensureResult = await _hudScreenService.EnsureTfAutoexecExecAsync(conflictReport.TfCfgAutoexecPath);
                        extraNotes.Add(ensureResult.IsSuccess
                            ? $"Se añadió 'exec tf2studio_autoexec' de forma segura en {conflictReport.TfCfgAutoexecPath}."
                            : $"No se pudo actualizar {conflictReport.TfCfgAutoexecPath}: {ensureResult.ErrorMessage}");
                    }
                }

                if (conflictReport.ConflictingCustomAutoexecMods.Count > 0)
                {
                    extraNotes.Add(
                        $"Prioridad CFG en tf/custom/: también tienen cfg/autoexec.cfg ({string.Join(", ", conflictReport.ConflictingCustomAutoexecMods)}). Si tus CVars no cargan al inicio, ejecuta 'exec tf2studio_autoexec' en tu autoexec principal.");
                }
            }

            var msg = $"HUD instalado correctamente en:\n{info.InstalledDirectory}\n\nArchivos copiados: {info.FilesCopied}";
            if (UseDifferentialExport)
            {
                msg += $"\nSin cambios omitidos: {info.SkippedUnchangedCount}";
            }

            if (!string.IsNullOrEmpty(info.BackupDirectory))
            {
                msg += $"\nCopia de seguridad previa guardada en:\n{info.BackupDirectory}";
            }

            var combinedWarnings = info.Warnings.Concat(extraNotes).ToList();
            if (combinedWarnings.Count > 0)
            {
                msg += "\n\nNotas y advertencias:\n" + string.Join("\n", combinedWarnings);
            }

            OperationStatusText = extraNotes.Count > 0
                ? $"Instalado en {info.InstalledDirectory} ({info.FilesCopied} archivos; revisa notas CFG)."
                : $"Instalado en {info.InstalledDirectory} ({info.FilesCopied} archivos).";
            await _dialogService.ShowMessageAsync("Instalación completada", msg);
        }
        finally
        {
            IsExporting = false;
            IsBusy = false;
        }
    }

    private bool CanUninstall() => !IsBusy && !IsExporting && IsInstalledInCustom && !string.IsNullOrWhiteSpace(CustomDirectoryText);

    [RelayCommand(CanExecute = nameof(CanUninstall))]
    private async Task UninstallFromCustomAsync()
    {
        var targetDir = Path.Combine(CustomDirectoryText, _project.Name);
        var confirm = await _dialogService.ConfirmActionAsync(
            "Desinstalar HUD de tf/custom/",
            $"¿Deseas eliminar '{_project.Name}' de Team Fortress 2?\n\nRuta: {targetDir}");

        if (!confirm)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _hudScreenService.UninstallFromCustomAsync(_project.Name, CustomDirectoryText);
            if (result.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error al desinstalar", result.ErrorMessage!, isError: true);
                return;
            }

            RefreshCustomFolderInspection();
            OperationStatusText = $"'{_project.Name}' fue desinstalado de tf/custom/.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanClose() => !IsExporting;

    [RelayCommand(CanExecute = nameof(CanClose))]
    private void Close() => CloseRequested?.Invoke(true);

    private IProgress<HudExportProgress> CreateProgressReporter() =>
        new Progress<HudExportProgress>(p =>
        {
            ExportProgressPercentage = p.Percentage;
            ExportProgressStage = string.IsNullOrWhiteSpace(p.Detail)
                ? p.Stage
                : $"{p.Stage} ({p.Detail})";
            OperationStatusText = $"{p.Stage} ({p.Percentage}%)";
        });

    private async Task InitializeAsync()
    {
        var validation = await _hudScreenService.ValidateHudForExportAsync(_project);
        IsHudValidForExport = validation.IsValid;
        ValidationStatusText = validation.IsValid
            ? "Validación correcta: info.vdf (ui_version \"3\") y recursos listos para exportar."
            : validation.ErrorMessage ?? "El proyecto no pasó la validación.";

        GifWarningText = validation.Warnings.Count > 0
            ? string.Join("\n", validation.Warnings)
            : string.Empty;

        var diffSummary = await Task.Run(() => _hudScreenService.InspectDifferentialExport(_project));
        DifferentialTotalFiles = diffSummary.TotalExportableFiles;
        DifferentialIncludedFiles = diffSummary.IncludedFiles;
        DifferentialSkippedFiles = diffSummary.SkippedUnchangedFiles;

        ExportToFolderCommand.NotifyCanExecuteChanged();
        ExportToZipCommand.NotifyCanExecuteChanged();
        InstallToCustomCommand.NotifyCanExecuteChanged();

        await DetectTf2FolderAsync();
        RefreshCustomFolderInspection();
    }

    private void RefreshCustomFolderInspection()
    {
        if (string.IsNullOrWhiteSpace(CustomDirectoryText) || !Directory.Exists(CustomDirectoryText))
        {
            IsInstalledInCustom = false;
            ConflictingHudsWarningText = string.Empty;
            return;
        }

        IsInstalledInCustom = Directory.Exists(Path.Combine(CustomDirectoryText, _project.Name));
        var conflicts = _hudScreenService.DetectConflictingCustomHuds(CustomDirectoryText, _project.Name);
        ConflictingHudsWarningText = conflicts.Count > 0
            ? $"Se encontró otro HUD instalado en tf/custom: {string.Join(", ", conflicts)}. Considera moverlo o respaldarlo para evitar conflictos."
            : string.Empty;

        InstallToCustomCommand.NotifyCanExecuteChanged();
        UninstallFromCustomCommand.NotifyCanExecuteChanged();
    }
}

