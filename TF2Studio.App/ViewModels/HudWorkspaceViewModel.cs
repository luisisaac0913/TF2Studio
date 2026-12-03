using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using TF2Studio.Application.Interfaces;
using TF2Studio.Application.UseCases;
using TF2Studio.App.Behaviors;
using TF2Studio.App.Services;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.App.ViewModels;

/// <summary>
/// ViewModel principal de la Pantalla 2 — Editor Visual de HUD.
/// </summary>
public sealed partial class HudWorkspaceViewModel : ObservableObject
{
    private readonly IHudScreenService _hudScreenService;
    private readonly ClientSchemeService _schemeService;
    private readonly Tf2FontRegistryService _fontRegistry;
    private readonly Tf2TextureCacheService _textureCache;
    private readonly VguiLayoutResolver _layoutResolver;
    private readonly IUndoRedoService _undoRedoService;
    private readonly IDialogService _dialogService;
    private readonly IFilePickerService _filePickerService;
    private readonly IFolderPickerService _folderPickerService;
    private readonly IThemeService _themeService;
    private readonly INavigationService _navigationService;
    private readonly ITf2InstallationService _tf2InstallationService;
    private readonly LoadProjectUseCase _loadProjectUseCase;
    private readonly ILogger<HudWorkspaceViewModel> _logger;

    private HudScreenDocument? _activeScreenDocument;
    private VdfDocument? _clientSchemeDocument;
    private bool _isSyncingInspector;
    private HudElementSnapshot? _inspectorBaseline;
    private int _addedElementCounter = 1;

    [ObservableProperty]
    private HudScreenDefinition? _selectedScreen;

    [ObservableProperty]
    private string _activeScreenTitle = "Selecciona una pantalla";

    [ObservableProperty]
    private string _activeScreenRelativePath = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _hasUnsavedChanges;

    [ObservableProperty]
    private bool _showHiddenElements;

    [ObservableProperty]
    private HudCanvasItemViewModel? _selectedItem;

    [ObservableProperty]
    private string _globalFontColorText = "235 226 202 255";

    [ObservableProperty]
    private Brush _globalFontColorSwatchBrush = new SolidColorBrush(Color.FromRgb(235, 226, 202));

    [ObservableProperty]
    private string _globalFontFamily = "Verdana";

    // Propiedades del inspector derecho ("Elemento seleccionado")
    [ObservableProperty]
    private string _inspectorBgColor = string.Empty;

    [ObservableProperty]
    private Brush _inspectorBgSwatchBrush = Brushes.Transparent;

    [ObservableProperty]
    private string _inspectorFgColor = string.Empty;

    [ObservableProperty]
    private Brush _inspectorFgSwatchBrush = Brushes.White;

    [ObservableProperty]
    private string _inspectorFont = string.Empty;

    [ObservableProperty]
    private double _inspectorWidth;

    [ObservableProperty]
    private double _inspectorHeight;

    [ObservableProperty]
    private int _inspectorOpacityPercent = 100;

    [ObservableProperty]
    private double _inspectorX;

    [ObservableProperty]
    private double _inspectorY;

    [ObservableProperty]
    private string _inspectorLabelText = string.Empty;

    [ObservableProperty]
    private bool _inspectorVisible = true;

    public HudWorkspaceViewModel(
        StudioProject project,
        IHudScreenService hudScreenService,
        ClientSchemeService schemeService,
        VguiLayoutResolver layoutResolver,
        IUndoRedoService undoRedoService,
        IDialogService dialogService,
        IFilePickerService filePickerService,
        IFolderPickerService folderPickerService,
        IThemeService themeService,
        INavigationService navigationService,
        ITf2InstallationService tf2InstallationService,
        LoadProjectUseCase loadProjectUseCase,
        Tf2FontRegistryService fontRegistry,
        Tf2TextureCacheService textureCache,
        ILogger<HudWorkspaceViewModel> logger)
    {
        Project = project;
        _hudScreenService = hudScreenService;
        _schemeService = schemeService;
        _fontRegistry = fontRegistry;
        _textureCache = textureCache;
        _layoutResolver = layoutResolver;
        _undoRedoService = undoRedoService;
        _dialogService = dialogService;
        _filePickerService = filePickerService;
        _folderPickerService = folderPickerService;
        _themeService = themeService;
        _navigationService = navigationService;
        _tf2InstallationService = tf2InstallationService;
        _loadProjectUseCase = loadProjectUseCase;
        _logger = logger;

        _undoRedoService.StateChanged += (_, _) =>
        {
            UndoCommand.NotifyCanExecuteChanged();
            RedoCommand.NotifyCanExecuteChanged();
        };

        BuildProjectTree();
        _ = InitializeEditorAsync();
    }

