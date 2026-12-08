using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media.Media3D;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HelixToolkit.SharpDX;
using HelixToolkit.SharpDX.Assimp;
using HelixToolkit.SharpDX.Model.Scene;
using HelixToolkit.Wpf.SharpDX;
using Microsoft.Extensions.Logging;
using TF2Studio.Application.Interfaces;
using TF2Studio.Application.Layout;
using TF2Studio.App.Services;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.Models.Catalog;
using TF2Studio.Models.Entities;
using TF2Studio.Models.Parsing;
using TF2Studio.Models.Services;
using MeshGeometry3D = HelixToolkit.SharpDX.MeshGeometry3D;
using PerspectiveCamera = HelixToolkit.Wpf.SharpDX.PerspectiveCamera;

namespace TF2Studio.App.ViewModels;

/// <summary>
/// Pantalla 4 — Editor / Visor de Modelos 3D (Arma / Personaje) con validación TF2, .zip e incrustado en tf/custom/.
/// Libera explícitamente DefaultEffectsManager y nodos de escena al cerrar o navegar fuera.
/// </summary>
public sealed partial class ModelWorkspaceViewModel : ObservableObject, IDisposable
{
    private readonly IModelWorkspaceService _modelWorkspaceService;
    private readonly IStudioMdlCompilerService _studioMdlCompilerService;
    private readonly ITf2InstallationService _tf2InstallationService;
    private readonly IFilePickerService _filePickerService;
    private readonly IFolderPickerService _folderPickerService;
    private readonly IDialogService _dialogService;
    private readonly INavigationService _navigationService;
    private readonly ILogger<ModelWorkspaceViewModel> _logger;

    private IEffectsManager? _effectsManager;
    private IReadOnlyList<Tf2ModelCatalogItem> _allCatalogItems = [];
    private string? _detectedTfDirectory;
    private int _loadSequence;
    private bool _disposed;

    [ObservableProperty]
    private ModelCategory _activeCategory;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private Tf2ModelCatalogItem? _selectedModel;

    [ObservableProperty]
    private PerspectiveCamera _camera;

    [ObservableProperty]
    private MeshGeometry3D? _previewGeometry;

    [ObservableProperty]
    private PhongMaterial _previewMaterial = PhongMaterials.Blue;

    [ObservableProperty]
    private SceneNode? _sceneRoot;

    [ObservableProperty]
    private string _activeModelTitle = "Sin modelo seleccionado";

    [ObservableProperty]
    private string _activeModelSubtitle = string.Empty;

    [ObservableProperty]
    private string _viewerNotice = string.Empty;

    [ObservableProperty]
    private string _validationHeadline = "Aún no se ha importado ningún modelo propio.";