    public StudioProject Project { get; }
    public ObservableCollection<HudTreeNodeViewModel> ProjectTreeRoots { get; } = [];
    public ObservableCollection<HudCanvasItemViewModel> CanvasItems { get; } = [];
    public ObservableCollection<string> AvailableFonts { get; } = [];
    public ObservableCollection<string> AvailableGlobalFontFamilies { get; } = [];

    public bool HasSelectedItem => SelectedItem is not null;
    public bool CanUndo => _undoRedoService.CanUndo;
    public bool CanRedo => _undoRedoService.CanRedo;

    partial void OnShowHiddenElementsChanged(bool value)
    {
        foreach (var item in CanvasItems)
        {
            item.UpdateCanvasVisibility(value);
        }
    }

    partial void OnSelectedItemChanged(HudCanvasItemViewModel? oldValue, HudCanvasItemViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
        }

        SyncInspectorFromSelection();
        OnPropertyChanged(nameof(HasSelectedItem));
        DeleteSelectedElementCommand.NotifyCanExecuteChanged();
    }

    partial void OnGlobalFontColorTextChanged(string value) => RefreshGlobalColorSwatch();

    partial void OnInspectorBgColorChanged(string value)
    {
        RefreshInspectorSwatches();
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        var clean = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        SelectedItem.Model.BgColorModifiedByUser = true;
        SelectedItem.BgColorText = value;
        SelectedItem.Model.BgColorRaw = clean;
        if (SelectedItem.Kind is HudElementKind.Rectangle or HudElementKind.Circle ||
            SelectedItem.Model.FillColorRaw is not null)
        {
            SelectedItem.Model.FillColorRaw = clean;
        }

        SelectedItem.RefreshVisualBrushesAndFont();
        MarkDirty();
    }

    partial void OnInspectorFgColorChanged(string value)
    {
        RefreshInspectorSwatches();
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        SelectedItem.FgColorText = value;
        SelectedItem.Model.FgColorRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        SelectedItem.RefreshVisualBrushesAndFont();
        MarkDirty();
    }

    partial void OnInspectorFontChanged(string value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        SelectedItem.Font = value;
        SelectedItem.Model.Font = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        SelectedItem.RefreshVisualBrushesAndFont();
        MarkDirty();
    }

    partial void OnInspectorWidthChanged(double value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        SelectedItem.CanvasWidth = Math.Max(10.0, value);
        SelectedItem.CommitBoundsToModel();
        MarkDirty();
    }

    partial void OnInspectorHeightChanged(double value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        SelectedItem.CanvasHeight = Math.Max(10.0, value);
        SelectedItem.CommitBoundsToModel();
        MarkDirty();
    }

    partial void OnInspectorOpacityPercentChanged(int value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        var clamped = Math.Clamp(value, 0, 100);
        var alpha = (int)Math.Round(clamped * 255.0 / 100.0);
        SelectedItem.OpacityPercent = clamped;
        SelectedItem.PreviewOpacity = alpha / 255.0;
        SelectedItem.Model.Alpha = alpha;
        MarkDirty();
    }

    partial void OnInspectorXChanged(double value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        SelectedItem.CanvasX = value;
        SelectedItem.CommitBoundsToModel();
        MarkDirty();
    }

    partial void OnInspectorYChanged(double value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        SelectedItem.CanvasY = value;
        SelectedItem.CommitBoundsToModel();
        MarkDirty();
    }

    partial void OnInspectorLabelTextChanged(string value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        SelectedItem.LabelText = value;
        SelectedItem.Model.LabelText = value;
        SelectedItem.SyncFromModel();
        MarkDirty();
    }

    partial void OnInspectorVisibleChanged(bool value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        SelectedItem.Visible = value;
        SelectedItem.Model.Visible = value;
        SelectedItem.UpdateCanvasVisibility(ShowHiddenElements);
        MarkDirty();
    }

    [RelayCommand]
    private async Task SelectTreeNodeAsync(object? nodeObj)
    {
        if (nodeObj is HudTreeNodeViewModel { IsScreen: true, Screen: not null } node)
        {
            if (string.Equals(_activeScreenDocument?.ScreenId, node.Screen.Id, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            await LoadScreenAsync(node.Screen, node);
        }
    }

    [RelayCommand]
    private void SelectCanvasItem(object? itemObj)
    {
        if (itemObj is HudCanvasItemViewModel item)
        {
            CommitInspectorUndoIfChanged();
            SelectedItem = item;
        }
    }

    [RelayCommand]
    private void CommitTransform(HitboxTransformCommit? commit)
    {
        if (commit?.Target is not HudCanvasItemViewModel item)
        {
            return;
        }

        var before = item.CaptureSnapshot() with
        {
            CanvasX = commit.OldX,
            CanvasY = commit.OldY,
            CanvasWidth = commit.OldWidth,
            CanvasHeight = commit.OldHeight
        };

        item.CommitBoundsToModel();
        var after = item.CaptureSnapshot();

        _undoRedoService.RecordExecuted(
            new ModifyHudElementAction(
                $"Mover/redimensionar {item.DisplayName}",
                item,
                before,
                after,
                () =>
                {
                    item.UpdateCanvasVisibility(ShowHiddenElements);
                    SyncInspectorFromSelection();
                    MarkDirty();
                }));

        SyncInspectorFromSelection();
        MarkDirty();
    }

    [RelayCommand]
    private async Task OpenElementDetailAsync(HudCanvasItemViewModel? targetItem)
    {
        var item = targetItem ?? SelectedItem;
        if (item is null)
        {
            return;
        }

        CommitInspectorUndoIfChanged();
        SelectedItem = item;

        var detailVm = new ElementDetailViewModel(
            item,
            CanvasItems.ToList(),
            Project,
            _hudScreenService,
            _filePickerService,
            _layoutResolver,
            _schemeService,
            _clientSchemeDocument,
            AvailableFonts.ToList(),
            _dialogService,
            _fontRegistry,
            _textureCache);

        var accepted = await _dialogService.ShowElementDetailDialogAsync(detailVm);
        if (!accepted)
        {
            return;
        }

        detailVm.CommitClientSchemeChangesIfAny();

        var before = item.CaptureSnapshot();
        var after = detailVm.BuildUpdatedSnapshot(before);

        _undoRedoService.RecordAndExecute(
            new ModifyHudElementAction(
                $"Editar detalle de {item.FriendlyName}",
                item,
                before,
                after,
                () =>
                {
                    item.UpdateCanvasVisibility(ShowHiddenElements);
                    SyncInspectorFromSelection();
                    MarkDirty();
                }));

        if (detailVm.ClientSchemeModified && _clientSchemeDocument is not null)
        {
            var schemeSave = await _hudScreenService.SaveClientSchemeAsync(Project, _clientSchemeDocument);
            if (schemeSave.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error al guardar ClientScheme.res", schemeSave.ErrorMessage!, isError: true);
                return;
            }

            foreach (var canvasItem in CanvasItems)
            {
                canvasItem.UpdateScheme(_clientSchemeDocument);
            }

            StatusMessage = $"Cambios y borde personalizado guardados para {item.FriendlyName}.";
        }
    }

    private bool CanDeleteSelectedElement(HudCanvasItemViewModel? targetItem) =>
        _activeScreenDocument is not null && (targetItem ?? SelectedItem) is not null;

    [RelayCommand(CanExecute = nameof(CanDeleteSelectedElement))]
    private void DeleteSelectedElement(HudCanvasItemViewModel? targetItem)
    {
        var item = targetItem ?? SelectedItem;
        if (_activeScreenDocument is null || item is null)
        {
            return;
        }

        CommitInspectorUndoIfChanged();

        var actionDescription = item.Model.IsAddedByEditor
            ? $"Eliminar {item.FriendlyName}"
            : $"Ocultar elemento nativo {item.FriendlyName}";

        _undoRedoService.RecordAndExecute(
            new RemoveHudElementAction(
                actionDescription,
                _activeScreenDocument,
                CanvasItems,
                item,
                nextSelection =>
                {
                    item.UpdateCanvasVisibility(ShowHiddenElements);
                    SelectedItem = nextSelection;
                    SyncInspectorFromSelection();
                    MarkDirty();
                    StatusMessage = item.Model.IsAddedByEditor
                        ? $"'{item.FriendlyName}' eliminado del lienzo. Usa Ctrl+Z para deshacer."
                        : $"'{item.FriendlyName}' ocultado (visible \"0\"). Usa Ctrl+Z para restaurar.";
                }));
    }

    [RelayCommand]
    private void ToggleElementVisibility(HudCanvasItemViewModel? targetItem)
    {
        var item = targetItem ?? SelectedItem;
        if (item is null)
        {
            return;
        }

        var before = item.CaptureSnapshot();
        var after = before with { Visible = !before.Visible };

        _undoRedoService.RecordAndExecute(
            new ModifyHudElementAction(
                $"Visibilidad de {item.DisplayName}",
                item,
                before,
                after,
                () =>
                {
                    item.UpdateCanvasVisibility(ShowHiddenElements);
                    SyncInspectorFromSelection();
                    MarkDirty();
                }));
    }

    [RelayCommand]
    private void CommitInspectorChanges()
    {
        CommitInspectorUndoIfChanged();
    }

    [RelayCommand]
    private void AddText() => AddShapeElement(HudElementKind.Text, "Label", "Nuevo texto", 160, 34, "255 255 255 255", null);

    [RelayCommand]
    private void AddRectangle() => AddShapeElement(HudElementKind.Rectangle, "Panel", null, 140, 80, null, "59 130 246 255");

    [RelayCommand]
    private void AddCircle() => AddShapeElement(HudElementKind.Circle, "ImagePanel", null, 96, 96, null, "220 38 38 255");

    [RelayCommand]
    private Task AddPngAsync() => AddMediaElementAsync(isGif: false);

    [RelayCommand]
    private Task AddGifAsync() => AddMediaElementAsync(isGif: true);

    [RelayCommand]
    private async Task ApplyGlobalSettingsAsync()
    {
        if (_clientSchemeDocument is null)
        {
            await _dialogService.ShowMessageAsync(
                "ClientScheme no disponible",
                "No se encontró resource/clientscheme.res en este proyecto.",
                isError: true);
            return;
        }

        _schemeService.ApplyGlobalSettings(_clientSchemeDocument, GlobalFontColorText, GlobalFontFamily);
        var saveResult = await _hudScreenService.SaveClientSchemeAsync(Project, _clientSchemeDocument);
        if (saveResult.IsFailure)
        {
            await _dialogService.ShowMessageAsync("Error al guardar ajustes globales", saveResult.ErrorMessage!, isError: true);
            return;
        }

        foreach (var item in CanvasItems)
        {
            item.UpdateScheme(_clientSchemeDocument);
        }

        StatusMessage = "Ajustes globales aplicados y guardados en resource/clientscheme.res.";
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        if (_undoRedoService.Undo())
        {
            StatusMessage = "Acción deshecha.";
        }
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        if (_undoRedoService.Redo())
        {
            StatusMessage = "Acción rehacha.";
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        CommitInspectorUndoIfChanged();
        if (_activeScreenDocument is null)
        {
            return;
        }

        var result = await _hudScreenService.SaveScreenAsync(_activeScreenDocument);
        if (result.IsFailure)
        {
            await _dialogService.ShowMessageAsync("Error al guardar", result.ErrorMessage!, isError: true);
            return;
        }

        HasUnsavedChanges = false;
        StatusMessage = $"Guardado en {_activeScreenDocument.RelativePath}.";
    }

    [RelayCommand]
    private async Task NewProjectAsync()
    {
        var created = await _dialogService.ShowCreateProjectDialogAsync();
        if (created is not null)
        {
            _navigationService.NavigateToProject(created);
        }
    }

    [RelayCommand]
    private async Task OpenHudAsync()
    {
        var filePath = _filePickerService.PickProjectFile();
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        var loadResult = await _loadProjectUseCase.ExecuteAsync(filePath);
        if (loadResult.IsFailure)
        {
            await _dialogService.ShowMessageAsync("No se pudo abrir el HUD", loadResult.ErrorMessage!, isError: true);
            return;
        }

        _navigationService.NavigateToProject(loadResult.Value!.Project);
    }

    [RelayCommand]
    private async Task PickGlobalFontColorAsync()
    {
        var resolved = _schemeService.ResolveColor(_clientSchemeDocument, GlobalFontColorText)?.ToRgbaString() ?? GlobalFontColorText;
        var picked = await _dialogService.ShowColorPickerDialogAsync(resolved);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            GlobalFontColorText = picked;
        }
    }

    [RelayCommand]
    private async Task PickInspectorBgColorAsync()
    {
        if (SelectedItem is null)
        {
            return;
        }

        var resolved = _schemeService.ResolveColor(_clientSchemeDocument, InspectorBgColor)?.ToRgbaString() ?? InspectorBgColor;
        var picked = await _dialogService.ShowColorPickerDialogAsync(resolved);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            InspectorBgColor = picked;
            CommitInspectorUndoIfChanged();
        }
    }

    [RelayCommand]
    private async Task PickInspectorFgColorAsync()
    {
        if (SelectedItem is null)
        {
            return;
        }

        var resolved = _schemeService.ResolveColor(_clientSchemeDocument, InspectorFgColor)?.ToRgbaString() ?? InspectorFgColor;
        var picked = await _dialogService.ShowColorPickerDialogAsync(resolved);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            InspectorFgColor = picked;
            CommitInspectorUndoIfChanged();
        }
    }

    [RelayCommand]
    private async Task ExportHudAsync()
    {
        if (HasUnsavedChanges)
        {
            await SaveAsync();
        }

        var exportVm = new ExportHudViewModel(
            Project,
            _hudScreenService,
            _tf2InstallationService,
            _folderPickerService,
            _dialogService);

        await _dialogService.ShowExportHudDialogAsync(exportVm);
    }

    [RelayCommand]
    private async Task ConfigureTf2FolderAsync()
    {
        var current = await _tf2InstallationService.DetectAsync();
        var picked = _folderPickerService.PickFolder(
            current.IsValid ? current.TfDirectory : null,
            "Seleccionar carpeta 'tf' o 'tf/custom' de Team Fortress 2");

        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        var saved = await _tf2InstallationService.SaveManualDirectoryAsync(picked);
        if (saved.IsFailure)
        {
            await _dialogService.ShowMessageAsync("Carpeta de TF2 no válida", saved.ErrorMessage!, isError: true);
            return;
        }

        StatusMessage = $"Carpeta de TF2 configurada: {saved.Value!.CustomDirectory}";
        await _fontRegistry.EnsureFontsLoadedAsync(Project.RootDirectory, _clientSchemeDocument);
        await _textureCache.EnsureInitializedAsync();
        foreach (var item in CanvasItems)
        {
            item.SyncFromModel();
        }
    }

    [RelayCommand]
    private void ToggleTheme() => _themeService.ToggleTheme();

    [RelayCommand]
    private async Task BackToHomeAsync()
    {
        if (HasUnsavedChanges)
        {
            await SaveAsync();
        }

        _navigationService.NavigateToHome();
    }

    [RelayCommand]
    private Task OpenAiChatAsync() =>
        _dialogService.ShowMessageAsync(
            "Chat IA (Próximamente)",
            "El asistente de Chat IA para editar el HUD estará disponible en una fase futura.");

    private async Task InitializeEditorAsync()
    {
        var schemeResult = await _hudScreenService.LoadClientSchemeAsync(Project);
        if (schemeResult.IsSuccess && schemeResult.Value is not null)
        {
            _clientSchemeDocument = schemeResult.Value;

            var globals = _schemeService.ReadGlobalSettings(_clientSchemeDocument);
            GlobalFontColorText = globals.FontColorRgba;
            GlobalFontFamily = globals.FontFamily;

            foreach (var fontKey in _schemeService.GetSchemeFontKeys(_clientSchemeDocument))
            {
                AvailableFonts.Add(fontKey);
            }

            foreach (var family in _schemeService.GetAvailableFontFamilies(_clientSchemeDocument))
            {
                AvailableGlobalFontFamilies.Add(family);
            }
        }
        else
        {
            AvailableFonts.Add("Default");
            AvailableFonts.Add("HudFontMediumBold");
            AvailableGlobalFontFamilies.Add("Verdana");
            AvailableGlobalFontFamilies.Add("Segoe UI");
        }

        await _fontRegistry.EnsureFontsLoadedAsync(Project.RootDirectory, _clientSchemeDocument);
        await _textureCache.EnsureInitializedAsync();

        var firstAvailable = ProjectTreeRoots
            .SelectMany(r => r.Children)
            .SelectMany(c => c.Children)
            .FirstOrDefault(s => s.ExistsInProject)
            ?? ProjectTreeRoots.SelectMany(r => r.Children).SelectMany(c => c.Children).FirstOrDefault();

        if (firstAvailable?.Screen is not null)
        {
            await LoadScreenAsync(firstAvailable.Screen, firstAvailable);
            firstAvailable.IsSelected = true;
        }
    }

    private void BuildProjectTree()
    {
        ProjectTreeRoots.Clear();
        var rootNode = new HudTreeNodeViewModel(Project.Name);

        foreach (var group in HudScreenCatalog.All.GroupBy(s => s.Category))
        {
            var categoryNode = new HudTreeNodeViewModel(group.Key);
            foreach (var screen in group)
            {
                var fullPath = Path.Combine(Project.RootDirectory, screen.RelativePath);
                categoryNode.Children.Add(new HudTreeNodeViewModel(screen.DisplayName, screen, File.Exists(fullPath)));
            }

            rootNode.Children.Add(categoryNode);
        }

        ProjectTreeRoots.Add(rootNode);
    }

    private async Task LoadScreenAsync(HudScreenDefinition definition, HudTreeNodeViewModel? treeNode = null)
    {
        CommitInspectorUndoIfChanged();
        if (_activeScreenDocument is not null && HasUnsavedChanges)
        {
            await _hudScreenService.SaveScreenAsync(_activeScreenDocument);
            HasUnsavedChanges = false;
        }

        var result = await _hudScreenService.LoadScreenAsync(Project, definition);
        CanvasItems.Clear();
        SelectedItem = null;
        _undoRedoService.Clear();

        SelectedScreen = definition;
        ActiveScreenTitle = definition.DisplayName;
        ActiveScreenRelativePath = definition.RelativePath;

        if (result.IsFailure)
        {
            _activeScreenDocument = null;
            StatusMessage = result.ErrorMessage ?? "No se pudo cargar la pantalla.";
            return;
        }

        if (treeNode is not null)
        {
            treeNode.ExistsInProject = true;
        }

        _activeScreenDocument = result.Value!;
        foreach (var element in _activeScreenDocument.Elements)
        {
            var itemVm = new HudCanvasItemViewModel(
                element,
                Project.RootDirectory,
                _layoutResolver,
                _schemeService,
                _clientSchemeDocument,
                _fontRegistry,
                _textureCache);

            itemVm.UpdateCanvasVisibility(ShowHiddenElements);
            CanvasItems.Add(itemVm);
        }

        SelectedItem = CanvasItems.FirstOrDefault(i => i.IsVisibleOnCanvas) ?? CanvasItems.FirstOrDefault();
        HasUnsavedChanges = false;
        StatusMessage = $"{definition.DisplayName}: {CanvasItems.Count} elementos cargados desde {definition.RelativePath}.";
        _logger.LogInformation("Pantalla {Screen} cargada ({Count} elementos).", definition.DisplayName, CanvasItems.Count);
    }

    private void AddShapeElement(
        HudElementKind kind,
        string controlName,
        string? labelText,
        double width,
        double height,
        string? fgColor,
        string? bgColor)
    {
        if (_activeScreenDocument is null)
        {
            StatusMessage = "Abre primero una pantalla del árbol para agregar elementos.";
            return;
        }

        var id = GenerateUniqueElementId(kind.ToString());
        var centerX = Math.Round((VguiLayoutResolver.DefaultCanvasWidth - width) / 2.0);
        var centerY = Math.Round((VguiLayoutResolver.DefaultCanvasHeight - height) / 2.0);
        var halfW = (int)Math.Round(width / 2.0);
        var halfH = (int)Math.Round(height / 2.0);

        var model = new HudVisualElement
        {
            Id = id,
            ControlName = controlName,
            FieldName = id,
            Kind = kind,
            XPosRaw = $"c-{halfW}",
            YPosRaw = $"c-{halfH}",
            WideRaw = ((int)width).ToString(CultureInfo.InvariantCulture),
            TallRaw = ((int)height).ToString(CultureInfo.InvariantCulture),
            CanvasX = centerX,
            CanvasY = centerY,
            CanvasWidth = width,
            CanvasHeight = height,
            Visible = true,
            Enabled = true,
            ZPos = 20,
            FgColorRaw = fgColor,
            BgColorRaw = bgColor,
            FillColorRaw = kind is HudElementKind.Rectangle or HudElementKind.Circle ? bgColor : null,
            Font = kind == HudElementKind.Text ? "HudFontMediumBold" : null,
            LabelText = labelText,
            Alpha = 255,
            IsAddedByEditor = true
        };

        var itemVm = new HudCanvasItemViewModel(
            model,
            Project.RootDirectory,
            _layoutResolver,
            _schemeService,
            _clientSchemeDocument,
            _fontRegistry,
            _textureCache);
        itemVm.UpdateCanvasVisibility(ShowHiddenElements);

        _undoRedoService.RecordAndExecute(
            new AddHudElementAction(
                $"Agregar {kind}",
                _activeScreenDocument,
                CanvasItems,
                itemVm,
                selected =>
                {
                    SelectedItem = selected;
                    MarkDirty();
                }));

        StatusMessage = kind == HudElementKind.Circle
            ? $"Elemento '{id}' agregado (TF2 usa esquinas redondeadas; para círculo perfecto requiere textura .vtf)."
            : $"Elemento '{id}' agregado al centro del lienzo.";
    }

    private async Task AddMediaElementAsync(bool isGif)
    {
        if (_activeScreenDocument is null)
        {
            StatusMessage = "Abre primero una pantalla del árbol para insertar imágenes.";
            return;
        }

        var pickedFile = _filePickerService.PickMediaFile(isGif);
        if (string.IsNullOrWhiteSpace(pickedFile))
        {
            return;
        }

        var importResult = await _hudScreenService.ImportMediaAssetAsync(Project, pickedFile);
        if (importResult.IsFailure)
        {
            await _dialogService.ShowMessageAsync("Error al importar imagen", importResult.ErrorMessage!, isError: true);
            return;
        }

        var imported = importResult.Value!;
        var kind = imported.IsGif ? HudElementKind.Gif : HudElementKind.Image;
        var id = GenerateUniqueElementId(imported.IsGif ? "GifAnimado" : "ImagenPng");
        const double size = 128.0;
        var halfSize = (int)(size / 2.0);
        var centerX = Math.Round((VguiLayoutResolver.DefaultCanvasWidth - size) / 2.0);
        var centerY = Math.Round((VguiLayoutResolver.DefaultCanvasHeight - size) / 2.0);

        var model = new HudVisualElement
        {
            Id = id,
            ControlName = "ImagePanel",
            FieldName = id,
            Kind = kind,
            XPosRaw = $"c-{halfSize}",
            YPosRaw = $"c-{halfSize}",
            WideRaw = ((int)size).ToString(CultureInfo.InvariantCulture),
            TallRaw = ((int)size).ToString(CultureInfo.InvariantCulture),
            CanvasX = centerX,
            CanvasY = centerY,
            CanvasWidth = size,
            CanvasHeight = size,
            Visible = true,
            Enabled = true,
            ZPos = 20,
            Image = imported.VguiImageValue,
            ScaleImage = true,
            Alpha = 255,
            IsAddedByEditor = true
        };

        var itemVm = new HudCanvasItemViewModel(
            model,
            Project.RootDirectory,
            _layoutResolver,
            _schemeService,
            _clientSchemeDocument,
            _fontRegistry,
            _textureCache);
        itemVm.UpdateCanvasVisibility(ShowHiddenElements);

        _undoRedoService.RecordAndExecute(
            new AddHudElementAction(
                $"Insertar {(imported.IsGif ? "GIF" : "PNG")}",
                _activeScreenDocument,
                CanvasItems,
                itemVm,
                selected =>
                {
                    SelectedItem = selected;
                    MarkDirty();
                }));

        StatusMessage = imported.IsGif
            ? $"GIF '{Path.GetFileName(imported.AbsoluteFilePath)}' insertado y guardado en recursos del proyecto."
            : $"PNG '{Path.GetFileName(imported.AbsoluteFilePath)}' insertado en el centro del lienzo.";
    }

    private string GenerateUniqueElementId(string prefix)
    {
        while (true)
        {
            var candidate = $"TF2Studio_{prefix}_{_addedElementCounter++}";
            if (!CanvasItems.Any(i => string.Equals(i.Model.Id, candidate, StringComparison.OrdinalIgnoreCase)))
            {
                return candidate;
            }
        }
    }

    private void SyncInspectorFromSelection()
    {
        _isSyncingInspector = true;
        try
        {
            if (SelectedItem is null)
            {
                _inspectorBaseline = null;
                InspectorBgColor = string.Empty;
                InspectorFgColor = string.Empty;
                InspectorFont = string.Empty;
                InspectorWidth = 0;
                InspectorHeight = 0;
                InspectorOpacityPercent = 100;
                InspectorX = 0;
                InspectorY = 0;
                InspectorLabelText = string.Empty;
                InspectorVisible = true;
                return;
            }

            _inspectorBaseline = SelectedItem.CaptureSnapshot();
            InspectorBgColor = SelectedItem.BgColorText;
            InspectorFgColor = SelectedItem.FgColorText;
            InspectorFont = SelectedItem.Font;
            InspectorWidth = SelectedItem.CanvasWidth;
            InspectorHeight = SelectedItem.CanvasHeight;
            InspectorOpacityPercent = SelectedItem.OpacityPercent;
            InspectorX = SelectedItem.CanvasX;
            InspectorY = SelectedItem.CanvasY;
            InspectorLabelText = SelectedItem.LabelText;
            InspectorVisible = SelectedItem.Visible;
            RefreshInspectorSwatches();
        }
        finally
        {
            _isSyncingInspector = false;
        }
    }

    private void RefreshGlobalColorSwatch()
    {
        var color = _schemeService.ResolveColor(_clientSchemeDocument, GlobalFontColorText)
            ?? new HudColor(235, 226, 202, 255);
        GlobalFontColorSwatchBrush = CreateFrozenSwatch(color);
    }

    private void RefreshInspectorSwatches()
    {
        var bg = _schemeService.ResolveColor(_clientSchemeDocument, InspectorBgColor);
        InspectorBgSwatchBrush = bg is not null
            ? CreateFrozenSwatch(bg.Value)
            : Brushes.Transparent;

        var fg = _schemeService.ResolveColor(_clientSchemeDocument, InspectorFgColor)
            ?? new HudColor(235, 226, 202, 255);
        InspectorFgSwatchBrush = CreateFrozenSwatch(fg);
    }

    private static Brush CreateFrozenSwatch(HudColor color)
    {
        var brush = new SolidColorBrush(Color.FromArgb(color.A, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    private void CommitInspectorUndoIfChanged()
    {
        if (SelectedItem is null || _inspectorBaseline is null)
        {
            return;
        }

        var current = SelectedItem.CaptureSnapshot();
        if (Equals(_inspectorBaseline, current))
        {
            return;
        }

        var item = SelectedItem;
        var before = _inspectorBaseline;
        _inspectorBaseline = current;

        _undoRedoService.RecordExecuted(
            new ModifyHudElementAction(
                $"Editar {item.DisplayName}",
                item,
                before,
                current,
                () =>
                {
                    item.UpdateCanvasVisibility(ShowHiddenElements);
                    SyncInspectorFromSelection();
                    MarkDirty();
                }));
    }

    private void MarkDirty()
    {
        HasUnsavedChanges = true;
    }
}