    [ObservableProperty]
    private ModelValidationSeverity _validationSeverity = ModelValidationSeverity.Incomplete;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CompileQcCommand))]
    private string _studioMdlPath = string.Empty;

    [ObservableProperty]
    private bool _isStudioMdlAvailable;

    [ObservableProperty]
    private string _studioMdlStatusText = "Comprobando studiomdl.exe en Team Fortress 2...";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CompileQcCommand))]
    private string _selectedQcFilePath = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CompileQcCommand))]
    private bool _isCompilingQc;

    private readonly WorkspaceResponsiveState _responsiveState = new();

    [ObservableProperty]
    private bool _isLeftPanelCollapsed;

    [ObservableProperty]
    private bool _isRightPanelCollapsed;

    [ObservableProperty]
    private double _viewportWidth = 1280.0;

    [ObservableProperty]
    private bool _isCompactHeader;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCompileConsoleLog))]
    private string _compileConsoleLog = string.Empty;

    public bool HasCompileConsoleLog => !string.IsNullOrWhiteSpace(CompileConsoleLog);

    public ModelWorkspaceViewModel(
        StudioProject project,
        IModelWorkspaceService modelWorkspaceService,
        IStudioMdlCompilerService studioMdlCompilerService,
        ITf2InstallationService tf2InstallationService,
        IFilePickerService filePickerService,
        IFolderPickerService folderPickerService,
        IDialogService dialogService,
        INavigationService navigationService,
        ILogger<ModelWorkspaceViewModel> logger)
    {
        Project = project;
        _modelWorkspaceService = modelWorkspaceService;
        _studioMdlCompilerService = studioMdlCompilerService;
        _tf2InstallationService = tf2InstallationService;
        _filePickerService = filePickerService;
        _folderPickerService = folderPickerService;
        _dialogService = dialogService;
        _navigationService = navigationService;
        _logger = logger;

        _activeCategory = project.SelectedModelCategory ?? ModelCategory.Weapon;
        _effectsManager = new DefaultEffectsManager();
        _camera = CreateDefaultCamera();

        _ = InitializeWorkspaceAsync();
    }

    public StudioProject Project { get; }
    public ObservableCollection<Tf2ModelCatalogItem> FilteredCatalogItems { get; } = [];
    public ObservableCollection<string> ValidationDetails { get; } = [];
    public ObservableCollection<string> ValidationWarnings { get; } = [];
    public ObservableCollection<string> ValidationMissing { get; } = [];

    public IEffectsManager? EffectsManager => _effectsManager;

    public string CatalogSectionTitle =>
        ActiveCategory == ModelCategory.Character ? "Lista de personajes" : "Lista de armas";

    public string WorkspaceSubtitle =>
        ActiveCategory == ModelCategory.Character
            ? "Personajes de TF2 · Visor 3D, validación Source Engine y empaquetado"
            : "Armas de TF2 · Visor 3D, validación Source Engine y empaquetado";

    public bool IsValidationReady => ValidationSeverity == ModelValidationSeverity.Ready;
    public bool IsValidationWarning => ValidationSeverity == ModelValidationSeverity.Warning;
    public bool IsValidationIncomplete => ValidationSeverity == ModelValidationSeverity.Incomplete;

    partial void OnActiveCategoryChanged(ModelCategory value)
    {
        OnPropertyChanged(nameof(CatalogSectionTitle));
        OnPropertyChanged(nameof(WorkspaceSubtitle));
    }

    partial void OnValidationSeverityChanged(ModelValidationSeverity value)
    {
        OnPropertyChanged(nameof(IsValidationReady));
        OnPropertyChanged(nameof(IsValidationWarning));
        OnPropertyChanged(nameof(IsValidationIncomplete));
    }

    partial void OnSearchQueryChanged(string value) => ApplySearchFilter();

    partial void OnSelectedModelChanged(Tf2ModelCatalogItem? value)
    {
        if (value is not null && !_disposed)
        {
            _ = LoadModelIntoViewportAsync(value);
        }
    }

    [RelayCommand]
    private void BackToHome() => _navigationService.NavigateToHome();

    [RelayCommand]
    private void ToggleLeftPanel()
    {
        IsLeftPanelCollapsed = _responsiveState.ToggleLeftPanel();
    }

    [RelayCommand]
    private void ToggleRightPanel()
    {
        IsRightPanelCollapsed = _responsiveState.ToggleRightPanel();
    }

    partial void OnViewportWidthChanged(double value)
    {
        if (_responsiveState.UpdateViewportWidth(value) || IsCompactHeader != _responsiveState.IsCompactHeader)
        {
            IsCompactHeader = _responsiveState.IsCompactHeader;
        }
    }

    [RelayCommand]
    private void ResetCamera()
    {
        Camera = CreateDefaultCamera();
        StatusMessage = "Cámara 3D restablecida.";
    }

    [RelayCommand]
    private async Task ImportModelFileAsync()
    {
        var pickedFile = _filePickerService.PickModelFile(Project.RootDirectory);
        if (string.IsNullOrWhiteSpace(pickedFile))
        {
            return;
        }

        var result = await _modelWorkspaceService.ImportModelFileAsync(Project, pickedFile, ActiveCategory);
        if (result.IsFailure)
        {
            await _dialogService.ShowMessageAsync("Error al importar modelo", result.ErrorMessage!, isError: true);
            return;
        }

        ApplyValidationResult(result.Value!.Validation);
        RefreshCatalog(preferredPath: result.Value.PrimaryRelativePath);
        StatusMessage = $"Importado ({result.Value.FilesImported} archivo(s)). {result.Value.Validation.Headline}";
        _logger.LogInformation("Modelo importado al proyecto {Project}: {Path}", Project.Name, result.Value.PrimaryRelativePath);
    }

    [RelayCommand]
    private async Task ImportModelFolderAsync()
    {
        var folder = _folderPickerService.PickFolder(
            Project.RootDirectory,
            "Seleccionar carpeta del mod (con models/ y materials/)");
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        var result = await _modelWorkspaceService.ImportModelFolderAsync(Project, folder, ActiveCategory);
        if (result.IsFailure)
        {
            await _dialogService.ShowMessageAsync("Error al importar carpeta", result.ErrorMessage!, isError: true);
            return;
        }

        ApplyValidationResult(result.Value!.Validation);
        RefreshCatalog(preferredPath: result.Value.PrimaryRelativePath);
        StatusMessage = $"Carpeta importada ({result.Value.FilesImported} archivo(s)). {result.Value.Validation.Headline}";
    }

    [RelayCommand]
    private async Task DownloadZipAsync()
    {
        var defaultFileName = $"{SanitizeFileName(Project.Name)}_model.zip";
        var destZip = _filePickerService.PickSaveZipFile(defaultFileName, Project.RootDirectory);
        if (string.IsNullOrWhiteSpace(destZip))
        {
            return;
        }

        var exportResult = await _modelWorkspaceService.ExportToZipAsync(Project, destZip);
        if (exportResult.IsFailure)
        {
            await _dialogService.ShowMessageAsync("No se pudo generar el .zip", exportResult.ErrorMessage!, isError: true);
            return;
        }

        var summary = $"Se empaquetaron {exportResult.Value!.FilesPackaged} archivo(s) en:\n{exportResult.Value.OutputZipPath}";
        if (exportResult.Value.Warnings.Count > 0)
        {
            summary += "\n\nAdvertencias:\n• " + string.Join("\n• ", exportResult.Value.Warnings);
        }

        StatusMessage = $"Paquete .zip guardado en {Path.GetFileName(exportResult.Value.OutputZipPath)}.";
        await _dialogService.ShowMessageAsync("Paquete .zip generado", summary);
    }

    [RelayCommand]
    private async Task InstallToTf2Async()
    {
        var tf2Info = await _tf2InstallationService.DetectAsync();
        if (!tf2Info.IsValid)
        {
            var pickedFolder = _folderPickerService.PickFolder(
                null,
                "Seleccionar carpeta 'tf' o 'tf/custom' de Team Fortress 2");
            if (string.IsNullOrWhiteSpace(pickedFolder))
            {
                return;
            }

            var saveTf2 = await _tf2InstallationService.SaveManualDirectoryAsync(pickedFolder);
            if (saveTf2.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Carpeta TF2 inválida", saveTf2.ErrorMessage!, isError: true);
                return;
            }

            tf2Info = saveTf2.Value!;
        }

        var installResult = await _modelWorkspaceService.InstallToTf2CustomAsync(
            Project,
            tf2Info,
            overwriteConfirmed: false);

        if (installResult.IsFailure &&
            string.Equals(installResult.ErrorCode, "Model.OverwriteConfirmationRequired", StringComparison.Ordinal))
        {
            var confirmed = await _dialogService.ConfirmActionAsync(
                "Reemplazar modelo existente en tf/custom/",
                $"{installResult.ErrorMessage}\n\n¿Deseas continuar?");
            if (!confirmed)
            {
                return;
            }

            installResult = await _modelWorkspaceService.InstallToTf2CustomAsync(
                Project,
                tf2Info,
                overwriteConfirmed: true);
        }

        if (installResult.IsFailure)
        {
            await _dialogService.ShowMessageAsync("No se pudo incrustar en TF2", installResult.ErrorMessage!, isError: true);
            return;
        }

        var info = installResult.Value!;
        var message = $"Modelo instalado en:\n{info.InstalledDirectory}\n\nArchivos copiados: {info.FilesCopied}";
        if (!string.IsNullOrWhiteSpace(info.BackupDirectory))
        {
            message += $"\nRespaldo creado en:\n{info.BackupDirectory}";
        }

        if (info.Warnings.Count > 0)
        {
            message += "\n\nNotas:\n• " + string.Join("\n• ", info.Warnings);
        }

        StatusMessage = $"Incrustado en tf/custom ({info.FilesCopied} archivo(s)).";
        await _dialogService.ShowMessageAsync("Incrustado en Team Fortress 2", message);
    }

    [RelayCommand]
    private void BrowseStudioMdl()
    {
        var initialDir = !string.IsNullOrWhiteSpace(StudioMdlPath)
            ? Path.GetDirectoryName(StudioMdlPath)
            : !string.IsNullOrWhiteSpace(_detectedTfDirectory)
                ? Directory.GetParent(_detectedTfDirectory)?.FullName
                : null;

        var picked = _filePickerService.PickStudioMdlExecutable(initialDir);
        if (string.IsNullOrWhiteSpace(picked) || !File.Exists(picked))
        {
            return;
        }

        StudioMdlPath = Path.GetFullPath(picked);
        IsStudioMdlAvailable = true;
        StudioMdlStatusText = $"StudioMDL seleccionado: {StudioMdlPath}";

        if (string.IsNullOrWhiteSpace(_detectedTfDirectory))
        {
            var resolvedGame = _studioMdlCompilerService.ResolveGameDirectory(StudioMdlPath);
            if (!string.IsNullOrWhiteSpace(resolvedGame))
            {
                _detectedTfDirectory = resolvedGame;
            }
        }
    }

    [RelayCommand]
    private void BrowseQcFile()
    {
        var initialDir = !string.IsNullOrWhiteSpace(SelectedQcFilePath)
            ? Path.GetDirectoryName(SelectedQcFilePath)
            : Project.RootDirectory;

        var picked = _filePickerService.PickQcFile(initialDir);
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        SelectedQcFilePath = Path.GetFullPath(picked);
        StatusMessage = $"Archivo .qc listo: {Path.GetFileName(SelectedQcFilePath)}";
    }

    private bool CanCompileQc() => !IsCompilingQc;

    [RelayCommand(CanExecute = nameof(CanCompileQc))]
    private async Task CompileQcAsync()
    {
        if (!IsStudioMdlAvailable || string.IsNullOrWhiteSpace(StudioMdlPath) || !File.Exists(StudioMdlPath))
        {
            await _dialogService.ShowMessageAsync(
                "studiomdl.exe no instalado",
                "No se detectó 'studiomdl.exe' (bin/studiomdl.exe o bin/x64/studiomdl.exe).\n\nSelecciona manualmente el ejecutable de Team Fortress 2 / Source SDK o configura primero tu carpeta de TF2.",
                isError: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(SelectedQcFilePath) || !File.Exists(SelectedQcFilePath))
        {
            BrowseQcFile();
            if (string.IsNullOrWhiteSpace(SelectedQcFilePath) || !File.Exists(SelectedQcFilePath))
            {
                return;
            }
        }

        var gameDirectory = !string.IsNullOrWhiteSpace(_detectedTfDirectory) && Directory.Exists(_detectedTfDirectory)
            ? _detectedTfDirectory
            : _studioMdlCompilerService.ResolveGameDirectory(StudioMdlPath);

        if (string.IsNullOrWhiteSpace(gameDirectory) || !Directory.Exists(gameDirectory))
        {
            var pickedTf = _folderPickerService.PickFolder(null, "Seleccionar carpeta 'tf' de Team Fortress 2 (-game)");
            if (string.IsNullOrWhiteSpace(pickedTf))
            {
                return;
            }

            var resolved = _studioMdlCompilerService.ResolveGameDirectory(pickedTf) ?? pickedTf;
            gameDirectory = resolved;
            _detectedTfDirectory = resolved;
        }

        IsCompilingQc = true;
        CompileConsoleLog = string.Empty;
        StatusMessage = $"Compilando '{Path.GetFileName(SelectedQcFilePath)}' con studiomdl.exe...";

        var progress = new Progress<string>(line =>
        {
            CompileConsoleLog = string.IsNullOrEmpty(CompileConsoleLog)
                ? line
                : $"{CompileConsoleLog}{Environment.NewLine}{line}";
        });

        try
        {
            var request = new StudioMdlCompileRequest(
                SelectedQcFilePath,
                StudioMdlPath,
                gameDirectory,
                OutputCopyProjectDirectory: Project.RootDirectory);

            var result = await _studioMdlCompilerService.CompileAsync(
                request,
                line => ((IProgress<string>)progress).Report(line));

            if (result.IsFailure)
            {
                StatusMessage = result.ErrorMessage ?? "La compilación .qc falló.";
                await _dialogService.ShowMessageAsync("Error al compilar .QC", result.ErrorMessage!, isError: true);
                return;
            }

            var compiled = result.Value!;
            if (!string.IsNullOrWhiteSpace(compiled.OutputLog) &&
                !string.Equals(CompileConsoleLog.Trim(), compiled.OutputLog.Trim(), StringComparison.Ordinal))
            {
                CompileConsoleLog = compiled.OutputLog;
            }

            var validation = await _modelWorkspaceService.ValidateProjectAsync(Project);
            ApplyValidationResult(validation);

            var copiedMdl = compiled.CopiedOutputFiles.FirstOrDefault(f =>
                f.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase));
            RefreshCatalog(preferredPath: copiedMdl);

            StatusMessage = compiled.CopiedOutputFiles.Count > 0
                ? $"Compilación completada ({compiled.CopiedOutputFiles.Count} archivos .mdl/.vvd/.vtx copiados al proyecto)."
                : "Compilación .QC completada correctamente (código 0).";
        }
        finally
        {
            IsCompilingQc = false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            if (SceneRoot is IDisposable disposableScene)
            {
                disposableScene.Dispose();
            }

            SceneRoot = null;
            PreviewGeometry = null;

            var manager = _effectsManager;
            _effectsManager = null;
            OnPropertyChanged(nameof(EffectsManager));
            manager?.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Advertencia al liberar recursos DirectX de HelixToolkit.");
        }
    }

    private async Task InitializeWorkspaceAsync()
    {
        try
        {
            var tf2Info = await _tf2InstallationService.DetectAsync();
            if (_disposed)
            {
                return;
            }

            _detectedTfDirectory = tf2Info.IsValid ? tf2Info.TfDirectory : null;
            RefreshStudioMdlDetection();

            if (string.IsNullOrWhiteSpace(SelectedQcFilePath) &&
                !string.IsNullOrWhiteSpace(Project.RootDirectory) &&
                Directory.Exists(Project.RootDirectory))
            {
                var firstQc = Directory
                    .EnumerateFiles(Project.RootDirectory, "*.qc", SearchOption.AllDirectories)
                    .FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(firstQc))
                {
                    SelectedQcFilePath = firstQc;
                }
            }

            var validation = await _modelWorkspaceService.ValidateProjectAsync(Project);
            if (_disposed)
            {
                return;
            }

            ApplyValidationResult(validation);
            RefreshCatalog();
            var tfSourceLabel = _detectedTfDirectory is not null ? tf2Info.DetectionSource : "Sin carpeta TF2";
            StatusMessage = $"{CatalogSectionTitle} cargada ({FilteredCatalogItems.Count} modelos · {tfSourceLabel}).";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inicializando espacio de modelos 3D.");
            StatusMessage = $"Error al inicializar visor 3D: {ex.Message}";
        }
    }

    partial void OnStudioMdlPathChanged(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            IsStudioMdlAvailable = false;
            StudioMdlStatusText = "No se ha seleccionado studiomdl.exe. Puedes elegirlo manualmente o configurar la ruta de Team Fortress 2.";
            return;
        }

        if (File.Exists(trimmed))
        {
            IsStudioMdlAvailable = true;
            StudioMdlStatusText = $"StudioMDL listo: {trimmed}";
            if (string.IsNullOrWhiteSpace(_detectedTfDirectory))
            {
                var resolvedGame = _studioMdlCompilerService.ResolveGameDirectory(trimmed);
                if (!string.IsNullOrWhiteSpace(resolvedGame))
                {
                    _detectedTfDirectory = resolvedGame;
                }
            }
        }
        else
        {
            IsStudioMdlAvailable = false;
            StudioMdlStatusText = $"No existe studiomdl.exe en: {trimmed}";
        }
    }

    private void RefreshStudioMdlDetection()
    {
        var detection = _studioMdlCompilerService.DetectCompiler(_detectedTfDirectory);
        if (!string.IsNullOrWhiteSpace(detection.GameDirectory) && string.IsNullOrWhiteSpace(_detectedTfDirectory))
        {
            _detectedTfDirectory = detection.GameDirectory;
        }

        if (detection.IsFound && !string.IsNullOrWhiteSpace(detection.ExecutablePath))
        {
            StudioMdlPath = detection.ExecutablePath;
            IsStudioMdlAvailable = true;
            StudioMdlStatusText = detection.Message;
            return;
        }

        if (string.IsNullOrWhiteSpace(StudioMdlPath) || !File.Exists(StudioMdlPath))
        {
            IsStudioMdlAvailable = false;
            StudioMdlStatusText = detection.Message;
        }
    }

    private void RefreshCatalog(string? preferredPath = null)
    {
        _allCatalogItems = Tf2ModelCatalog.DiscoverProjectAndLocalModels(
            Project.RootDirectory,
            _detectedTfDirectory,
            ActiveCategory);

        ApplySearchFilter();

        if (!string.IsNullOrWhiteSpace(preferredPath))
        {
            var match = FilteredCatalogItems.FirstOrDefault(i =>
                string.Equals(i.RelativeMdlPath, preferredPath, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                SelectedModel = match;
                return;
            }
        }

        SelectedModel = FilteredCatalogItems.FirstOrDefault(i => i.IsImported)
            ?? FilteredCatalogItems.FirstOrDefault();
    }

    private void ApplySearchFilter()
    {
        var query = SearchQuery.Trim();
        var filtered = string.IsNullOrWhiteSpace(query)
            ? _allCatalogItems
            : _allCatalogItems.Where(i =>
                i.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                i.RelativeMdlPath.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                i.Description.Contains(query, StringComparison.OrdinalIgnoreCase))
              .ToList();

        FilteredCatalogItems.Clear();
        foreach (var item in filtered)
        {
            FilteredCatalogItems.Add(item);
        }
    }

    private async Task LoadModelIntoViewportAsync(Tf2ModelCatalogItem item)
    {
        var loadId = Interlocked.Increment(ref _loadSequence);
        ActiveModelTitle = item.DisplayName;
        ActiveModelSubtitle = item.RelativeMdlPath;

        if (SceneRoot is IDisposable previousScene)
        {
            previousScene.Dispose();
        }

        SceneRoot = null;
        PreviewGeometry = null;
        PreviewMaterial = PhongMaterials.LightGray;

        if (!string.IsNullOrWhiteSpace(item.LocalFilePath) && File.Exists(item.LocalFilePath))
        {
            var ext = Path.GetExtension(item.LocalFilePath).ToLowerInvariant();
            if (ext is ".obj" or ".fbx" or ".glb" or ".gltf")
            {
                if (TryLoadSceneWithAssimp(item.LocalFilePath, out var sceneRoot) && sceneRoot is not null)
                {
                    if (loadId != _loadSequence || _disposed)
                    {
                        sceneRoot.Dispose();
                        return;
                    }

                    SceneRoot = sceneRoot;
                    Camera = CreateDefaultCamera();
                    ViewerNotice = $"Modelo 3D '{Path.GetFileName(item.LocalFilePath)}' cargado con Assimp/SharpDX. Arrastra para rotar y usa la rueda para acercar.";
                    return;
                }

                if (ext == ".obj")
                {
                    var objData = await Task.Run(() => ObjMeshLoader.Load(item.LocalFilePath));
                    if (loadId != _loadSequence || _disposed)
                    {
                        return;
                    }

                    if (objData is not null)
                    {
                        PreviewGeometry = ModelPreviewMeshFactory.BuildFromObjData(objData);
                        Camera = CreateCameraForObj(objData);
                        ViewerNotice = $"Malla .obj '{Path.GetFileName(item.LocalFilePath)}' ({objData.TriangleCount} triángulos).";
                        return;
                    }
                }

                PreviewMaterial = item.Category == ModelCategory.Weapon ? PhongMaterials.Orange : PhongMaterials.Blue;
                PreviewGeometry = ModelPreviewMeshFactory.BuildPreviewMesh(item);
                Camera = CreateDefaultCamera();
                ViewerNotice = $"No se pudo decodificar la malla directa de '{Path.GetFileName(item.LocalFilePath)}'; se muestra geometría de respaldo.";
                return;
            }

            if (ext == ".mdl")
            {
                var mdlPath = item.LocalFilePath;
                var localMesh = await Task.Run(() => TryLoadSourceMdlFromDisk(mdlPath));
                if (loadId != _loadSequence || _disposed)
                {
                    return;
                }

                if (localMesh is not null)
                {
                    PreviewGeometry = ModelPreviewMeshFactory.BuildFromObjData(localMesh);
                    Camera = CreateCameraForObj(localMesh);
                    ViewerNotice = $"Malla Source real '{Path.GetFileName(mdlPath)}' cargada ({localMesh.TriangleCount} triángulos, LOD 0). Arrastra para rotar y usa la rueda para acercar.";
                    return;
                }

                var header = MdlHeaderReader.Read(mdlPath);
                PreviewMaterial = item.Category == ModelCategory.Weapon ? PhongMaterials.Orange : PhongMaterials.Blue;
                PreviewGeometry = ModelPreviewMeshFactory.BuildPreviewMesh(item, header);
                Camera = CreateDefaultCamera();
                ViewerNotice = header.IsValid
                    ? $"Archivo .mdl '{header.InternalName}' sin archivos hermanos (.vvd / .dx90.vtx). Se muestra silueta de respaldo."
                    : "Archivo .mdl sin cabecera IDST válida; se muestra silueta de respaldo.";
                return;
            }
        }

        // Intentar extraer y renderizar la malla real (.mdl + .vvd + .dx90.vtx) desde tf2_misc_dir.vpk
        if (!string.IsNullOrWhiteSpace(_detectedTfDirectory))
        {
            var tfDir = _detectedTfDirectory;
            var relMdl = item.RelativeMdlPath;
            var vpkMesh = await Task.Run(() => TryLoadSourceMdlFromVpk(tfDir, relMdl));
            if (loadId != _loadSequence || _disposed)
            {
                return;
            }

            if (vpkMesh is not null)
            {
                PreviewGeometry = ModelPreviewMeshFactory.BuildFromObjData(vpkMesh);
                PreviewMaterial = PhongMaterials.Orange;
                Camera = CreateCameraForObj(vpkMesh);
                ViewerNotice = $"Modelo real de TF2 cargado desde tf2_misc_dir.vpk ({vpkMesh.TriangleCount} triángulos, LOD 0). Arrastra para rotar y usa la rueda para acercar.";
                return;
            }
        }

        PreviewMaterial = item.Category == ModelCategory.Weapon ? PhongMaterials.Orange : PhongMaterials.Blue;
        PreviewGeometry = ModelPreviewMeshFactory.BuildPreviewMesh(item);
        Camera = CreateDefaultCamera();
        ViewerNotice = $"Vista de respaldo ({item.RelativeMdlPath}). Configura la carpeta de TF2 o importa un modelo en el panel derecho.";
    }

    private static ObjMeshData? TryLoadSourceMdlFromDisk(string mdlPath)
    {
        var dir = Path.GetDirectoryName(mdlPath);
        if (string.IsNullOrWhiteSpace(dir))
        {
            return null;
        }

        var baseName = Path.GetFileNameWithoutExtension(mdlPath);
        var vvdPath = Path.Combine(dir, $"{baseName}.vvd");
        var vtxPath = Path.Combine(dir, $"{baseName}.dx90.vtx");
        if (!File.Exists(vvdPath) || !File.Exists(vtxPath))
        {
            return null;
        }

        var raw = SourceMdlMeshLoader.Load(
            File.ReadAllBytes(mdlPath),
            File.ReadAllBytes(vvdPath),
            File.ReadAllBytes(vtxPath));

        return raw is null ? null : NormalizeSourceMeshScale(raw);
    }

    private static ObjMeshData? TryLoadSourceMdlFromVpk(string tfDirectory, string relativeMdlPath)
    {
        var vpkPath = Path.Combine(tfDirectory, "tf2_misc_dir.vpk");
        if (!File.Exists(vpkPath))
        {
            return null;
        }

        var normalized = relativeMdlPath.Replace('\\', '/');
        if (!normalized.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var stem = normalized[..^4];
        var mdlBytes = VpkDirectoryReader.ReadEntryBytes(vpkPath, normalized);
        var vvdBytes = VpkDirectoryReader.ReadEntryBytes(vpkPath, $"{stem}.vvd");
        var vtxBytes = VpkDirectoryReader.ReadEntryBytes(vpkPath, $"{stem}.dx90.vtx");

        if (mdlBytes is null || vvdBytes is null || vtxBytes is null)
        {
            return null;
        }

        var raw = SourceMdlMeshLoader.Load(mdlBytes, vvdBytes, vtxBytes);
        return raw is null ? null : NormalizeSourceMeshScale(raw);
    }

    private static ObjMeshData NormalizeSourceMeshScale(ObjMeshData mesh)
    {
        var spanX = mesh.BoundsMax.X - mesh.BoundsMin.X;
        var spanY = mesh.BoundsMax.Y - mesh.BoundsMin.Y;
        var spanZ = mesh.BoundsMax.Z - mesh.BoundsMin.Z;
        var maxSpan = Math.Max(spanX, Math.Max(spanY, spanZ));
        var scale = maxSpan > 0.001f ? 3.2f / maxSpan : 1.0f;

        var centerX = (mesh.BoundsMin.X + mesh.BoundsMax.X) * 0.5f;
        var baseY = mesh.BoundsMin.Y;
        var centerZ = (mesh.BoundsMin.Z + mesh.BoundsMax.Z) * 0.5f;

        var scaledPositions = mesh.Positions
            .Select(p => ((p.X - centerX) * scale, (p.Y - baseY) * scale, (p.Z - centerZ) * scale))
            .ToList();

        return new ObjMeshData(
            scaledPositions,
            mesh.Normals,
            mesh.Indices,
            ((mesh.BoundsMin.X - centerX) * scale, 0f, (mesh.BoundsMin.Z - centerZ) * scale),
            ((mesh.BoundsMax.X - centerX) * scale, (mesh.BoundsMax.Y - baseY) * scale, (mesh.BoundsMax.Z - centerZ) * scale));
    }

    private bool TryLoadSceneWithAssimp(string filePath, out SceneNode? sceneRoot)
    {
        sceneRoot = null;
        try
        {
            using var importer = new Importer();
            var scene = importer.Load(filePath);
            if (scene?.Root is not null)
            {
                sceneRoot = scene.Root;
                return true;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Assimp no pudo cargar '{FilePath}'. Se usará cargador/respaldo alternativo.", filePath);
        }

        return false;
    }

    private void ApplyValidationResult(ModelValidationResult result)
    {
        ValidationSeverity = result.Severity;
        ValidationHeadline = result.Headline;

        ValidationDetails.Clear();
        foreach (var d in result.Details)
        {
            ValidationDetails.Add(d);
        }

        ValidationWarnings.Clear();
        foreach (var w in result.Warnings)
        {
            ValidationWarnings.Add(w);
        }

        ValidationMissing.Clear();
        foreach (var m in result.MissingRequirements)
        {
            ValidationMissing.Add(m);
        }
    }

    private static PerspectiveCamera CreateDefaultCamera() => new()
    {
        Position = new Point3D(4.2, 2.8, 5.4),
        LookDirection = new Vector3D(-4.2, -1.7, -5.4),
        UpDirection = new Vector3D(0, 1, 0),
        FieldOfView = 45
    };

    private static PerspectiveCamera CreateCameraForObj(ObjMeshData data)
    {
        var cx = (data.BoundsMin.X + data.BoundsMax.X) * 0.5;
        var cy = (data.BoundsMin.Y + data.BoundsMax.Y) * 0.5;
        var cz = (data.BoundsMin.Z + data.BoundsMax.Z) * 0.5;

        var spanX = data.BoundsMax.X - data.BoundsMin.X;
        var spanY = data.BoundsMax.Y - data.BoundsMin.Y;
        var spanZ = data.BoundsMax.Z - data.BoundsMin.Z;
        var radius = Math.Max(1.0, Math.Sqrt(spanX * spanX + spanY * spanY + spanZ * spanZ) * 0.5);
        var dist = radius * 2.6;

        return new PerspectiveCamera
        {
            Position = new Point3D(cx + dist * 0.7, cy + dist * 0.45, cz + dist * 0.85),
            LookDirection = new Vector3D(-dist * 0.7, -dist * 0.45, -dist * 0.85),
            UpDirection = new Vector3D(0, 1, 0),
            FieldOfView = 45
        };
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Trim().Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "modelo_tf2" : cleaned;
    }
}
