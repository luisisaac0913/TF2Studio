using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using TF2Studio.Application.Interfaces;
using TF2Studio.Application.Layout;
using TF2Studio.Application.UseCases;
using TF2Studio.App.Behaviors;
using TF2Studio.App.Services;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Localization;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Models.Parsing;

namespace TF2Studio.App.ViewModels;

public sealed record HudAspectRatioOption(string Label, HudAspectRatio Ratio);

/// <summary>
/// ViewModel principal de la Pantalla 2 — Editor Visual de HUD.
/// </summary>
public sealed partial class HudWorkspaceViewModel : ObservableObject, IDisposable
{
    private readonly IHudScreenService _hudScreenService;
    private readonly ClientSchemeService _schemeService;
    private readonly Tf2FontRegistryService _fontRegistry;
    private readonly Tf2TextureCacheService _textureCache;
    private readonly Tf2LocalizationService _localizationService;
    private readonly VguiLayoutResolver _layoutResolver;
    private readonly IUndoRedoService _undoRedoService;
    private readonly IDialogService _dialogService;
    private readonly IFilePickerService _filePickerService;
    private readonly IFolderPickerService _folderPickerService;
    private readonly IThemeService _themeService;
    private readonly INavigationService _navigationService;
    private readonly ITf2InstallationService _tf2InstallationService;
    private readonly LoadProjectUseCase _loadProjectUseCase;
    private readonly IProjectRepository _projectRepository;
    private readonly Tf2AudioAssetService _audioAssetService;
    private readonly TransparentViewmodelService _transparentViewmodelService;
    private readonly HudCrosshairService _hudCrosshairService;
    private readonly HudAnimationsService _hudAnimationsService;
    private readonly MenuBackgroundService _menuBackgroundService;
    private readonly StartupAndMusicService _startupAndMusicService;
    private readonly IImageDecodeService _imageDecodeService;
    private readonly Tf2CfgGeneratorService _cfgGeneratorService;
    private readonly IAudioPreviewService _audioPreviewService;
    private readonly ILogger<HudWorkspaceViewModel> _logger;

    private readonly HudCanvasViewportState _viewportState = new();
    private readonly WorkspaceResponsiveState _responsiveState = new();
    private readonly Dictionary<HudCanvasItemViewModel, HudElementSnapshot> _batchMoveStartSnapshots = [];
    private readonly Dictionary<HudCanvasItemViewModel, HudElementSnapshot> _topBarLiveDragStartSnapshots = [];
    private readonly Dictionary<HudCanvasItemViewModel, HudElementSnapshot> _inspectorPairedBaselines = [];
    private readonly Dictionary<HudVisualElement, HudCanvasItemViewModel> _nestedChildVmCache = [];
    private readonly List<HudDiagnosticNotice> _projectDiagnostics = [];
    private HudScreenDocument? _activeScreenDocument;
    private VdfDocument? _clientSchemeDocument;
    private bool _isSyncingInspector;
    private bool _isSyncingExtrasState;
    private bool _isSyncingTopBarLive;
    private bool _isRefreshingLayerItems;
    private bool _isSyncingNestedChildren;
    private double _lastLiveTopBarX;
    private double _lastLiveTopBarY;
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
    [NotifyCanExecuteChangedFor(nameof(InstallToTf2DirectCommand))]
    private bool _isInstallingToTf2;

    [ObservableProperty]
    private int _installProgressPercentage;

    [ObservableProperty]
    private string _installProgressStage = string.Empty;

    [ObservableProperty]
    private bool _hasUnsavedChanges;

    [ObservableProperty]
    private bool _isLeftPanelCollapsed;

    [ObservableProperty]
    private bool _isRightPanelCollapsed;

    [ObservableProperty]
    private double _viewportWidth = 1280.0;

    [ObservableProperty]
    private bool _isCompactHeader;

    [ObservableProperty]
    private bool _showHiddenElements;

    [ObservableProperty]
    private bool _showUserHiddenElements;

    [ObservableProperty]
    private bool _showContextualOverlays;

    [ObservableProperty]
    private bool _isMinmodePreview;

    [ObservableProperty]
    private bool _snapToGuidesEnabled = true;

    [ObservableProperty]
    private bool _autoAnchorByZoneEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveCanvasWidth))]
    [NotifyPropertyChangedFor(nameof(ActiveCanvasHeight))]
    private HudAspectRatio _selectedAspectRatio = HudAspectRatio.Ratio16x9;

    [ObservableProperty]
    private bool _isMarqueeVisible;

    [ObservableProperty]
    private double _marqueeX;

    [ObservableProperty]
    private double _marqueeY;

    [ObservableProperty]
    private double _marqueeWidth;

    [ObservableProperty]
    private double _marqueeHeight;

    [ObservableProperty]
    private string _layerSearchText = string.Empty;

    [ObservableProperty]
    private string _treeSearchText = string.Empty;

    [ObservableProperty]
    private bool _isTf2Configured;

    [ObservableProperty]
    private string _tf2InstallButtonTooltip = "Instalar HUD directamente en tf/custom/";

    [ObservableProperty]
    private bool _transparentViewmodelsEnabled;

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
    private HudHorizontalAnchor _inspectorHorizontalAnchor = HudHorizontalAnchor.Left;

    [ObservableProperty]
    private HudVerticalAnchor _inspectorVerticalAnchor = HudVerticalAnchor.Top;

    [ObservableProperty]
    private double _inspectorAnchorOffsetX;

    [ObservableProperty]
    private double _inspectorAnchorOffsetY;

    [ObservableProperty]
    private string _inspectorXPosExpression = "0";

    [ObservableProperty]
    private string _inspectorYPosExpression = "0";

    [ObservableProperty]
    private bool _inspectorIsFullWidth;

    [ObservableProperty]
    private bool _inspectorIsFullHeight;

    [ObservableProperty]
    private string _inspectorWideExpression = "80";

    [ObservableProperty]
    private string _inspectorTallExpression = "32";

    public const string NoneSiblingOption = "(Ninguno)";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPinToSibling))]
    [NotifyCanExecuteChangedFor(nameof(ClearPinToSiblingCommand))]
    private string _inspectorPinToSibling = NoneSiblingOption;

    [ObservableProperty]
    private string _inspectorPinToSiblingCorner = "0";

    [ObservableProperty]
    private string _inspectorPinCornerToSibling = "0";

    [ObservableProperty]
    private bool _hasSelectedItemOutOfBoundsNotice;

    [ObservableProperty]
    private string _selectedItemOutOfBoundsNotice = string.Empty;

    [ObservableProperty]
    private string _inspectorLabelText = string.Empty;

    [ObservableProperty]
    private bool _inspectorVisible = true;

    [ObservableProperty]
    private string _inspectorActionCommand = string.Empty;

    [ObservableProperty]
    private string _inspectorImagePath = string.Empty;

    [ObservableProperty]
    private int _selectedImageFitModeIndex;

    public IReadOnlyList<string> AvailableImageFitModes { get; } =
    [
        "Llenar contenedor (Estirar)",
        "Ajustar manteniendo proporción (Centrado)",
        "Tamaño original (Sin estirar)"
    ];

    [ObservableProperty]
    private string _inspectorDefaultBgColor = string.Empty;

    [ObservableProperty]
    private string _inspectorArmedBgColor = string.Empty;

    [ObservableProperty]
    private string _inspectorDepressedBgColor = string.Empty;

    [ObservableProperty]
    private string _inspectorDefaultFgColor = string.Empty;

    [ObservableProperty]
    private string _inspectorArmedFgColor = string.Empty;

    [ObservableProperty]
    private string _inspectorDepressedFgColor = string.Empty;

    [ObservableProperty]
    private string _inspectorImageDrawColor = string.Empty;

    [ObservableProperty]
    private string _inspectorImageArmedColor = string.Empty;

    [ObservableProperty]
    private string _inspectorBorder = string.Empty;

    [ObservableProperty]
    private string _inspectorBorderDefault = string.Empty;

    [ObservableProperty]
    private string _inspectorBorderArmed = string.Empty;

    [ObservableProperty]
    private string _inspectorPaintBackgroundType = string.Empty;

    [ObservableProperty]
    private Brush _inspectorDefaultBgSwatchBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _inspectorArmedBgSwatchBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _inspectorDepressedBgSwatchBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _inspectorDefaultFgSwatchBrush = Brushes.White;

    [ObservableProperty]
    private Brush _inspectorArmedFgSwatchBrush = Brushes.White;

    [ObservableProperty]
    private Brush _inspectorDepressedFgSwatchBrush = Brushes.White;

    [ObservableProperty]
    private Brush _inspectorImageDrawSwatchBrush = Brushes.White;

    [ObservableProperty]
    private Brush _inspectorImageArmedSwatchBrush = Brushes.White;

    [ObservableProperty]
    private HudCanvasItemViewModel? _hoveredElement;

    [ObservableProperty]
    private bool _hasSelectionOverlay;

    [ObservableProperty]
    private double _selectionOverlayX;

    [ObservableProperty]
    private double _selectionOverlayY;

    [ObservableProperty]
    private double _selectionOverlayWidth;

    [ObservableProperty]
    private double _selectionOverlayHeight;

    [ObservableProperty]
    private string _selectionOverlayLabel = string.Empty;

    [ObservableProperty]
    private double _selectionLabelX;

    [ObservableProperty]
    private double _selectionLabelY;

    [ObservableProperty]
    private bool _hasSelectedParentOutline;

    [ObservableProperty]
    private double _selectedParentX;

    [ObservableProperty]
    private double _selectedParentY;

    [ObservableProperty]
    private double _selectedParentWidth;

    [ObservableProperty]
    private double _selectedParentHeight;

    [ObservableProperty]
    private bool _hasHoverOverlay;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRelatedScreenOverlay))]
    private bool _showRelatedScreenOutlines;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRelatedScreenOverlay))]
    [NotifyPropertyChangedFor(nameof(ShowSelectionOverlayLabel))]
    [NotifyPropertyChangedFor(nameof(ShowIdleOverlayTags))]
    private bool _isDraggingCanvasElement;

    public ObservableCollection<HudRelatedScreenGhostOutline> RelatedScreenOutlines { get; } = [];
    public ObservableCollection<HudScreenGuideOutline> ScreenContextualGuides { get; } = [];
    public ObservableCollection<HudCanvasItemViewModel> CanvasInteractiveOverlayChildren { get; } = [];
    public bool HasScreenContextualGuides => ScreenContextualGuides.Count > 0;
    public bool HasRelatedScreens => HudRelatedScreensOverlayService.HasRelatedScreens(ActiveScreenRelativePath);
    public string RelatedScreensTooltip => HudRelatedScreensOverlayService.BuildTooltipDescription(ActiveScreenRelativePath);
    public bool ShowRelatedScreenOverlay =>
        HasRelatedScreens && (ShowRelatedScreenOutlines || IsDraggingCanvasElement) && RelatedScreenOutlines.Count > 0;
    public bool ShowSelectionOverlayLabel => HasSelectionOverlay && !IsDraggingCanvasElement;
    public bool ShowIdleOverlayTags => !HasSelectedItem && !IsDraggingCanvasElement;
    public bool IsCurrentScreenAnnotatedMenu => IsAnnotatedMenuPath(ActiveScreenRelativePath);
    public bool IsSelectedNestedChildMovable => SelectedItem is { Model.IsNestedChild: true, CanMoveOrResize: true } && HasSelectionOverlay;
    public string InspectorPositionXLabel => SelectedItem?.HasParentContainer == true ? "Posición X (local)" : "Posición X";
    public string InspectorPositionYLabel => SelectedItem?.HasParentContainer == true ? "Posición Y (local)" : "Posición Y";

    [ObservableProperty]
    private double _hoverOverlayX;

    [ObservableProperty]
    private double _hoverOverlayY;

    [ObservableProperty]
    private double _hoverOverlayWidth;

    [ObservableProperty]
    private double _hoverOverlayHeight;

    [ObservableProperty]
    private string _hoverOverlayLabel = string.Empty;

    [ObservableProperty]
    private double _hoverLabelX;

    [ObservableProperty]
    private double _hoverLabelY;

    private HudCanvasItemViewModel? _watchedOverlaySelectedItem;
    private HudVisualElement? _clipboardSourceElement;
    private int _clipboardPasteCount;
    private HudControlCapabilities? _selectedCapabilities;

    public event Action<bool>? GlobalSettingsCloseRequested;

    // Propiedades dedicadas Killfeed (HudDeathNotice)
    [ObservableProperty]
    private int _killfeedMaxNotices = 4;

    [ObservableProperty]
    private int _killfeedLineHeight = 16;

    [ObservableProperty]
    private int _killfeedLineSpacing = 4;

    [ObservableProperty]
    private int _killfeedCornerGap = 3;

    [ObservableProperty]
    private bool _killfeedRightJustify = true;

    [ObservableProperty]
    private string _killfeedBaseBgColor = "46 43 42 220";

    [ObservableProperty]
    private string _killfeedLocalBgColor = "245 229 196 200";

    [ObservableProperty]
    private string _killfeedTeamBlueColor = "HUDBlueTeamSolid";

    [ObservableProperty]
    private string _killfeedTeamRedColor = "HUDRedTeamSolid";

    // Propiedades dedicadas Números de daño (CDamageAccountPanel)
    [ObservableProperty]
    private string _damagePositiveColor = "0 255 0 255";

    [ObservableProperty]
    private string _damageNegativeColor = "255 0 0 255";

    [ObservableProperty]
    private string _damageFont = "HudFontSmall";

    [ObservableProperty]
    private string _damageFontBig = "HudFontMedium";

    [ObservableProperty]
    private string _damageLifetime = "1.5";

    [ObservableProperty]
    private string _damageTextX = "0";

    [ObservableProperty]
    private string _damageTextY = "0";

    [ObservableProperty]
    private string _damageEndY = "0";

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
        IProjectRepository projectRepository,
        Tf2AudioAssetService audioAssetService,
        TransparentViewmodelService transparentViewmodelService,
        HudCrosshairService hudCrosshairService,
        HudAnimationsService hudAnimationsService,
        MenuBackgroundService menuBackgroundService,
        StartupAndMusicService startupAndMusicService,
        IImageDecodeService imageDecodeService,
        Tf2CfgGeneratorService cfgGeneratorService,
        IAudioPreviewService audioPreviewService,
        Tf2FontRegistryService fontRegistry,
        Tf2TextureCacheService textureCache,
        Tf2LocalizationService localizationService,
        ILogger<HudWorkspaceViewModel> logger)
    {
        Project = project;
        _hudScreenService = hudScreenService;
        _schemeService = schemeService;
        _fontRegistry = fontRegistry;
        _textureCache = textureCache;
        _localizationService = localizationService;
        _layoutResolver = layoutResolver;
        _undoRedoService = undoRedoService;
        _dialogService = dialogService;
        _filePickerService = filePickerService;
        _folderPickerService = folderPickerService;
        _themeService = themeService;
        _navigationService = navigationService;
        _tf2InstallationService = tf2InstallationService;
        _loadProjectUseCase = loadProjectUseCase;
        _projectRepository = projectRepository;
        _audioAssetService = audioAssetService;
        _transparentViewmodelService = transparentViewmodelService;
        _hudCrosshairService = hudCrosshairService;
        _hudAnimationsService = hudAnimationsService;
        _menuBackgroundService = menuBackgroundService;
        _startupAndMusicService = startupAndMusicService;
        _imageDecodeService = imageDecodeService;
        _cfgGeneratorService = cfgGeneratorService;
        _audioPreviewService = audioPreviewService;
        _logger = logger;

        _isSyncingExtrasState = true;
        _transparentViewmodelsEnabled = project.Extras?.Visual.TransparentViewmodelsEnabled ?? false;
        _isSyncingExtrasState = false;

        _undoRedoService.StateChanged += (_, _) =>
        {
            UndoCommand.NotifyCanExecuteChanged();
            RedoCommand.NotifyCanExecuteChanged();
        };

        InspectorFontSelector = new CustomFontSelectorState(
            FontPickerTargetMode.SchemeStyleKey,
            _schemeService,
            () => _clientSchemeDocument,
            () => InspectorFont,
            committedStyle =>
            {
                if (!string.Equals(InspectorFont, committedStyle, StringComparison.Ordinal))
                {
                    InspectorFont = committedStyle;
                }
            },
            schemeModified =>
            {
                if (schemeModified && _clientSchemeDocument is not null)
                {
                    if (SelectedItem is not null)
                    {
                        EnsureMedicLabelBoundsFitFont(SelectedItem);
                        SelectedItem.UpdateScheme(_clientSchemeDocument);
                        SyncContainerLayoutAndRefresh(SelectedItem);
                    }

                    _ = PersistAndPropagateClientSchemeAsync();
                }
            });

        GlobalFontSelector = new CustomFontSelectorState(
            FontPickerTargetMode.FontFamilyName,
            _schemeService,
            () => _clientSchemeDocument,
            () => GlobalFontFamily,
            committedFamily =>
            {
                if (!string.Equals(GlobalFontFamily, committedFamily, StringComparison.Ordinal))
                {
                    GlobalFontFamily = committedFamily;
                }
            },
            schemeModified =>
            {
                if (schemeModified && _clientSchemeDocument is not null)
                {
                    _ = PersistAndPropagateClientSchemeAsync();
                }
            });

        UpdateThemeProperties(_themeService.CurrentTheme);
        _themeService.ThemeChanged += OnThemeChanged;

        BuildProjectTree();
        _ = InitializeEditorAsync();
    }

    public string ActiveThemeLabel => IsLightTheme ? "Tema claro" : "Tema oscuro";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveThemeLabel))]
    private bool _isLightTheme;

    [ObservableProperty]
    private bool _isSelectionToolActive = true;

    public StudioProject Project { get; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDiagnosticsBannerVisible))]
    private bool _hasDiagnosticNotices;

    [ObservableProperty]
    private ImageSource? _mainMenuBackdropImageSource;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDiagnosticsBannerVisible))]
    private bool _isDiagnosticsDismissed;

    [ObservableProperty]
    private bool _areDiagnosticsDetailsExpanded;

    [ObservableProperty]
    private string _diagnosticBannerSummary = string.Empty;

    [ObservableProperty]
    private string _diagnosticCountBadge = string.Empty;

    public bool IsDiagnosticsBannerVisible => HasDiagnosticNotices && !IsDiagnosticsDismissed;

    public ObservableCollection<HudDiagnosticNotice> DiagnosticNotices { get; } = [];
    public ObservableCollection<HudTreeNodeViewModel> ProjectTreeRoots { get; } = [];
    public ObservableCollection<HudCanvasItemViewModel> CanvasItems { get; } = [];
    public ObservableCollection<HudCanvasItemViewModel> LayerItems { get; } = [];
    public ObservableCollection<HudCanvasItemViewModel> InspectorChildElements { get; } = [];
    public ObservableCollection<HudBreadcrumbItem> BreadcrumbPath { get; } = [];
    public ObservableCollection<HudCanvasItemViewModel> SelectedItems { get; } = [];
    public ObservableCollection<SnapGuideLine> ActiveSnapLines { get; } = [];
    public CustomFontSelectorState InspectorFontSelector { get; }
    public CustomFontSelectorState GlobalFontSelector { get; }
    public ObservableCollection<string> AvailableFonts => InspectorFontSelector.PrimaryOptions;
    public ObservableCollection<string> AvailableGlobalFontFamilies => GlobalFontSelector.PrimaryOptions;
    public ObservableCollection<string> AvailableBorders { get; } = [];
    public ObservableCollection<string> AvailableSiblingTargets { get; } = [];

    public IReadOnlyList<HudHorizontalAnchorOption> HorizontalAnchorOptions { get; } =
    [
        new("Izquierda", HudHorizontalAnchor.Left),
        new("Centro (c-)", HudHorizontalAnchor.Center),
        new("Derecha (r)", HudHorizontalAnchor.Right)
    ];

    public IReadOnlyList<HudVerticalAnchorOption> VerticalAnchorOptions { get; } =
    [
        new("Arriba", HudVerticalAnchor.Top),
        new("Centro (c-)", HudVerticalAnchor.Center),
        new("Abajo (r)", HudVerticalAnchor.Bottom)
    ];

    public IReadOnlyList<HudPinCornerOption> PinCornerOptions { get; } =
    [
        new("0 · Sup. izq.", "0"),
        new("1 · Sup. der.", "1"),
        new("2 · Inf. izq.", "2"),
        new("3 · Inf. der.", "3"),
        new("4 · Centro sup.", "4"),
        new("5 · Centro der.", "5"),
        new("6 · Centro inf.", "6"),
        new("7 · Centro izq.", "7"),
        new("8 · Centro", "8")
    ];

    public IReadOnlyList<HudAspectRatioOption> AspectRatioOptions { get; } =
    [
        new("16:9 (854×480)", HudAspectRatio.Ratio16x9),
        new("16:10 (768×480)", HudAspectRatio.Ratio16x10),
        new("4:3 (640×480)", HudAspectRatio.Ratio4x3)
    ];

    public double ActiveCanvasWidth => VguiLayoutResolver.GetCanvasWidth(SelectedAspectRatio);
    public double ActiveCanvasHeight => VguiLayoutResolver.DefaultCanvasHeight;

    public HudCanvasItemViewModel? SelectedLayerItem
    {
        get => SelectedItem;
        set
        {
            var resolved = HudPreviewVisibilityPolicy.ResolveLayerSelectionUpdate(
                SelectedItem,
                value,
                _isRefreshingLayerItems);
            if (resolved is not null && !ReferenceEquals(SelectedItem, resolved))
            {
                CommitInspectorUndoIfChanged();
                SelectedItem = resolved;
            }
        }
    }

    public bool HasSelectedItem => SelectedItem is not null;
    public bool HasPinToSibling =>
        !string.IsNullOrWhiteSpace(InspectorPinToSibling) &&
        !string.Equals(InspectorPinToSibling.Trim(), NoneSiblingOption, StringComparison.OrdinalIgnoreCase);
    public bool HasInspectorChildElements => InspectorChildElements.Count > 0;
    public bool HasBreadcrumbNavigation =>
        SelectedItem is not null &&
        (SelectedItem.Model.IsNestedChild || !string.IsNullOrWhiteSpace(SelectedItem.Model.ParentContainerId));
    public string SelectedCategoryDisplayName => _selectedCapabilities?.CategoryDisplayName ?? string.Empty;
    public bool InspectorSupportsText => _selectedCapabilities?.SupportsText == true;
    public bool InspectorSupportsFont => _selectedCapabilities?.SupportsFont == true;
    public bool InspectorSupportsImage => _selectedCapabilities?.SupportsImage == true;
    public bool InspectorSupportsButtonStates => _selectedCapabilities?.SupportsButtonStates == true;
    public bool InspectorSupportsButtonImageColors => _selectedCapabilities?.SupportsButtonImageColors == true;
    public bool InspectorSupportsImageDrawColor => InspectorSupportsButtonImageColors || InspectorSupportsImage;
    public bool InspectorSupportsBackgroundColor => _selectedCapabilities?.SupportsBackgroundColor == true;
    public bool InspectorSupportsForegroundColor => _selectedCapabilities?.SupportsForegroundColor == true;
    public bool InspectorSupportsBorder => _selectedCapabilities?.SupportsBorder == true;
    public bool InspectorSupportsPaintBackgroundType => _selectedCapabilities?.SupportsPaintBackgroundType == true;
    public bool CanMaterializeInheritedBlock => SelectedItem?.Model.IsInheritedFromBase == true;
    public bool CanMaterializeSubImage => SelectedItem?.Model.CanMaterializeSubImage == true;
    public bool HasMultipleSelectedItems => SelectedItems.Count > 1;
    public string SelectionCountLabel => $"{SelectedItems.Count} seleccionados";
    public IReadOnlyList<Tf2MenuActionOption> AvailableMenuActions => Tf2MenuActionCatalog.All;
    public bool IsMainMenuScreenActive =>
        string.Equals(_activeScreenDocument?.ScreenId, "main_menu", StringComparison.OrdinalIgnoreCase);
    public bool IsModeSelectorScreenActive =>
        string.Equals(_activeScreenDocument?.ScreenId, "mode_selector", StringComparison.OrdinalIgnoreCase);
    public bool IsActionButtonSelected =>
        SelectedItem is not null &&
        (SelectedItem.Model.Kind == HudElementKind.ActionButton ||
         (IsMainMenuScreenActive && SelectedItem.Model.ControlName.Contains("Button", StringComparison.OrdinalIgnoreCase)));
    public bool IsKillfeedSelected => SelectedItem?.Model.IsKillfeedPanel == true;
    public bool IsDamageAccountSelected => SelectedItem?.Model.IsDamageAccountPanel == true;
    public bool IsSelectedItemPositionLocked => SelectedItem?.IsPositionLocked == true;
    public string SelectedItemPositionLockedNotice => MatchmakingTopBarSync.GetLockedNotice(SelectedItem?.Model);
    public string SelectedItemPositionSyncNotice => MatchmakingTopBarSync.GetSyncNotice(SelectedItem?.Model);
    public bool HasSelectedItemPositionSyncNotice => !string.IsNullOrEmpty(SelectedItemPositionSyncNotice);
    public bool CanUndo => _undoRedoService.CanUndo;
    public bool CanRedo => _undoRedoService.CanRedo;
    public double CanvasZoomScale => _viewportState.ZoomScale;
    public string CanvasZoomText => $"{_viewportState.ZoomPercent}%";
    public double CanvasPanX => _viewportState.PanX;
    public double CanvasPanY => _viewportState.PanY;

    partial void OnShowHiddenElementsChanged(bool value)
    {
        RefreshAllCanvasVisibilities();
    }

    partial void OnShowUserHiddenElementsChanged(bool value)
    {
        RefreshAllCanvasVisibilities();
    }

    partial void OnShowContextualOverlaysChanged(bool value)
    {
        RefreshAllCanvasVisibilities();
    }

    partial void OnLayerSearchTextChanged(string value)
    {
        RefreshLayerItems();
        RefreshFloatingCanvasBadgesSuppression();
    }

    partial void OnTreeSearchTextChanged(string value)
    {
        BuildProjectTree();
    }

    partial void OnIsMinmodePreviewChanged(bool value)
    {
        CommitInspectorUndoIfChanged();
        ActiveSnapLines.Clear();
        if (_activeScreenDocument is null)
        {
            return;
        }

        _hudScreenService.ResolveLayoutForMode(_activeScreenDocument, value);
        foreach (var item in CanvasItems)
        {
            item.SyncFromModel(value);
        }

        foreach (var childVm in _nestedChildVmCache.Values)
        {
            childVm.SyncFromModel(value);
        }

        RefreshTopBarDynamicPreviewPositions();
        RefreshTopBarLiveAnchors();
        RefreshAllCanvasVisibilities();
        if (_activeScreenDocument is not null)
        {
            _ = RefreshScreenContextualGuidesAsync(_activeScreenDocument);
        }
        RefreshAspectOutOfBoundsIndicators();
        SyncInspectorFromSelection();
        RefreshSelectionOverlay();
        RefreshHoverOverlay();
        if (HasRelatedScreens)
        {
            _ = RefreshRelatedScreenOutlinesAsync();
        }
        StatusMessage = value
            ? "Vista previa: Modo compacto (cl_hud_minmode 1)."
            : "Vista previa: Modo normal.";
    }

    partial void OnSnapToGuidesEnabledChanged(bool value)
    {
        if (!value)
        {
            ActiveSnapLines.Clear();
        }
    }

    partial void OnSelectedAspectRatioChanged(HudAspectRatio value)
    {
        CommitInspectorUndoIfChanged();
        ActiveSnapLines.Clear();
        _layoutResolver.SetAspectRatio(value);

        if (_activeScreenDocument is not null)
        {
            _hudScreenService.ResolveLayoutForMode(_activeScreenDocument, IsMinmodePreview);
            foreach (var item in CanvasItems)
            {
                item.SyncFromModel(IsMinmodePreview);
            }

            foreach (var childVm in _nestedChildVmCache.Values)
            {
                childVm.SyncFromModel(IsMinmodePreview);
            }

            RefreshTopBarDynamicPreviewPositions();
            RefreshTopBarLiveAnchors();
            RefreshAllCanvasVisibilities();
            RefreshAspectOutOfBoundsIndicators();
            SyncInspectorFromSelection();
            RefreshSelectionOverlay();
            RefreshHoverOverlay();
            if (HasRelatedScreens)
            {
                _ = RefreshRelatedScreenOutlinesAsync();
            }
        }

        StatusMessage = $"Vista previa ajustada a {(int)ActiveCanvasWidth}×{(int)ActiveCanvasHeight}.";
    }

    partial void OnTransparentViewmodelsEnabledChanged(bool value)
    {
        if (_isSyncingExtrasState)
        {
            return;
        }

        _ = ToggleTransparentViewmodelsAsync(value);
    }

    partial void OnSelectedItemChanged(HudCanvasItemViewModel? oldValue, HudCanvasItemViewModel? newValue)
    {
        if (newValue is null)
        {
            ClearMultiSelectionState();
        }
        else if (!SelectedItems.Contains(newValue))
        {
            SetSingleSelection(newValue);
        }

        SyncInspectorFromSelection();
        RefreshAllCanvasVisibilities();

        OnPropertyChanged(nameof(HasSelectedItem));
        OnPropertyChanged(nameof(ShowIdleOverlayTags));
        OnPropertyChanged(nameof(SelectedLayerItem));
        OnPropertyChanged(nameof(IsActionButtonSelected));
        OnPropertyChanged(nameof(IsKillfeedSelected));
        OnPropertyChanged(nameof(IsDamageAccountSelected));
        OnPropertyChanged(nameof(IsSelectedItemPositionLocked));
        OnPropertyChanged(nameof(SelectedItemPositionLockedNotice));
        OnPropertyChanged(nameof(SelectedItemPositionSyncNotice));
        OnPropertyChanged(nameof(HasSelectedItemPositionSyncNotice));
        OnPropertyChanged(nameof(IsSelectedNestedChildMovable));
        OnPropertyChanged(nameof(InspectorPositionXLabel));
        OnPropertyChanged(nameof(InspectorPositionYLabel));
        OnPropertyChanged(nameof(CanMaterializeInheritedBlock));
        OnPropertyChanged(nameof(CanMaterializeSubImage));
        OnPropertyChanged(nameof(HasBreadcrumbNavigation));
        DeleteSelectedElementCommand.NotifyCanExecuteChanged();
        CopySelectedElementCommand.NotifyCanExecuteChanged();
        DuplicateSelectedElementCommand.NotifyCanExecuteChanged();
        PasteElementCommand.NotifyCanExecuteChanged();
        ClearPinToSiblingCommand.NotifyCanExecuteChanged();

        if (_watchedOverlaySelectedItem is not null && !CanvasItems.Contains(_watchedOverlaySelectedItem))
        {
            _watchedOverlaySelectedItem.PropertyChanged -= OnWatchedSelectedOverlayItemPropertyChanged;
        }

        _watchedOverlaySelectedItem = newValue;
        if (_watchedOverlaySelectedItem is not null && !CanvasItems.Contains(_watchedOverlaySelectedItem))
        {
            _watchedOverlaySelectedItem.PropertyChanged += OnWatchedSelectedOverlayItemPropertyChanged;
        }

        RefreshSelectionOverlay();
        RefreshHoverOverlay();
    }

    partial void OnHoveredElementChanged(HudCanvasItemViewModel? value) => RefreshHoverOverlay();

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

        if (SelectedItem.Model.IsKillfeedPanel)
        {
            SelectedItem.Model.BaseBackgroundColorRaw = clean;
            SelectedItem.Model.SpecialPropertiesModifiedByUser = true;
            HudScreenParser.PopulateSpecialPreviewSubElements(SelectedItem.Model);
            SelectedItem.RefreshPreviewSubElements();
        }

        SelectedItem.RefreshVisualBrushesAndFont();
        RefreshNestedAncestorPreview(SelectedItem);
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
        SelectedItem.Model.SpecialTextOrFontModifiedByUser = true;
        if (SelectedItem.Model.IsDamageAccountPanel)
        {
            SelectedItem.Model.NegativeColorRaw = SelectedItem.Model.FgColorRaw;
            SelectedItem.Model.SpecialPropertiesModifiedByUser = true;
            _isSyncingInspector = true;
            DamageNegativeColor = SelectedItem.Model.NegativeColorRaw ?? string.Empty;
            _isSyncingInspector = false;
            HudScreenParser.PopulateSpecialPreviewSubElements(SelectedItem.Model);
            SelectedItem.RefreshPreviewSubElements();
        }
        else if (HudScreenParser.IsSpecialPreviewControl(SelectedItem.Model))
        {
            HudScreenParser.PopulateSpecialPreviewSubElements(SelectedItem.Model);
            SelectedItem.RefreshPreviewSubElements();
        }

        SelectedItem.RefreshVisualBrushesAndFont();
        RefreshNestedAncestorPreview(SelectedItem);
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
        SelectedItem.Model.SpecialTextOrFontModifiedByUser = true;
        if (SelectedItem.Model.IsKillfeedPanel)
        {
            SelectedItem.Model.SpecialPropertiesModifiedByUser = true;
            HudScreenParser.PopulateSpecialPreviewSubElements(SelectedItem.Model);
            SelectedItem.RefreshPreviewSubElements();
        }
        else if (SelectedItem.Model.IsDamageAccountPanel)
        {
            SelectedItem.Model.DeltaItemFontBig = SelectedItem.Model.Font;
            SelectedItem.Model.SpecialPropertiesModifiedByUser = true;
            _isSyncingInspector = true;
            DamageFontBig = SelectedItem.Model.DeltaItemFontBig ?? string.Empty;
            _isSyncingInspector = false;
            HudScreenParser.PopulateSpecialPreviewSubElements(SelectedItem.Model);
            SelectedItem.RefreshPreviewSubElements();
        }
        else if (HudScreenParser.IsSpecialPreviewControl(SelectedItem.Model))
        {
            HudScreenParser.PopulateSpecialPreviewSubElements(SelectedItem.Model);
            SelectedItem.RefreshPreviewSubElements();
        }

        EnsureMedicLabelBoundsFitFont(SelectedItem);
        SelectedItem.RefreshVisualBrushesAndFont();
        SyncContainerLayoutAndRefresh(SelectedItem);
        RefreshNestedAncestorPreview(SelectedItem);
        MarkDirty();
    }

    private void EnsureMedicLabelBoundsFitFont(HudCanvasItemViewModel item)
    {
        if (!HudScreenParser.IsMedicChargeLabel(item.Model))
        {
            return;
        }

        var fontMeta = _schemeService.ResolveFontMetadata(_clientSchemeDocument, item.Font);
        if (HudScreenParser.EnsureMedicLabelFitsFontHeight(item.Model, fontMeta.ApproximatePixelSize, _layoutResolver))
        {
            item.SyncFromModel(IsMinmodePreview);
            if (ReferenceEquals(item, SelectedItem))
            {
                _isSyncingInspector = true;
                InspectorWidth = item.CanvasWidth;
                InspectorHeight = item.CanvasHeight;
                SyncInspectorAnchorFieldsCore(item);
                _isSyncingInspector = false;
            }
        }
    }

    partial void OnKillfeedMaxNoticesChanged(int value) => ApplyKillfeedChange(m => m.MaxDeathNotices = Math.Clamp(value, 1, 20));
    partial void OnKillfeedLineHeightChanged(int value) => ApplyKillfeedChange(m => m.LineHeight = Math.Clamp(value, 8, 64));
    partial void OnKillfeedLineSpacingChanged(int value) => ApplyKillfeedChange(m => m.LineSpacing = Math.Clamp(value, 0, 32));
    partial void OnKillfeedCornerGapChanged(int value) => ApplyKillfeedChange(m => m.CornerGap = Math.Clamp(value, 0, 24));
    partial void OnKillfeedRightJustifyChanged(bool value) => ApplyKillfeedChange(m => m.RightJustify = value);

    partial void OnKillfeedBaseBgColorChanged(string value) =>
        ApplyKillfeedChange(m =>
        {
            m.BaseBackgroundColorRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            m.BgColorRaw = m.BaseBackgroundColorRaw;
        });

    partial void OnKillfeedLocalBgColorChanged(string value) =>
        ApplyKillfeedChange(m => m.LocalBackgroundColorRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim());

    partial void OnKillfeedTeamBlueColorChanged(string value) =>
        ApplyKillfeedChange(m => m.TeamBlueColorRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim());

    partial void OnKillfeedTeamRedColorChanged(string value) =>
        ApplyKillfeedChange(m => m.TeamRedColorRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim());

    private void ApplyKillfeedChange(Action<HudVisualElement> mutate)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.Model.IsKillfeedPanel)
        {
            return;
        }

        mutate(SelectedItem.Model);
        SelectedItem.Model.SpecialPropertiesModifiedByUser = true;
        HudScreenParser.PopulateSpecialPreviewSubElements(SelectedItem.Model);
        SelectedItem.RefreshVisualBrushesAndFont();
        SelectedItem.RefreshPreviewSubElements();
        MarkDirty();
    }

    partial void OnDamagePositiveColorChanged(string value) =>
        ApplyDamageAccountChange(m => m.PositiveColorRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim());

    partial void OnDamageNegativeColorChanged(string value) =>
        ApplyDamageAccountChange(m =>
        {
            m.NegativeColorRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            m.FgColorRaw = m.NegativeColorRaw;
        });

    partial void OnDamageFontChanged(string value)
    {
        if (string.Equals(value?.Trim(), ClientSchemeService.CustomFontOptionLabel, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ApplyDamageAccountChange(m => m.DeltaItemFont = string.IsNullOrWhiteSpace(value) ? null : value.Trim());
    }

    partial void OnDamageFontBigChanged(string value)
    {
        if (string.Equals(value?.Trim(), ClientSchemeService.CustomFontOptionLabel, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ApplyDamageAccountChange(m =>
        {
            m.DeltaItemFontBig = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            m.Font = m.DeltaItemFontBig;
        });
    }

    partial void OnDamageLifetimeChanged(string value) =>
        ApplyDamageAccountChange(m => m.DeltaLifetimeRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim());

    partial void OnDamageTextXChanged(string value) =>
        ApplyDamageAccountChange(m => m.TextXRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim());

    partial void OnDamageTextYChanged(string value) =>
        ApplyDamageAccountChange(m => m.TextYRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim());

    partial void OnDamageEndYChanged(string value) =>
        ApplyDamageAccountChange(m => m.DeltaItemEndYRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim());

    private void ApplyDamageAccountChange(Action<HudVisualElement> mutate)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.Model.IsDamageAccountPanel)
        {
            return;
        }

        mutate(SelectedItem.Model);
        SelectedItem.Model.SpecialPropertiesModifiedByUser = true;
        HudScreenParser.PopulateSpecialPreviewSubElements(SelectedItem.Model);
        SelectedItem.SyncFromModel();
        SelectedItem.RefreshVisualBrushesAndFont();
        SelectedItem.RefreshPreviewSubElements();
        MarkDirty();
    }

    partial void OnInspectorWidthChanged(double value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize)
        {
            return;
        }

        var prevW = SelectedItem.CanvasWidth;
        var prevH = SelectedItem.CanvasHeight;
        var nextW = Math.Max(10.0, value);
        if (IsFindAGamePairActive(SelectedItem) || IsQuitButtonPairActive(SelectedItem))
        {
            ApplyTopBarPairFromInspector(SelectedItem, SelectedItem.CanvasX, SelectedItem.CanvasY, nextW, SelectedItem.CanvasHeight);
            return;
        }

        if (SelectedItem.Model.IsNestedChild && HudChildBoundaryClamp.TryGetParentBounds(SelectedItem.Model, out _))
        {
            var clamped = HudChildBoundaryClamp.ClampCanvasResize(
                SelectedItem.Model,
                SelectedItem.CanvasX,
                SelectedItem.CanvasY,
                nextW,
                SelectedItem.CanvasHeight,
                ActiveCanvasWidth,
                ActiveCanvasHeight);
            nextW = clamped.Width;
            if (Math.Abs(nextW - value) > 0.05)
            {
                var prevSync = _isSyncingInspector;
                _isSyncingInspector = true;
                InspectorWidth = nextW;
                _isSyncingInspector = prevSync;
            }
        }

        SelectedItem.CanvasWidth = nextW;
        SelectedItem.CommitBoundsToModel(IsMinmodePreview, AutoAnchorByZoneEnabled);
        SyncButtonSubImageAfterResize(SelectedItem, prevW, prevH);
        SyncContainerLayoutAndRefresh(SelectedItem);
        RefreshNestedAncestorPreview(SelectedItem);
        RefreshAspectOutOfBoundsIndicators();
        SyncInspectorAnchorFieldsOnly();
        MarkDirty();
    }

    partial void OnInspectorHeightChanged(double value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize)
        {
            return;
        }

        var prevW = SelectedItem.CanvasWidth;
        var prevH = SelectedItem.CanvasHeight;
        var nextH = Math.Max(10.0, value);
        if (IsFindAGamePairActive(SelectedItem) || IsQuitButtonPairActive(SelectedItem))
        {
            ApplyTopBarPairFromInspector(SelectedItem, SelectedItem.CanvasX, SelectedItem.CanvasY, SelectedItem.CanvasWidth, nextH);
            return;
        }

        if (SelectedItem.Model.IsNestedChild && HudChildBoundaryClamp.TryGetParentBounds(SelectedItem.Model, out _))
        {
            var clamped = HudChildBoundaryClamp.ClampCanvasResize(
                SelectedItem.Model,
                SelectedItem.CanvasX,
                SelectedItem.CanvasY,
                SelectedItem.CanvasWidth,
                nextH,
                ActiveCanvasWidth,
                ActiveCanvasHeight);
            nextH = clamped.Height;
            if (Math.Abs(nextH - value) > 0.05)
            {
                var prevSync = _isSyncingInspector;
                _isSyncingInspector = true;
                InspectorHeight = nextH;
                _isSyncingInspector = prevSync;
            }
        }

        SelectedItem.CanvasHeight = nextH;
        SelectedItem.CommitBoundsToModel(IsMinmodePreview, AutoAnchorByZoneEnabled);
        SyncButtonSubImageAfterResize(SelectedItem, prevW, prevH);
        SyncContainerLayoutAndRefresh(SelectedItem);
        RefreshNestedAncestorPreview(SelectedItem);
        RefreshAspectOutOfBoundsIndicators();
        SyncInspectorAnchorFieldsOnly();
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
        SelectedItem.Model.OpacityModifiedByUser = true;
        RefreshNestedAncestorPreview(SelectedItem);
        MarkDirty();
    }

    partial void OnInspectorXChanged(double value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize)
        {
            return;
        }

        if (IsFindAGamePairActive(SelectedItem) || IsQuitButtonPairActive(SelectedItem))
        {
            var globalPairX = FromInspectorX(SelectedItem, value);
            ApplyTopBarPairFromInspector(SelectedItem, globalPairX, SelectedItem.CanvasY, SelectedItem.CanvasWidth, SelectedItem.CanvasHeight);
            return;
        }

        var nextCanvasX = FromInspectorX(SelectedItem, value);
        if (SelectedItem.Model.IsNestedChild && HudChildBoundaryClamp.TryGetParentBounds(SelectedItem.Model, out _))
        {
            var clamped = HudChildBoundaryClamp.ClampCanvasMove(
                SelectedItem.Model,
                nextCanvasX,
                SelectedItem.CanvasY,
                SelectedItem.CanvasWidth,
                SelectedItem.CanvasHeight,
                ActiveCanvasWidth,
                ActiveCanvasHeight);
            nextCanvasX = clamped.X;
            var clampedLocalX = Math.Round(clamped.X - SelectedItem.Model.ParentOffsetX, 1);
            if (Math.Abs(clampedLocalX - value) > 0.05)
            {
                var prevSync = _isSyncingInspector;
                _isSyncingInspector = true;
                InspectorX = clampedLocalX;
                _isSyncingInspector = prevSync;
            }
        }

        SelectedItem.CanvasX = nextCanvasX;
        SelectedItem.CommitBoundsToModel(IsMinmodePreview, AutoAnchorByZoneEnabled);
        SyncContainerLayoutAndRefresh(SelectedItem);
        RefreshNestedAncestorPreview(SelectedItem);
        RefreshAspectOutOfBoundsIndicators();
        SyncInspectorAnchorFieldsOnly();
        MarkDirty();
    }

    partial void OnInspectorYChanged(double value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize)
        {
            return;
        }

        if (IsFindAGamePairActive(SelectedItem) || IsQuitButtonPairActive(SelectedItem))
        {
            var globalPairY = FromInspectorY(SelectedItem, value);
            ApplyTopBarPairFromInspector(SelectedItem, SelectedItem.CanvasX, globalPairY, SelectedItem.CanvasWidth, SelectedItem.CanvasHeight);
            return;
        }

        var nextCanvasY = FromInspectorY(SelectedItem, value);
        if (SelectedItem.Model.IsNestedChild && HudChildBoundaryClamp.TryGetParentBounds(SelectedItem.Model, out _))
        {
            var clamped = HudChildBoundaryClamp.ClampCanvasMove(
                SelectedItem.Model,
                SelectedItem.CanvasX,
                nextCanvasY,
                SelectedItem.CanvasWidth,
                SelectedItem.CanvasHeight,
                ActiveCanvasWidth,
                ActiveCanvasHeight);
            nextCanvasY = clamped.Y;
            var clampedLocalY = Math.Round(clamped.Y - SelectedItem.Model.ParentOffsetY, 1);
            if (Math.Abs(clampedLocalY - value) > 0.05)
            {
                var prevSync = _isSyncingInspector;
                _isSyncingInspector = true;
                InspectorY = clampedLocalY;
                _isSyncingInspector = prevSync;
            }
        }

        SelectedItem.CanvasY = nextCanvasY;
        SelectedItem.CommitBoundsToModel(IsMinmodePreview, AutoAnchorByZoneEnabled);
        SyncContainerLayoutAndRefresh(SelectedItem);
        RefreshNestedAncestorPreview(SelectedItem);
        RefreshAspectOutOfBoundsIndicators();
        SyncInspectorAnchorFieldsOnly();
        MarkDirty();
    }

    [RelayCommand]
    private void CommitInspectorField() => CommitInspectorUndoIfChanged();

    private static double ToInspectorX(HudCanvasItemViewModel item) =>
        item.HasParentContainer ? Math.Round(item.CanvasX - item.Model.ParentOffsetX, 1) : item.CanvasX;

    private static double ToInspectorY(HudCanvasItemViewModel item) =>
        item.HasParentContainer ? Math.Round(item.CanvasY - item.Model.ParentOffsetY, 1) : item.CanvasY;

    private static double FromInspectorX(HudCanvasItemViewModel item, double value) =>
        item.HasParentContainer ? Math.Round(item.Model.ParentOffsetX + value, 1) : value;

    private static double FromInspectorY(HudCanvasItemViewModel item, double value) =>
        item.HasParentContainer ? Math.Round(item.Model.ParentOffsetY + value, 1) : value;

    partial void OnInspectorHorizontalAnchorChanged(HudHorizontalAnchor value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize)
        {
            return;
        }

        ApplyExplicitCoordinateAnchor(
            "Cambiar anclaje horizontal",
            item =>
            {
                var containerW = item.Model.ParentContainerWidth ?? ActiveCanvasWidth;
                var localX = item.CanvasX - item.Model.ParentOffsetX;
                var effectiveAnchor = HudAnchorCalculator.CanChildUseRelativeAnchors(item.Model, ActiveCanvasWidth, ActiveCanvasHeight)
                    ? value
                    : HudHorizontalAnchor.Left;
                var expr = HudAnchorCalculator.ConvertCoordinateToAnchor(localX, containerW, effectiveAnchor);
                if (IsMinmodePreview)
                {
                    item.Model.XPosMinmodeRaw = expr;
                    item.Model.MinmodeBoundsModifiedByUser = true;
                }
                else
                {
                    item.Model.XPosRaw = expr;
                    item.Model.BoundsModifiedByUser = true;
                }
            });
    }

    partial void OnInspectorVerticalAnchorChanged(HudVerticalAnchor value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize)
        {
            return;
        }

        ApplyExplicitCoordinateAnchor(
            "Cambiar anclaje vertical",
            item =>
            {
                var containerH = item.Model.ParentContainerHeight ?? ActiveCanvasHeight;
                var localY = item.CanvasY - item.Model.ParentOffsetY;
                var effectiveAnchor = HudAnchorCalculator.CanChildUseRelativeAnchors(item.Model, ActiveCanvasWidth, ActiveCanvasHeight)
                    ? value
                    : HudVerticalAnchor.Top;
                var expr = HudAnchorCalculator.ConvertCoordinateToAnchor(localY, containerH, effectiveAnchor);
                if (IsMinmodePreview)
                {
                    item.Model.YPosMinmodeRaw = expr;
                    item.Model.MinmodeBoundsModifiedByUser = true;
                }
                else
                {
                    item.Model.YPosRaw = expr;
                    item.Model.BoundsModifiedByUser = true;
                }
            });
    }

    partial void OnInspectorAnchorOffsetXChanged(double value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize)
        {
            return;
        }

        ApplyExplicitCoordinateAnchor(
            "Editar desplazamiento X",
            item =>
            {
                var allowRelative = HudAnchorCalculator.CanChildUseRelativeAnchors(item.Model, ActiveCanvasWidth, ActiveCanvasHeight);
                var expr = allowRelative
                    ? HudAnchorCalculator.FormatCoordinate(InspectorHorizontalAnchor, value)
                    : HudAnchorCalculator.FormatCoordinate(HudHorizontalAnchor.Left, item.CanvasX - item.Model.ParentOffsetX);
                if (IsMinmodePreview)
                {
                    item.Model.XPosMinmodeRaw = expr;
                    item.Model.MinmodeBoundsModifiedByUser = true;
                }
                else
                {
                    item.Model.XPosRaw = expr;
                    item.Model.BoundsModifiedByUser = true;
                }
            });
    }

    partial void OnInspectorAnchorOffsetYChanged(double value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize)
        {
            return;
        }

        ApplyExplicitCoordinateAnchor(
            "Editar desplazamiento Y",
            item =>
            {
                var allowRelative = HudAnchorCalculator.CanChildUseRelativeAnchors(item.Model, ActiveCanvasWidth, ActiveCanvasHeight);
                var expr = allowRelative
                    ? HudAnchorCalculator.FormatCoordinate(InspectorVerticalAnchor, value)
                    : HudAnchorCalculator.FormatCoordinate(HudVerticalAnchor.Top, item.CanvasY - item.Model.ParentOffsetY);
                if (IsMinmodePreview)
                {
                    item.Model.YPosMinmodeRaw = expr;
                    item.Model.MinmodeBoundsModifiedByUser = true;
                }
                else
                {
                    item.Model.YPosRaw = expr;
                    item.Model.BoundsModifiedByUser = true;
                }
            });
    }

    partial void OnInspectorIsFullWidthChanged(bool value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize)
        {
            return;
        }

        ApplyExplicitCoordinateAnchor(
            value ? "Activar ancho f0" : "Usar ancho fijo",
            item =>
            {
                var effectiveFull = value && HudAnchorCalculator.CanChildUseRelativeAnchors(item.Model, ActiveCanvasWidth, ActiveCanvasHeight);
                var expr = HudAnchorCalculator.FormatSize(effectiveFull, item.CanvasWidth);
                if (IsMinmodePreview)
                {
                    item.Model.WideMinmodeRaw = expr;
                    item.Model.MinmodeBoundsModifiedByUser = true;
                }
                else
                {
                    item.Model.WideRaw = expr;
                    item.Model.BoundsModifiedByUser = true;
                }
            });
    }

    partial void OnInspectorIsFullHeightChanged(bool value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize)
        {
            return;
        }

        ApplyExplicitCoordinateAnchor(
            value ? "Activar alto f0" : "Usar alto fijo",
            item =>
            {
                var effectiveFull = value && HudAnchorCalculator.CanChildUseRelativeAnchors(item.Model, ActiveCanvasWidth, ActiveCanvasHeight);
                var expr = HudAnchorCalculator.FormatSize(effectiveFull, item.CanvasHeight);
                if (IsMinmodePreview)
                {
                    item.Model.TallMinmodeRaw = expr;
                    item.Model.MinmodeBoundsModifiedByUser = true;
                }
                else
                {
                    item.Model.TallRaw = expr;
                    item.Model.BoundsModifiedByUser = true;
                }
            });
    }

    partial void OnInspectorPinToSiblingChanged(string value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize)
        {
            return;
        }

        var cleanSibling = NormalizePinTargetInput(value);
        if (string.Equals(cleanSibling, SelectedItem.Model.PinToSibling, StringComparison.Ordinal) &&
            (cleanSibling is not null || SelectedItem.Model.PinToSiblingModifiedByUser))
        {
            SyncNormalizedPinToSiblingDisplay(cleanSibling);
            return;
        }

        ApplyExplicitCoordinateAnchor(
            cleanSibling is null ? "Quitar pin_to_sibling" : "Configurar pin_to_sibling",
            item =>
            {
                if (cleanSibling is null && _activeScreenDocument is not null)
                {
                    _hudScreenService.DetachPinToSiblingPreservingBounds(
                        _activeScreenDocument,
                        item.Model,
                        IsMinmodePreview,
                        item.CanvasX,
                        item.CanvasY,
                        item.CanvasWidth,
                        item.CanvasHeight);
                    return;
                }

                item.Model.PinToSibling = cleanSibling;
                item.Model.PinToSiblingCorner = cleanSibling is null ? null : (string.IsNullOrWhiteSpace(InspectorPinToSiblingCorner) ? "0" : InspectorPinToSiblingCorner.Trim());
                item.Model.PinCornerToSibling = cleanSibling is null ? null : (string.IsNullOrWhiteSpace(InspectorPinCornerToSibling) ? "0" : InspectorPinCornerToSibling.Trim());
                item.Model.PinToSiblingModifiedByUser = true;
            },
            reResolveScreenLayout: true);

        SyncNormalizedPinToSiblingDisplay(cleanSibling);
    }

    private bool CanClearPinToSibling() =>
        SelectedItem is { CanMoveOrResize: true } && HasPinToSibling;

    [RelayCommand(CanExecute = nameof(CanClearPinToSibling))]
    private void ClearPinToSibling()
    {
        if (SelectedItem is null || !SelectedItem.CanMoveOrResize)
        {
            return;
        }

        ApplyExplicitCoordinateAnchor(
            "Quitar pin_to_sibling",
            item =>
            {
                if (_activeScreenDocument is not null)
                {
                    _hudScreenService.DetachPinToSiblingPreservingBounds(
                        _activeScreenDocument,
                        item.Model,
                        IsMinmodePreview,
                        item.CanvasX,
                        item.CanvasY,
                        item.CanvasWidth,
                        item.CanvasHeight);
                    return;
                }

                item.Model.PinToSibling = null;
                item.Model.PinToSiblingCorner = null;
                item.Model.PinCornerToSibling = null;
                item.Model.PinToSiblingModifiedByUser = true;
            },
            reResolveScreenLayout: true);

        SyncNormalizedPinToSiblingDisplay(null);
        StatusMessage = $"Se quitó pin_to_sibling en '{SelectedItem.FriendlyName}'.";
    }

    partial void OnInspectorPinToSiblingCornerChanged(string value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize || !HasPinToSibling)
        {
            return;
        }

        ApplyExplicitCoordinateAnchor(
            "Cambiar esquina de hermano",
            item =>
            {
                item.Model.PinToSiblingCorner = string.IsNullOrWhiteSpace(value) ? "0" : value.Trim();
                item.Model.PinToSiblingModifiedByUser = true;
            },
            reResolveScreenLayout: true);
    }

    partial void OnInspectorPinCornerToSiblingChanged(string value)
    {
        if (_isSyncingInspector || SelectedItem is null || !SelectedItem.CanMoveOrResize || !HasPinToSibling)
        {
            return;
        }

        ApplyExplicitCoordinateAnchor(
            "Cambiar esquina anclada",
            item =>
            {
                item.Model.PinCornerToSibling = string.IsNullOrWhiteSpace(value) ? "0" : value.Trim();
                item.Model.PinToSiblingModifiedByUser = true;
            },
            reResolveScreenLayout: true);
    }

    private static string? NormalizePinTargetInput(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        return string.Equals(trimmed, NoneSiblingOption, StringComparison.OrdinalIgnoreCase)
            ? null
            : trimmed;
    }

    private void SyncNormalizedPinToSiblingDisplay(string? cleanSibling)
    {
        var prevSync = _isSyncingInspector;
        _isSyncingInspector = true;
        try
        {
            InspectorPinToSibling = cleanSibling ?? NoneSiblingOption;
            if (cleanSibling is null)
            {
                InspectorPinToSiblingCorner = "0";
                InspectorPinCornerToSibling = "0";
            }
        }
        finally
        {
            _isSyncingInspector = prevSync;
        }

        ClearPinToSiblingCommand.NotifyCanExecuteChanged();
    }

    partial void OnInspectorLabelTextChanged(string value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        SelectedItem.LabelText = value;
        SelectedItem.Model.LabelText = value;
        SelectedItem.Model.SpecialTextOrFontModifiedByUser = true;
        SelectedItem.SyncFromModel();
        RefreshNestedAncestorPreview(SelectedItem);
        MarkDirty();
    }

    partial void OnInspectorVisibleChanged(bool value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        if (!value && HudPreviewVisibilityPolicy.IsProtectedStructuralContainer(SelectedItem.Model))
        {
            var prevSync = _isSyncingInspector;
            _isSyncingInspector = true;
            InspectorVisible = true;
            _isSyncingInspector = prevSync;
            StatusMessage = $"'{SelectedItem.FriendlyName}' agrupa botones hijos activos; si deseas ocultar solo el fondo, selecciona 'Fondo superior'.";
            return;
        }

        SelectedItem.Visible = value;
        SelectedItem.Model.Visible = value;
        SelectedItem.Model.IsHiddenByUser = !value && !SelectedItem.Model.IsHudLayoutContainer;
        SelectedItem.Model.VisibleModifiedByUser = true;
        if (value && SelectedItem.Model.Alpha == 0 && !SelectedItem.Model.OpacityModifiedByUser)
        {
            SelectedItem.Model.Alpha = 255;
        }
        SelectedItem.SyncFromModel();
        RefreshNestedAncestorPreview(SelectedItem);
        RefreshAllCanvasVisibilities();
        MarkDirty();
    }

    partial void OnInspectorActionCommandChanged(string value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        SelectedItem.Model.CommandRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        RefreshNestedAncestorPreview(SelectedItem);
        MarkDirty();
    }

    partial void OnInspectorImagePathChanged(string value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        ApplyInspectorImagePathChange(value);
    }

    partial void OnSelectedImageFitModeIndexChanged(int value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        ApplyImageFitModeToSelectedItem((HudImageFitMode)Math.Clamp(value, 0, 2));
    }

    private (HudVisualElement Target, HudVisualElement? ParentButton, HudCanvasItemViewModel? ChildVm) GetImageEditTarget(HudCanvasItemViewModel item)
    {
        if (HudImageFitCalculator.IsImageCapableButton(item.Model))
        {
            if (item.Model.NestedChildren.FirstOrDefault(c =>
                    string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase)) is { } subModel)
            {
                return (subModel, item.Model, GetOrCreateChildCanvasItem(subModel));
            }

            if (item.Model.NestedChildren.FirstOrDefault(c =>
                    string.Equals(c.Id, "SubButton", StringComparison.OrdinalIgnoreCase)) is { } subButton &&
                subButton.NestedChildren.FirstOrDefault(c =>
                    string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase)) is { } nestedSubImage)
            {
                return (nestedSubImage, subButton, GetOrCreateChildCanvasItem(nestedSubImage));
            }
        }

        if (string.Equals(item.Model.Id, "SubImage", StringComparison.OrdinalIgnoreCase) &&
            item.Model.ParentContainerElement is { } parentBtn)
        {
            return (item.Model, parentBtn, null);
        }

        return (item.Model, null, null);
    }

    private void ApplyInspectorImagePathChange(string value)
    {
        if (SelectedItem is null)
        {
            return;
        }

        var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (!string.IsNullOrWhiteSpace(trimmed) &&
            HudImageFitCalculator.IsImageCapableButton(SelectedItem.Model) &&
            !SelectedItem.Model.HasSubImageBlock &&
            _activeScreenDocument is not null)
        {
            MaterializeSubImageCore(SelectedItem, selectCreatedChild: false);
        }

        var (imgTarget, imgParent, childVm) = GetImageEditTarget(SelectedItem);
        imgTarget.Image = trimmed;
        imgTarget.ImageModifiedByUser = true;

        if (!string.IsNullOrWhiteSpace(trimmed) &&
            string.Equals(imgTarget.Id, "Background", StringComparison.OrdinalIgnoreCase))
        {
            imgTarget.Visible = true;
            imgTarget.Enabled = true;
            imgTarget.IsHiddenByUser = false;
            imgTarget.VisibleModifiedByUser = true;
            if (imgTarget.Alpha == 0)
            {
                imgTarget.Alpha = 255;
            }

            if (ReferenceEquals(imgTarget, SelectedItem.Model))
            {
                var prevVisSync = _isSyncingInspector;
                _isSyncingInspector = true;
                InspectorVisible = true;
                _isSyncingInspector = prevVisSync;
            }
        }

        if (imgParent is not null)
        {
            imgParent.Image = trimmed;
            imgParent.ImageModifiedByUser = true;
        }

        if (!string.IsNullOrWhiteSpace(trimmed))
        {
            var mode = (HudImageFitMode)Math.Clamp(SelectedImageFitModeIndex, 0, 2);
            if (mode == HudImageFitMode.OriginalUnscaled)
            {
                mode = HudImageFitMode.FillContainer;
                var prevSync = _isSyncingInspector;
                _isSyncingInspector = true;
                SelectedImageFitModeIndex = (int)mode;
                _isSyncingInspector = prevSync;
            }

            var dims = HudImageFitCalculator.TryReadNaturalDimensions(
                Project.RootDirectory,
                trimmed,
                raw => _textureCache?.TryGetTextureDimensions(Project.RootDirectory, raw));
            var allowRel = HudAnchorCalculator.CanChildUseRelativeAnchors(
                imgTarget,
                _layoutResolver.CanvasWidth,
                _layoutResolver.CanvasHeight);

            HudImageFitCalculator.ApplyImageFit(
                imgTarget,
                mode,
                imgParent,
                dims?.Width ?? 0,
                dims?.Height ?? 0,
                _layoutResolver,
                allowRel);
        }

        if (childVm is not null)
        {
            childVm.SyncFromModel(IsMinmodePreview);
        }
        else
        {
            SelectedItem.Image = trimmed ?? string.Empty;
        }

        SelectedItem.SyncFromModel(IsMinmodePreview);
        if (ReferenceEquals(imgTarget, SelectedItem.Model))
        {
            var prevSync = _isSyncingInspector;
            _isSyncingInspector = true;
            InspectorX = ToInspectorX(SelectedItem);
            InspectorY = ToInspectorY(SelectedItem);
            InspectorWidth = SelectedItem.CanvasWidth;
            InspectorHeight = SelectedItem.CanvasHeight;
            _isSyncingInspector = prevSync;
        }

        RefreshNestedAncestorPreview(SelectedItem);
        SyncContainerLayoutAndRefresh(SelectedItem);
        MarkDirty();
    }

    private void ApplyImageFitModeToSelectedItem(HudImageFitMode mode)
    {
        if (SelectedItem is null)
        {
            return;
        }

        if (HudImageFitCalculator.IsImageCapableButton(SelectedItem.Model) &&
            !SelectedItem.Model.HasSubImageBlock &&
            _activeScreenDocument is not null)
        {
            MaterializeSubImageCore(SelectedItem, selectCreatedChild: false);
        }

        var (imgTarget, imgParent, childVm) = GetImageEditTarget(SelectedItem);
        var beforeParent = SelectedItem.CaptureSnapshot();
        var beforeChild = childVm?.CaptureSnapshot();

        var dims = HudImageFitCalculator.TryReadNaturalDimensions(
            Project.RootDirectory,
            imgTarget.Image ?? imgParent?.Image,
            raw => _textureCache?.TryGetTextureDimensions(Project.RootDirectory, raw));
        var allowRel = HudAnchorCalculator.CanChildUseRelativeAnchors(
            imgTarget,
            _layoutResolver.CanvasWidth,
            _layoutResolver.CanvasHeight);

        HudImageFitCalculator.ApplyImageFit(
            imgTarget,
            mode,
            imgParent,
            dims?.Width ?? 0,
            dims?.Height ?? 0,
            _layoutResolver,
            allowRel);

        childVm?.SyncFromModel(IsMinmodePreview);
        SelectedItem.SyncFromModel(IsMinmodePreview);

        if (ReferenceEquals(imgTarget, SelectedItem.Model))
        {
            var prevSync = _isSyncingInspector;
            _isSyncingInspector = true;
            InspectorX = ToInspectorX(SelectedItem);
            InspectorY = ToInspectorY(SelectedItem);
            InspectorWidth = SelectedItem.CanvasWidth;
            InspectorHeight = SelectedItem.CanvasHeight;
            _isSyncingInspector = prevSync;
        }

        RefreshNestedAncestorPreview(SelectedItem);
        SyncContainerLayoutAndRefresh(SelectedItem);
        SyncInspectorAnchorFieldsOnly();

        var afterParent = SelectedItem.CaptureSnapshot();
        if (childVm is not null && beforeChild is not null)
        {
            var afterChild = childVm.CaptureSnapshot();
            if (!Equals(beforeParent, afterParent) || !Equals(beforeChild, afterChild))
            {
                var changes = new List<BatchElementSnapshotChange>
                {
                    new(SelectedItem, beforeParent, afterParent),
                    new(childVm, beforeChild, afterChild)
                };
                _undoRedoService.RecordExecuted(new BatchMoveElementsAction(
                    $"Ajustar imagen de {SelectedItem.DisplayName}",
                    changes,
                    () =>
                    {
                        childVm.SyncFromModel(IsMinmodePreview);
                        SelectedItem.SyncFromModel(IsMinmodePreview);
                        RefreshNestedAncestorPreview(SelectedItem);
                        SyncContainerLayoutAndRefresh(SelectedItem);
                        SyncInspectorFromSelection();
                        MarkDirty();
                    }));
                _inspectorBaseline = afterParent;
            }
        }
        else if (!Equals(beforeParent, afterParent))
        {
            CommitInspectorUndoIfChanged();
        }

        MarkDirty();
    }

    private void SyncButtonSubImageAfterResize(HudCanvasItemViewModel item, double oldWidth, double oldHeight)
    {
        if ((!HudImageFitCalculator.IsImageCapableButton(item.Model) &&
             !item.Model.NestedChildren.Any(c =>
                 string.Equals(c.Id, "SubButton", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase))) ||
            (Math.Abs(item.CanvasWidth - oldWidth) <= 0.05 && Math.Abs(item.CanvasHeight - oldHeight) <= 0.05))
        {
            return;
        }

        var subButton = item.Model.NestedChildren.FirstOrDefault(c =>
            string.Equals(c.Id, "SubButton", StringComparison.OrdinalIgnoreCase));
        var subModel = item.Model.NestedChildren.FirstOrDefault(c =>
            string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase))
            ?? subButton?.NestedChildren.FirstOrDefault(c =>
                string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase));
        if (subModel is null && subButton is null)
        {
            return;
        }

        HudImageFitCalculator.SyncSubImageWithParentButtonResize(
            item.Model,
            oldWidth,
            oldHeight,
            Project.RootDirectory,
            raw => _textureCache?.TryGetTextureDimensions(Project.RootDirectory, raw));

        if (subButton is not null && _nestedChildVmCache.TryGetValue(subButton, out var subBtnVm))
        {
            subBtnVm.SyncFromModel(IsMinmodePreview);
        }

        if (subModel is not null && _nestedChildVmCache.TryGetValue(subModel, out var subVm))
        {
            subVm.SyncFromModel(IsMinmodePreview);
        }

        item.SyncFromModel(IsMinmodePreview);
    }

    partial void OnInspectorDefaultBgColorChanged(string value) => ApplyInspectorButtonStateEdit(m => m.DefaultBgColorRaw = TrimOrNull(value));
    partial void OnInspectorArmedBgColorChanged(string value) => ApplyInspectorButtonStateEdit(m => m.ArmedBgColorRaw = TrimOrNull(value));
    partial void OnInspectorDepressedBgColorChanged(string value) => ApplyInspectorButtonStateEdit(m => m.DepressedBgColorRaw = TrimOrNull(value));
    partial void OnInspectorDefaultFgColorChanged(string value) => ApplyInspectorButtonStateEdit(m => m.DefaultFgColorRaw = TrimOrNull(value));
    partial void OnInspectorArmedFgColorChanged(string value) => ApplyInspectorButtonStateEdit(m => m.ArmedFgColorRaw = TrimOrNull(value));
    partial void OnInspectorDepressedFgColorChanged(string value) => ApplyInspectorButtonStateEdit(m => m.DepressedFgColorRaw = TrimOrNull(value));

    partial void OnInspectorImageDrawColorChanged(string value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            RefreshInspectorSwatches();
            return;
        }

        SelectedItem.Model.ImageDrawColorRaw = TrimOrNull(value);
        SelectedItem.Model.ImageModifiedByUser = true;
        if (InspectorSupportsButtonStates)
        {
            SelectedItem.Model.ButtonStatesModifiedByUser = true;
        }

        SelectedItem.SyncFromModel(IsMinmodePreview);
        SelectedItem.RefreshVisualBrushesAndFont();
        SelectedItem.RefreshPreviewSubElements();
        RefreshInspectorSwatches();
        RefreshNestedAncestorPreview(SelectedItem);
        MarkDirty();
    }

    partial void OnInspectorImageArmedColorChanged(string value) =>
        ApplyInspectorButtonStateEdit(m => m.ImageArmedColorRaw = TrimOrNull(value));

    partial void OnInspectorBorderChanged(string value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        var trimmed = TrimOrNull(value);
        SelectedItem.Model.BorderName = trimmed;
        SelectedItem.Model.BorderModifiedByUser = true;
        SelectedItem.Model.CustomBorderColorRaw = null;
        SelectedItem.Model.CustomBorderImage = null;
        SelectedItem.Model.PaintBorder = string.IsNullOrEmpty(trimmed)
            ? null
            : !string.Equals(trimmed, "NoBorder", StringComparison.OrdinalIgnoreCase);
        SelectedItem.RefreshVisualBrushesAndFont();
        RefreshNestedAncestorPreview(SelectedItem);
        MarkDirty();
    }

    partial void OnInspectorBorderDefaultChanged(string value) =>
        ApplyInspectorButtonStateEdit(m =>
        {
            m.BorderDefaultName = TrimOrNull(value);
            if (!string.IsNullOrWhiteSpace(value))
            {
                m.BorderModifiedByUser = true;
                m.PaintBorder = true;
            }
        });

    partial void OnInspectorBorderArmedChanged(string value) =>
        ApplyInspectorButtonStateEdit(m =>
        {
            m.BorderArmedName = TrimOrNull(value);
            if (!string.IsNullOrWhiteSpace(value))
            {
                m.BorderModifiedByUser = true;
            }
        });

    partial void OnInspectorPaintBackgroundTypeChanged(string value)
    {
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        SelectedItem.Model.PaintBackgroundTypeRaw = TrimOrNull(value);
        SelectedItem.Model.ButtonStatesModifiedByUser = true;
        SelectedItem.RefreshVisualBrushesAndFont();
        RefreshNestedAncestorPreview(SelectedItem);
        MarkDirty();
    }

    private void ApplyInspectorButtonStateEdit(Action<HudVisualElement> mutate)
    {
        RefreshInspectorSwatches();
        if (_isSyncingInspector || SelectedItem is null)
        {
            return;
        }

        mutate(SelectedItem.Model);
        SelectedItem.Model.ButtonStatesModifiedByUser = true;
        SelectedItem.RefreshVisualBrushesAndFont();
        SelectedItem.RefreshPreviewSubElements();
        RefreshNestedAncestorPreview(SelectedItem);
        MarkDirty();
    }

    private static string? TrimOrNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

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
        _batchMoveStartSnapshots.Clear();
        _topBarLiveDragStartSnapshots.Clear();

        if (itemObj is HitboxSelectRequest req)
        {
            if (req.Target is not HudCanvasItemViewModel reqItem)
            {
                return;
            }

            CommitInspectorUndoIfChanged();
            if (req.IsShiftPressed)
            {
                ToggleItemSelection(reqItem);
                return;
            }

            if (SelectedItems.Count > 1 && SelectedItems.Contains(reqItem))
            {
                // Mantener la selección múltiple al iniciar arrastre sobre un elemento ya seleccionado
                SelectedItem = reqItem;
                return;
            }

            SetSingleSelection(reqItem);
            return;
        }

        if (itemObj is HudCanvasItemViewModel item)
        {
            CommitInspectorUndoIfChanged();
            SetSingleSelection(item);
        }
    }

    [RelayCommand]
    private void ApplyBatchDragDelta(HitboxBatchDragDelta? delta)
    {
        if (delta?.PrimaryTarget is not HudCanvasItemViewModel primary ||
            SelectedItems.Count <= 1 ||
            !SelectedItems.Contains(primary))
        {
            return;
        }

        if (_batchMoveStartSnapshots.Count == 0)
        {
            foreach (var selected in SelectedItems)
            {
                if (!selected.CanMoveOrResize)
                {
                    continue;
                }

                // Evitar mover doblemente un hijo cuyo contenedor padre también forma parte de la selección
                if (!selected.Model.IsParentContainer &&
                    !string.IsNullOrWhiteSpace(selected.Model.ParentContainerId) &&
                    SelectedItems.Any(p => p.Model.IsParentContainer &&
                                           string.Equals(p.Model.Id, selected.Model.ParentContainerId, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                _batchMoveStartSnapshots[selected] = selected.CaptureSnapshot();
            }
        }

        foreach (var entry in _batchMoveStartSnapshots.Keys)
        {
            if (ReferenceEquals(entry, primary))
            {
                continue;
            }

            var nextX = Math.Clamp(entry.CanvasX + delta.DeltaX, 0.0, Math.Max(0.0, ActiveCanvasWidth - entry.CanvasWidth));
            var nextY = Math.Clamp(entry.CanvasY + delta.DeltaY, 0.0, Math.Max(0.0, ActiveCanvasHeight - entry.CanvasHeight));
            entry.PreviewBounds(nextX, nextY, entry.CanvasWidth, entry.CanvasHeight);
        }
    }

    [RelayCommand]
    private void UpdateMarquee(MarqueeUpdateArgs? args)
    {
        if (args is null || !args.IsActive)
        {
            IsMarqueeVisible = false;
            MarqueeX = 0;
            MarqueeY = 0;
            MarqueeWidth = 0;
            MarqueeHeight = 0;
            return;
        }

        MarqueeX = args.X;
        MarqueeY = args.Y;
        MarqueeWidth = args.Width;
        MarqueeHeight = args.Height;
        IsMarqueeVisible = true;
    }

    [RelayCommand]
    private void CommitMarquee(MarqueeCommitArgs? args)
    {
        IsMarqueeVisible = false;
        if (args is null)
        {
            return;
        }

        CommitInspectorUndoIfChanged();

        var rx1 = args.X;
        var ry1 = args.Y;
        var rx2 = args.X + args.Width;
        var ry2 = args.Y + args.Height;

        var matched = CanvasItems
            .Where(item => item.IsVisibleOnCanvas &&
                           !item.Model.IsRootScreenLocked &&
                           item.CanvasX + item.CanvasWidth >= rx1 &&
                           item.CanvasX <= rx2 &&
                           item.CanvasY + item.CanvasHeight >= ry1 &&
                           item.CanvasY <= ry2)
            .ToList();

        if (!args.IsShiftPressed)
        {
            ClearMultiSelectionState();
        }

        foreach (var item in matched)
        {
            AddToSelection(item);
        }

        if (SelectedItems.Count > 0)
        {
            SelectedItem = SelectedItems[^1];
            StatusMessage = SelectedItems.Count == 1
                ? $"Elemento '{SelectedItem.FriendlyName}' seleccionado."
                : $"{SelectedItems.Count} elementos seleccionados.";
        }
        else
        {
            SelectedItem = null;
        }
    }

    [RelayCommand]
    private void AlignLeft() => AlignSelectedItems(CanvasAlignmentKind.Left);

    [RelayCommand]
    private void AlignCenterH() => AlignSelectedItems(CanvasAlignmentKind.CenterHorizontal);

    [RelayCommand]
    private void AlignRight() => AlignSelectedItems(CanvasAlignmentKind.Right);

    [RelayCommand]
    private void AlignTop() => AlignSelectedItems(CanvasAlignmentKind.Top);

    [RelayCommand]
    private void AlignCenterV() => AlignSelectedItems(CanvasAlignmentKind.CenterVertical);

    [RelayCommand]
    private void AlignBottom() => AlignSelectedItems(CanvasAlignmentKind.Bottom);

    private void AlignSelectedItems(CanvasAlignmentKind alignment)
    {
        var targets = GetIndependentMovableSelection();
        if (targets.Count < 2)
        {
            return;
        }

        CommitInspectorUndoIfChanged();

        var rects = targets
            .Select(t => new ResolvedRect(t.CanvasX, t.CanvasY, t.CanvasWidth, t.CanvasHeight))
            .ToList();
        var aligned = CanvasAlignmentCalculator.ComputeAlignedPositions(rects, alignment, ActiveCanvasWidth, ActiveCanvasHeight);

        var changes = new List<BatchElementSnapshotChange>(targets.Count);
        for (var i = 0; i < targets.Count; i++)
        {
            var item = targets[i];
            var before = item.CaptureSnapshot();
            item.PreviewBounds(aligned[i].X, aligned[i].Y, item.CanvasWidth, item.CanvasHeight);
            item.CommitBoundsToModel(IsMinmodePreview);
            if (item.Model.IsParentContainer)
            {
                SyncChildrenOffsetFromContainer(item);
            }

            var after = item.CaptureSnapshot();
            changes.Add(new BatchElementSnapshotChange(item, before, after));
        }

        SyncContainerLayoutAndRefresh(targets[0]);

        _undoRedoService.RecordExecuted(
            new BatchMoveElementsAction(
                $"Alinear {targets.Count} elementos",
                changes,
                () =>
                {
                    SyncContainerLayoutAndRefresh(targets[0]);
                    RefreshAllCanvasVisibilities();
                    SyncInspectorFromSelection();
                    MarkDirty();
                }));

        RefreshAllCanvasVisibilities();
        SyncInspectorFromSelection();
        MarkDirty();
        StatusMessage = $"{targets.Count} elementos alineados.";
    }

    private List<HudCanvasItemViewModel> GetIndependentMovableSelection()
    {
        var list = new List<HudCanvasItemViewModel>();
        foreach (var item in SelectedItems)
        {
            if (!item.CanMoveOrResize)
            {
                continue;
            }

            if (!item.Model.IsParentContainer &&
                !string.IsNullOrWhiteSpace(item.Model.ParentContainerId) &&
                SelectedItems.Any(p => p.Model.IsParentContainer &&
                                       string.Equals(p.Model.Id, item.Model.ParentContainerId, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            list.Add(item);
        }

        return list;
    }

    private void ClearMultiSelectionState()
    {
        foreach (var existing in SelectedItems)
        {
            existing.IsSelected = false;
        }

        SelectedItems.Clear();
        OnPropertyChanged(nameof(HasMultipleSelectedItems));
        OnPropertyChanged(nameof(SelectionCountLabel));
    }

    private void SetSingleSelection(HudCanvasItemViewModel item)
    {
        if (SelectedItems.Count == 1 && ReferenceEquals(SelectedItem, item))
        {
            item.IsSelected = true;
            return;
        }

        ClearMultiSelectionState();
        AddToSelection(item);
        SelectedItem = item;
    }

    private void AddToSelection(HudCanvasItemViewModel item)
    {
        if (!SelectedItems.Contains(item))
        {
            SelectedItems.Add(item);
        }

        item.IsSelected = true;
        OnPropertyChanged(nameof(HasMultipleSelectedItems));
        OnPropertyChanged(nameof(SelectionCountLabel));
    }

    private void ToggleItemSelection(HudCanvasItemViewModel item)
    {
        if (SelectedItems.Contains(item))
        {
            item.IsSelected = false;
            SelectedItems.Remove(item);
            OnPropertyChanged(nameof(HasMultipleSelectedItems));
            OnPropertyChanged(nameof(SelectionCountLabel));
            SelectedItem = SelectedItems.Count > 0 ? SelectedItems[^1] : null;
        }
        else
        {
            AddToSelection(item);
            SelectedItem = item;
        }
    }

    [RelayCommand]
    private void CommitTransform(HitboxTransformCommit? commit)
    {
        if (commit?.Target is not HudCanvasItemViewModel item || !item.CanMoveOrResize)
        {
            _batchMoveStartSnapshots.Clear();
            return;
        }

        if (_batchMoveStartSnapshots.Count > 1 && _batchMoveStartSnapshots.ContainsKey(item))
        {
            var batchFindItem = _batchMoveStartSnapshots.Keys.FirstOrDefault(IsFindAGamePairActive);
            HudElementSnapshot? batchBeforeTopBar = null;
            HudElementSnapshot? batchBeforeQuit = null;
            var topBarForBatch = batchFindItem is not null ? FindTopBarCanvasItem() : null;
            var quitForBatch = batchFindItem is not null ? FindTopBarChildCanvasItem("QuitButton") : null;
            if (batchFindItem is not null)
            {
                if (topBarForBatch is not null && !_batchMoveStartSnapshots.ContainsKey(topBarForBatch))
                {
                    batchBeforeTopBar = topBarForBatch.CaptureSnapshot();
                }

                if (quitForBatch is not null && !_batchMoveStartSnapshots.ContainsKey(quitForBatch))
                {
                    batchBeforeQuit = quitForBatch.CaptureSnapshot();
                }
            }

            var changes = new List<BatchElementSnapshotChange>(_batchMoveStartSnapshots.Count + 2);
            foreach (var (movedItem, originalStart) in _batchMoveStartSnapshots)
            {
                if (batchFindItem is not null &&
                    (ReferenceEquals(movedItem, batchFindItem) ||
                     ReferenceEquals(movedItem, topBarForBatch) ||
                     ReferenceEquals(movedItem, quitForBatch)))
                {
                    continue;
                }

                var beforeSnap = ReferenceEquals(movedItem, item)
                    ? originalStart with
                    {
                        CanvasX = commit.OldX,
                        CanvasY = commit.OldY,
                        CanvasWidth = commit.OldWidth,
                        CanvasHeight = commit.OldHeight
                    }
                    : originalStart;

                movedItem.CommitBoundsToModel(IsMinmodePreview, AutoAnchorByZoneEnabled);
                if (movedItem.Model.IsParentContainer)
                {
                    SyncChildrenOffsetFromContainer(movedItem);
                }

                var afterSnap = movedItem.CaptureSnapshot();
                changes.Add(new BatchElementSnapshotChange(movedItem, beforeSnap, afterSnap));
            }

            if (batchFindItem is not null)
            {
                var beforeFind = ReferenceEquals(batchFindItem, item)
                    ? _batchMoveStartSnapshots[batchFindItem] with
                    {
                        CanvasX = commit.OldX,
                        CanvasY = commit.OldY,
                        CanvasWidth = commit.OldWidth,
                        CanvasHeight = commit.OldHeight
                    }
                    : _batchMoveStartSnapshots[batchFindItem];
                if (topBarForBatch is not null && _batchMoveStartSnapshots.TryGetValue(topBarForBatch, out var existingTopStart))
                {
                    batchBeforeTopBar = existingTopStart;
                }

                if (quitForBatch is not null && _batchMoveStartSnapshots.TryGetValue(quitForBatch, out var existingQuitStart))
                {
                    batchBeforeQuit = existingQuitStart;
                }

                ApplyFindAGamePairBounds(batchFindItem, batchFindItem.CanvasX, batchFindItem.CanvasY, batchFindItem.CanvasWidth, batchFindItem.CanvasHeight);
                changes.Add(new BatchElementSnapshotChange(batchFindItem, beforeFind, batchFindItem.CaptureSnapshot()));
                if (topBarForBatch is not null && batchBeforeTopBar is not null)
                {
                    changes.Add(new BatchElementSnapshotChange(topBarForBatch, batchBeforeTopBar, topBarForBatch.CaptureSnapshot()));
                }

                if (quitForBatch is not null && batchBeforeQuit is not null)
                {
                    changes.Add(new BatchElementSnapshotChange(quitForBatch, batchBeforeQuit, quitForBatch.CaptureSnapshot()));
                }
            }

            _batchMoveStartSnapshots.Clear();
            SyncContainerLayoutAndRefresh(topBarForBatch ?? item);

            _undoRedoService.RecordExecuted(
                new BatchMoveElementsAction(
                    $"Mover {changes.Count} elementos",
                    changes,
                    () =>
                    {
                        SyncBatchRestoredTopBarOffsets(topBarForBatch, changes);
                        SyncContainerLayoutAndRefresh(topBarForBatch ?? item);
                        RefreshAllCanvasVisibilities();
                        SyncInspectorFromSelection();
                        MarkDirty();
                    }));

            RefreshAllCanvasVisibilities();
            SyncInspectorFromSelection();
            MarkDirty();
            return;
        }

        _batchMoveStartSnapshots.Clear();

        if (IsFindAGamePairActive(item) || IsQuitButtonPairActive(item))
        {
            var topBar = FindTopBarCanvasItem()!;
            var find = FindTopBarChildCanvasItem("FindAGameButton")!;
            var quit = FindTopBarChildCanvasItem("QuitButton")!;

            var beforeMoved = item.CaptureSnapshot() with
            {
                CanvasX = commit.OldX,
                CanvasY = commit.OldY,
                CanvasWidth = commit.OldWidth,
                CanvasHeight = commit.OldHeight
            };
            var beforeFind = ReferenceEquals(item, find)
                ? beforeMoved
                : (_topBarLiveDragStartSnapshots.TryGetValue(find, out var fSnap) ? fSnap : find.CaptureSnapshot());
            var beforeTopBar = _topBarLiveDragStartSnapshots.TryGetValue(topBar, out var tSnap)
                ? tSnap
                : topBar.CaptureSnapshot();
            var beforeQuit = ReferenceEquals(item, quit)
                ? beforeMoved
                : (_topBarLiveDragStartSnapshots.TryGetValue(quit, out var qSnap) ? qSnap : quit.CaptureSnapshot());
            _topBarLiveDragStartSnapshots.Clear();

            if (IsFindAGamePairActive(item))
            {
                ApplyFindAGamePairBounds(find, find.CanvasX, find.CanvasY, find.CanvasWidth, find.CanvasHeight);
            }
            else
            {
                ApplyQuitButtonPairBounds(quit, quit.CanvasX, quit.CanvasY, quit.CanvasWidth, quit.CanvasHeight);
            }

            SyncContainerLayoutAndRefresh(topBar);

            var pairChanges = new List<BatchElementSnapshotChange>
            {
                new(find, beforeFind, find.CaptureSnapshot()),
                new(topBar, beforeTopBar, topBar.CaptureSnapshot()),
                new(quit, beforeQuit, quit.CaptureSnapshot())
            };

            _undoRedoService.RecordExecuted(
                new BatchMoveElementsAction(
                    $"Mover/redimensionar {item.DisplayName} (sincronizado)",
                    pairChanges,
                    () =>
                    {
                        SyncBatchRestoredTopBarOffsets(topBar, pairChanges);
                        SyncContainerLayoutAndRefresh(topBar);
                        RefreshAllCanvasVisibilities();
                        SyncInspectorFromSelection();
                        MarkDirty();
                    }));

            RefreshAllCanvasVisibilities();
            SyncInspectorFromSelection();
            MarkDirty();
            return;
        }

        _topBarLiveDragStartSnapshots.Clear();

        var before = item.CaptureSnapshot() with
        {
            CanvasX = commit.OldX,
            CanvasY = commit.OldY,
            CanvasWidth = commit.OldWidth,
            CanvasHeight = commit.OldHeight
        };

        item.CommitBoundsToModel(IsMinmodePreview, AutoAnchorByZoneEnabled);
        SyncButtonSubImageAfterResize(item, commit.OldWidth, commit.OldHeight);
        if (IsModeSelectorScreenActive &&
            item.Model.IsParentContainer &&
            string.Equals(item.Model.Id, "TopBar", StringComparison.OrdinalIgnoreCase))
        {
            // ShiftTopBarChildrenPreview ya desplazó visualmente a los hijos durante el arrastre;
            // alinear ParentOffset antes de SyncContainerLayoutAndRefresh evita un doble desplazamiento en Y.
            foreach (var topChild in CanvasItems)
            {
                if (!ReferenceEquals(topChild, item) &&
                    string.Equals(topChild.Model.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase))
                {
                    topChild.Model.ParentOffsetX = item.CanvasX;
                    topChild.Model.ParentOffsetY = item.CanvasY;
                    topChild.Model.ParentContainerWidth = item.CanvasWidth;
                    topChild.Model.ParentContainerHeight = item.CanvasHeight;
                }
            }
        }

        SyncContainerLayoutAndRefresh(item);
        RefreshNestedAncestorPreview(item);
        var after = item.CaptureSnapshot();

        _undoRedoService.RecordExecuted(
            new ModifyHudElementAction(
                $"Mover/redimensionar {item.DisplayName}",
                item,
                before,
                after,
                () =>
                {
                    SyncContainerLayoutAndRefresh(item);
                    RefreshNestedAncestorPreview(item);
                    RefreshAllCanvasVisibilities();
                    SyncInspectorFromSelection();
                    MarkDirty();
                }));

        RefreshAllCanvasVisibilities();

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

        var navigableChildren = GetNavigableChildren(item);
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
            _textureCache,
            _localizationService,
            navigableChildren,
            GetNavigableChildren);

        var accepted = await _dialogService.ShowElementDetailDialogAsync(detailVm);
        if (detailVm.CustomFontsModified || detailVm.ClientSchemeModified)
        {
            RefreshFontSelectors();
        }

        if (!accepted)
        {
            return;
        }

        detailVm.CommitClientSchemeChangesIfAny();

        var pendingChanges = detailVm.BuildPendingElementChanges();
        if (pendingChanges.Count == 1)
        {
            var single = pendingChanges[0];
            var target = single.Target;
            var before = single.Before;
            var after = single.After;
            var detailBoundsChanged =
                Math.Abs(after.CanvasX - before.CanvasX) > 0.05 ||
                Math.Abs(after.CanvasY - before.CanvasY) > 0.05 ||
                Math.Abs(after.CanvasWidth - before.CanvasWidth) > 0.05 ||
                Math.Abs(after.CanvasHeight - before.CanvasHeight) > 0.05;

            if (detailBoundsChanged && (IsFindAGamePairActive(target) || IsQuitButtonPairActive(target)))
            {
                var topBarForDetail = FindTopBarCanvasItem()!;
                var findForDetail = FindTopBarChildCanvasItem("FindAGameButton")!;
                var quitForDetail = FindTopBarChildCanvasItem("QuitButton")!;
                var beforeFindForDetail = ReferenceEquals(target, findForDetail) ? before : findForDetail.CaptureSnapshot();
                var beforeTopBarForDetail = topBarForDetail.CaptureSnapshot();
                var beforeQuitForDetail = ReferenceEquals(target, quitForDetail) ? before : quitForDetail.CaptureSnapshot();

                target.ApplySnapshot(after);
                if (IsFindAGamePairActive(target))
                {
                    ApplyFindAGamePairBounds(target, after.CanvasX, after.CanvasY, after.CanvasWidth, after.CanvasHeight);
                }
                else
                {
                    ApplyQuitButtonPairBounds(target, after.CanvasX, after.CanvasY, after.CanvasWidth, after.CanvasHeight);
                }

                SyncContainerLayoutAndRefresh(topBarForDetail);

                var pairDetailChanges = new List<BatchElementSnapshotChange>
                {
                    new(findForDetail, beforeFindForDetail, findForDetail.CaptureSnapshot()),
                    new(topBarForDetail, beforeTopBarForDetail, topBarForDetail.CaptureSnapshot()),
                    new(quitForDetail, beforeQuitForDetail, quitForDetail.CaptureSnapshot())
                };

                _undoRedoService.RecordExecuted(
                    new BatchMoveElementsAction(
                        $"Editar detalle de {target.FriendlyName}",
                        pairDetailChanges,
                        () =>
                        {
                            SyncBatchRestoredTopBarOffsets(topBarForDetail, pairDetailChanges);
                            SyncContainerLayoutAndRefresh(topBarForDetail);
                            RefreshAllCanvasVisibilities();
                            SyncInspectorFromSelection();
                            MarkDirty();
                        }));

                RefreshAllCanvasVisibilities();
                SyncInspectorFromSelection();
                MarkDirty();
            }
            else
            {
                _undoRedoService.RecordAndExecute(
                    new ModifyHudElementAction(
                        $"Editar detalle de {target.FriendlyName}",
                        target,
                        before,
                        after,
                        () =>
                        {
                            SyncContainerLayoutAndRefresh(target);
                            RefreshNestedAncestorPreview(target);
                            RefreshAllCanvasVisibilities();
                            SyncInspectorFromSelection();
                            MarkDirty();
                        }));

                EnsureAppliedButtonSubImageFromDetail(target, detailVm);
                RefreshAllCanvasVisibilities();
            }
        }
        else if (pendingChanges.Count > 1)
        {
            var batchChanges = new List<BatchElementSnapshotChange>(pendingChanges.Count);
            foreach (var change in pendingChanges)
            {
                change.Target.ApplySnapshot(change.After);
                batchChanges.Add(new BatchElementSnapshotChange(change.Target, change.Before, change.After));
            }

            foreach (var change in pendingChanges)
            {
                EnsureAppliedButtonSubImageFromDetail(change.Target, detailVm);
                SyncContainerLayoutAndRefresh(change.Target);
                RefreshNestedAncestorPreview(change.Target);
            }

            _undoRedoService.RecordExecuted(
                new BatchMoveElementsAction(
                    $"Editar detalle de {item.FriendlyName} ({pendingChanges.Count} elementos)",
                    batchChanges,
                    () =>
                    {
                        foreach (var c in batchChanges)
                        {
                            SyncContainerLayoutAndRefresh(c.Item);
                            RefreshNestedAncestorPreview(c.Item);
                        }

                        RefreshAllCanvasVisibilities();
                        SyncInspectorFromSelection();
                        MarkDirty();
                    }));

            RefreshAllCanvasVisibilities();
            SyncInspectorFromSelection();
            MarkDirty();
        }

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

            foreach (var cachedChild in _nestedChildVmCache.Values)
            {
                cachedChild.UpdateScheme(_clientSchemeDocument);
            }

            RefreshFontSelectors();
            SyncInspectorFromSelection();
            StatusMessage = $"Cambios y estilos personalizados guardados para {detailVm.ElementTitle}.";
        }

        if (detailVm.RequestedMaterializeSubImage)
        {
            MaterializeSubImageCore(detailVm.CurrentItem, selectCreatedChild: true);
        }
        else if (detailVm.RequestedChildToSelect is { } requestedChild)
        {
            SelectedItem = requestedChild;
            StatusMessage = $"Editando elemento interno '{requestedChild.FriendlyName}'.";
        }
        else if (!ReferenceEquals(detailVm.CurrentItem, item))
        {
            SelectedItem = detailVm.CurrentItem;
        }
    }

    private void EnsureAppliedButtonSubImageFromDetail(HudCanvasItemViewModel target, ElementDetailViewModel detailVm)
    {
        if (!HudImageFitCalculator.IsImageCapableButton(target.Model) ||
            string.IsNullOrWhiteSpace(target.Model.Image) ||
            target.Model.HasSubImageBlock ||
            _activeScreenDocument is null)
        {
            return;
        }

        var imageValue = target.Model.Image.Trim();
        MaterializeSubImageCore(target, selectCreatedChild: false);
        var subModel = target.Model.NestedChildren.FirstOrDefault(c =>
            string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase));
        if (subModel is null)
        {
            return;
        }

        subModel.Image = imageValue;
        subModel.ImageModifiedByUser = true;
        var fitMode = (HudImageFitMode)Math.Clamp(detailVm.ImageFitModeIndex, 0, 2);
        var dims = HudImageFitCalculator.TryReadNaturalDimensions(
            Project.RootDirectory,
            imageValue,
            raw => _textureCache?.TryGetTextureDimensions(Project.RootDirectory, raw));
        HudImageFitCalculator.ApplyImageFit(subModel, fitMode, target.Model, dims?.Width ?? 0, dims?.Height ?? 0);
        if (_nestedChildVmCache.TryGetValue(subModel, out var subVm))
        {
            subVm.SyncFromModel(IsMinmodePreview);
        }

        target.SyncFromModel(IsMinmodePreview);
        SyncInspectorFromSelection();
    }

    [RelayCommand]
    private void HoverLayerOrChildElement(HudCanvasItemViewModel? item) => HoveredElement = item;

    [RelayCommand]
    private void ClearHoveredElement(HudCanvasItemViewModel? item)
    {
        if (item is null || ReferenceEquals(HoveredElement, item))
        {
            HoveredElement = null;
        }
    }

    [RelayCommand]
    private void SelectChildElement(HudCanvasItemViewModel? child)
    {
        if (child is null)
        {
            return;
        }

        CommitInspectorUndoIfChanged();
        var ancestor = child.Model.ParentContainerElement;
        while (ancestor is not null)
        {
            var ancestorVm = CanvasItems.FirstOrDefault(c => ReferenceEquals(c.Model, ancestor))
                ?? (_nestedChildVmCache.TryGetValue(ancestor, out var cachedAncestor) ? cachedAncestor : null);
            if (ancestorVm is not null)
            {
                ancestorVm.IsLayerExpanded = true;
            }

            ancestor = ancestor.ParentContainerElement;
        }

        SelectedItem = child;
        StatusMessage = $"Editando '{child.FriendlyName}' ({child.ControlCategoryDisplayName}).";
    }

    [RelayCommand]
    private void NavigateToBreadcrumb(HudCanvasItemViewModel? target)
    {
        if (target is null)
        {
            return;
        }

        CommitInspectorUndoIfChanged();
        SelectedItem = target;
        StatusMessage = $"Regresaste a '{target.FriendlyName}'.";
    }

    [RelayCommand]
    private void NavigateBackToParent()
    {
        if (SelectedItem is null)
        {
            return;
        }

        if (SelectedItem.Model.ParentContainerElement is { } parentModel)
        {
            CommitInspectorUndoIfChanged();
            SelectedItem = GetOrCreateChildCanvasItem(parentModel);
            StatusMessage = $"Contenedor '{SelectedItem.FriendlyName}' seleccionado.";
            return;
        }

        SelectParentContainer(SelectedItem);
    }

    [RelayCommand]
    private void MaterializeInheritedBlock()
    {
        if (_activeScreenDocument is null || SelectedItem is null || !SelectedItem.Model.IsInheritedFromBase)
        {
            return;
        }

        _hudScreenService.EnsureElementMaterialized(_activeScreenDocument, SelectedItem.Model);
        SelectedItem.SyncFromModel(IsMinmodePreview);
        OnPropertyChanged(nameof(CanMaterializeInheritedBlock));
        RebuildInspectorChildrenAndBreadcrumbs();
        RefreshLayerItems();
        MarkDirty();
        StatusMessage = $"Bloque '{SelectedItem.FriendlyName}' copiado a {ActiveScreenRelativePath}.";
    }

    [RelayCommand]
    private void MaterializeSubImage()
    {
        if (SelectedItem is null)
        {
            return;
        }

        MaterializeSubImageCore(SelectedItem, selectCreatedChild: true);
    }

    private void MaterializeSubImageCore(HudCanvasItemViewModel parentItem, bool selectCreatedChild)
    {
        if (_activeScreenDocument is null)
        {
            return;
        }

        var fitW = Math.Max(10, (int)Math.Round(parentItem.CanvasWidth));
        var fitH = Math.Max(10, (int)Math.Round(parentItem.CanvasHeight));
        var createdModel = _hudScreenService.MaterializeChildSubBlock(
            _activeScreenDocument,
            parentItem.Model,
            "SubImage",
            "ImagePanel",
            block =>
            {
                block.SetProperty("xpos", "0");
                block.SetProperty("ypos", "0");
                block.SetProperty("wide", fitW.ToString(CultureInfo.InvariantCulture));
                block.SetProperty("tall", fitH.ToString(CultureInfo.InvariantCulture));
                block.SetProperty("scaleImage", "1");
            });

        parentItem.SyncFromModel(IsMinmodePreview);
        RefreshNestedAncestorPreview(parentItem);
        RebuildInspectorChildrenAndBreadcrumbs();
        RefreshSelectedCapabilities();
        RefreshLayerItems();
        MarkDirty();

        if (selectCreatedChild && createdModel is not null)
        {
            SelectedItem = GetOrCreateChildCanvasItem(createdModel);
            StatusMessage = $"SubImage materializado y abierto para '{parentItem.FriendlyName}'.";
        }
    }

    [RelayCommand]
    private void ToggleLayerExpanded(HudCanvasItemViewModel? item)
    {
        if (item is null || !item.HasExpandableChildren)
        {
            return;
        }

        item.IsLayerExpanded = !item.IsLayerExpanded;
        RefreshLayerItems();
        RefreshFloatingCanvasBadgesSuppression();
    }

    [RelayCommand]
    private void SelectParentContainer(HudCanvasItemViewModel? targetItem)
    {
        var item = targetItem ?? SelectedItem;
        if (item is null || string.IsNullOrWhiteSpace(item.Model.ParentContainerId))
        {
            return;
        }

        var parent = CanvasItems.FirstOrDefault(c =>
            c.Model.IsParentContainer &&
            string.Equals(c.Model.Id, item.Model.ParentContainerId, StringComparison.OrdinalIgnoreCase));

        if (parent is null)
        {
            return;
        }

        CommitInspectorUndoIfChanged();
        SelectedItem = parent;
        StatusMessage = $"Contenedor '{parent.FriendlyName}' seleccionado. Arrastra para mover todo el grupo unido.";
    }

    private bool CanDeleteSelectedElement(HudCanvasItemViewModel? targetItem) =>
        _activeScreenDocument is not null &&
        (targetItem ?? SelectedItem) is not null;

    [RelayCommand(CanExecute = nameof(CanDeleteSelectedElement))]
    private void DeleteSelectedElement(HudCanvasItemViewModel? targetItem)
    {
        var item = targetItem ?? SelectedItem;
        if (_activeScreenDocument is null || item is null)
        {
            return;
        }

        CommitInspectorUndoIfChanged();

        var disposition = HudElementDeletePolicy.DetermineDisposition(item.Model);
        switch (disposition)
        {
            case HudDeleteDisposition.ProtectedContainer:
                StatusMessage = HudElementDeletePolicy.BuildProtectedNotice(item.Model);
                return;

            case HudDeleteDisposition.RemoveAddedNestedChild:
            {
                var parentModel = item.Model.ParentContainerElement;
                if (parentModel is null)
                {
                    return;
                }

                var parentVm = CanvasItems.FirstOrDefault(c => ReferenceEquals(c.Model, parentModel))
                    ?? GetOrCreateChildCanvasItem(parentModel);
                _undoRedoService.RecordAndExecute(
                    new RemoveNestedChildElementAction(
                        $"Eliminar {item.FriendlyName}",
                        parentModel,
                        item,
                        restoredChild =>
                        {
                            parentVm.SyncFromModel(IsMinmodePreview);
                            RefreshNestedAncestorPreview(parentVm);
                            RefreshAllCanvasVisibilities();
                            SelectedItem = restoredChild ?? parentVm;
                            SyncInspectorFromSelection();
                            MarkDirty();
                            StatusMessage = restoredChild is not null
                                ? $"'{item.FriendlyName}' restaurado en '{parentVm.FriendlyName}'."
                                : $"'{item.FriendlyName}' eliminado de '{parentVm.FriendlyName}'. Usa Ctrl+Z para deshacer.";
                        }));
                return;
            }

            case HudDeleteDisposition.HideNativeNestedChild:
            {
                var before = item.CaptureSnapshot();
                var after = before with
                {
                    Visible = false,
                    IsHiddenByUser = true,
                    VisibleModifiedByUser = true
                };
                _undoRedoService.RecordAndExecute(
                    new ModifyHudElementAction(
                        $"Ocultar elemento {item.FriendlyName}",
                        item,
                        before,
                        after,
                        () =>
                        {
                            RefreshNestedAncestorPreview(item);
                            RefreshAllCanvasVisibilities();
                            SyncInspectorFromSelection();
                            MarkDirty();
                            StatusMessage = item.Visible
                                ? $"'{item.FriendlyName}' mostrado nuevamente."
                                : $"'{item.FriendlyName}' ocultado (visible \"0\"). Usa Ctrl+Z para restaurar.";
                        }));
                return;
            }

            default:
            {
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
                            RefreshAllCanvasVisibilities();
                            SelectedItem = nextSelection;
                            SyncInspectorFromSelection();
                            MarkDirty();
                            StatusMessage = item.Model.IsAddedByEditor
                                ? $"'{item.FriendlyName}' eliminado del lienzo. Usa Ctrl+Z para deshacer."
                                : $"'{item.FriendlyName}' ocultado (visible \"0\"). Usa Ctrl+Z para restaurar.";
                        }));
                return;
            }
        }
    }

    [RelayCommand]
    private void ToggleElementVisibility(HudCanvasItemViewModel? targetItem)
    {
        var item = targetItem ?? SelectedItem;
        if (item is null)
        {
            return;
        }

        if (item.Visible && HudPreviewVisibilityPolicy.IsProtectedStructuralContainer(item.Model))
        {
            StatusMessage = $"'{item.FriendlyName}' agrupa botones hijos activos; para ocultar solo el fondo, selecciona 'Fondo superior'.";
            return;
        }

        var before = item.CaptureSnapshot();
        var nextVisible = !before.Visible;
        var after = before with { Visible = nextVisible, IsHiddenByUser = !nextVisible };

        _undoRedoService.RecordAndExecute(
            new ModifyHudElementAction(
                $"Visibilidad de {item.DisplayName}",
                item,
                before,
                after,
                () =>
                {
                    RefreshAllCanvasVisibilities();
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
    private void AddActionButton() => AddShapeElement(
        HudElementKind.ActionButton,
        "CExButton",
        "Inventario",
        180,
        34,
        "235 226 202 255",
        "46 43 42 230",
        Tf2MenuActionCatalog.InventoryCommand);

    [RelayCommand]
    private Task AddPngAsync() => AddMediaElementAsync(isGif: false);

    [RelayCommand]
    private Task AddGifAsync() => AddMediaElementAsync(isGif: true);

    private bool CanCopyOrDuplicateSelectedElement() =>
        _activeScreenDocument is not null &&
        SelectedItem is { } item &&
        HudScreenParser.CanDuplicateElement(item.Model);

    private bool CanPasteElement() =>
        _activeScreenDocument is not null &&
        _clipboardSourceElement is not null;

    [RelayCommand(CanExecute = nameof(CanCopyOrDuplicateSelectedElement))]
    private void CopySelectedElement()
    {
        if (SelectedItem is null)
        {
            return;
        }

        _clipboardSourceElement = _hudScreenService.CloneElementForDuplicate(
            SelectedItem.Model,
            SelectedItem.Model.Id,
            offsetX: 0,
            offsetY: 0);
        _clipboardPasteCount = 0;
        PasteElementCommand.NotifyCanExecuteChanged();
        StatusMessage = $"'{SelectedItem.FriendlyName}' copiado. Usa Ctrl+V para pegar.";
    }

    [RelayCommand(CanExecute = nameof(CanPasteElement))]
    private void PasteElement()
    {
        if (_activeScreenDocument is null || _clipboardSourceElement is null)
        {
            return;
        }

        CommitInspectorUndoIfChanged();
        _clipboardPasteCount++;
        var step = 10.0 * _clipboardPasteCount;
        var baseName = _clipboardSourceElement.Kind == HudElementKind.Control
            ? _clipboardSourceElement.Id
            : _clipboardSourceElement.Kind.ToString();
        var newId = GenerateUniqueElementId(baseName);
        var cloneModel = _hudScreenService.CloneElementForDuplicate(_clipboardSourceElement, newId, step, step);
        InsertClonedElementWithUndo(cloneModel, $"Pegar {cloneModel.FriendlyName}");
    }

    [RelayCommand(CanExecute = nameof(CanCopyOrDuplicateSelectedElement))]
    private void DuplicateSelectedElement()
    {
        if (_activeScreenDocument is null || SelectedItem is null || !HudScreenParser.CanDuplicateElement(SelectedItem.Model))
        {
            return;
        }

        CommitInspectorUndoIfChanged();
        var baseName = SelectedItem.Model.Kind == HudElementKind.Control
            ? SelectedItem.Model.Id
            : SelectedItem.Model.Kind.ToString();
        var newId = GenerateUniqueElementId(baseName);
        var cloneModel = _hudScreenService.CloneElementForDuplicate(SelectedItem.Model, newId, 10.0, 10.0);
        InsertClonedElementWithUndo(cloneModel, $"Duplicar {SelectedItem.FriendlyName}");
    }

    private void InsertClonedElementWithUndo(HudVisualElement cloneModel, string description)
    {
        if (_activeScreenDocument is null)
        {
            return;
        }

        var itemVm = new HudCanvasItemViewModel(
            cloneModel,
            Project.RootDirectory,
            _layoutResolver,
            _schemeService,
            _clientSchemeDocument,
            _fontRegistry,
            _textureCache,
            _localizationService);
        itemVm.UpdateCanvasVisibility(ShowHiddenElements, showUserHiddenElements: ShowUserHiddenElements);

        _undoRedoService.RecordAndExecute(
            new AddHudElementAction(
                description,
                _activeScreenDocument,
                CanvasItems,
                itemVm,
                selected =>
                {
                    SyncContainerLayoutAndRefresh(itemVm);
                    RefreshAllCanvasVisibilities();
                    RefreshAspectOutOfBoundsIndicators();
                    SelectedItem = selected;
                    MarkDirty();
                }));

        StatusMessage = $"Elemento '{cloneModel.Id}' agregado (+10 px). Usa Ctrl+Z para deshacer.";
    }

    [RelayCommand]
    private void NudgeSelectedElement(CanvasNudgeRequest? request)
    {
        if (request is not { } delta ||
            SelectedItem is not { CanMoveOrResize: true } item)
        {
            return;
        }

        if (IsFindAGamePairActive(item))
        {
            var topBar = FindTopBarCanvasItem();
            var quit = FindTopBarChildCanvasItem("QuitButton");
            if (topBar is not null && quit is not null)
            {
                var beforeFind = item.CaptureSnapshot();
                var beforeTopBar = topBar.CaptureSnapshot();
                var beforeQuit = quit.CaptureSnapshot();

                ApplyFindAGamePairBounds(
                    item,
                    item.CanvasX + delta.DeltaX,
                    item.CanvasY + delta.DeltaY,
                    item.CanvasWidth,
                    item.CanvasHeight);
                SyncContainerLayoutAndRefresh(topBar);

                var pairChanges = new List<BatchElementSnapshotChange>
                {
                    new(item, beforeFind, item.CaptureSnapshot()),
                    new(topBar, beforeTopBar, topBar.CaptureSnapshot()),
                    new(quit, beforeQuit, quit.CaptureSnapshot())
                };

                _undoRedoService.RecordExecuted(
                    new BatchMoveElementsAction(
                        $"Mover {item.DisplayName}",
                        pairChanges,
                        () =>
                        {
                            SyncBatchRestoredTopBarOffsets(topBar, pairChanges);
                            SyncContainerLayoutAndRefresh(topBar);
                            RefreshAllCanvasVisibilities();
                            RefreshAspectOutOfBoundsIndicators();
                            SyncInspectorFromSelection();
                            MarkDirty();
                        }));

                RefreshAspectOutOfBoundsIndicators();
                SyncInspectorFromSelection();
                MarkDirty();
                return;
            }
        }

        CommitInspectorUndoIfChanged();
        var before = item.CaptureSnapshot();
        double nextX;
        double nextY;
        if (item.Model.IsNestedChild && HudChildBoundaryClamp.TryGetParentBounds(item.Model, out _))
        {
            var clamped = HudChildBoundaryClamp.ClampCanvasMove(
                item.Model,
                Math.Round(item.CanvasX + delta.DeltaX, 1),
                Math.Round(item.CanvasY + delta.DeltaY, 1),
                item.CanvasWidth,
                item.CanvasHeight,
                ActiveCanvasWidth,
                ActiveCanvasHeight);
            nextX = clamped.X;
            nextY = clamped.Y;
        }
        else
        {
            nextX = Math.Clamp(Math.Round(item.CanvasX + delta.DeltaX, 1), 0.0, Math.Max(0.0, ActiveCanvasWidth - item.CanvasWidth));
            nextY = Math.Clamp(Math.Round(item.CanvasY + delta.DeltaY, 1), 0.0, Math.Max(0.0, ActiveCanvasHeight - item.CanvasHeight));
        }

        item.PreviewBounds(nextX, nextY, item.CanvasWidth, item.CanvasHeight);
        item.CommitBoundsToModel(IsMinmodePreview, AutoAnchorByZoneEnabled);
        SyncContainerLayoutAndRefresh(item);
        RefreshNestedAncestorPreview(item);
        RefreshAspectOutOfBoundsIndicators();

        var after = item.CaptureSnapshot();
        _undoRedoService.RecordExecuted(
            new ModifyHudElementAction(
                $"Mover {item.DisplayName}",
                item,
                before,
                after,
                () =>
                {
                    SyncContainerLayoutAndRefresh(item);
                    RefreshNestedAncestorPreview(item);
                    RefreshAllCanvasVisibilities();
                    RefreshAspectOutOfBoundsIndicators();
                    SyncInspectorFromSelection();
                    MarkDirty();
                }));

        SyncInspectorFromSelection();
        MarkDirty();
    }

    [RelayCommand]
    private async Task OpenGlobalSettingsAsync()
    {
        RefreshGlobalColorSwatch();
        GlobalFontSelector.SyncFromUnderlying(GlobalFontFamily, _clientSchemeDocument);
        await _dialogService.ShowGlobalSettingsDialogAsync(this);
    }

    [RelayCommand]
    private Task ImportInspectorCustomFontAsync() =>
        ImportCustomFontCoreAsync(InspectorFontSelector, applyAsStyleKey: true);

    [RelayCommand]
    private Task ImportGlobalCustomFontAsync() =>
        ImportCustomFontCoreAsync(GlobalFontSelector, applyAsStyleKey: false);

    private async Task ImportCustomFontCoreAsync(CustomFontSelectorState targetSelector, bool applyAsStyleKey)
    {
        var sourcePath = _filePickerService.PickCustomFontFile();
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return;
        }

        if (_clientSchemeDocument is null)
        {
            var loaded = await _hudScreenService.LoadClientSchemeAsync(Project);
            if (loaded.IsSuccess && loaded.Value is not null)
            {
                _clientSchemeDocument = loaded.Value;
            }
        }

        var referenceKey = applyAsStyleKey ? InspectorFont : "Default";
        var result = await _fontRegistry.ImportAndRegisterCustomFontAsync(
            Project,
            sourcePath,
            _clientSchemeDocument,
            _hudScreenService,
            prepareSchemeBeforeSave: applyAsStyleKey
                ? (font, doc) => _schemeService.EnsureCustomSchemeFontStyle(doc, font.FamilyName, referenceKey)
                : null);

        if (result.IsFailure || result.Value is null)
        {
            await _dialogService.ShowMessageAsync(
                "Error al cargar fuente personalizada",
                result.ErrorMessage ?? "No se pudo importar la fuente seleccionada.",
                isError: true);
            return;
        }

        var imported = result.Value;
        RefreshFontSelectors();

        if (_clientSchemeDocument is not null)
        {
            foreach (var canvasItem in CanvasItems)
            {
                canvasItem.UpdateScheme(_clientSchemeDocument);
            }

            foreach (var cachedChild in _nestedChildVmCache.Values)
            {
                cachedChild.UpdateScheme(_clientSchemeDocument);
            }
        }

        targetSelector.ApplyCustomFontSelection(imported, _clientSchemeDocument);
        SelectedItem?.RefreshVisualBrushesAndFont();
        StatusMessage = $"Fuente personalizada '{imported.FamilyName}' importada en resource/fonts/ y lista en ClientScheme.res.";
    }

    private async Task PersistAndPropagateClientSchemeAsync()
    {
        if (_clientSchemeDocument is null)
        {
            return;
        }

        await _hudScreenService.SaveClientSchemeAsync(Project, _clientSchemeDocument);
        foreach (var canvasItem in CanvasItems)
        {
            canvasItem.UpdateScheme(_clientSchemeDocument);
        }

        foreach (var cachedChild in _nestedChildVmCache.Values)
        {
            cachedChild.UpdateScheme(_clientSchemeDocument);
        }
    }

    private void RefreshFontSelectors()
    {
        InspectorFontSelector.LoadOptions(
            Project.RootDirectory,
            _clientSchemeDocument,
            _fontRegistry.ReadFontFamilyName,
            fallbackPresets: ["Default", "HudFontMediumBold"]);

        GlobalFontSelector.LoadOptions(
            Project.RootDirectory,
            _clientSchemeDocument,
            _fontRegistry.ReadFontFamilyName,
            fallbackPresets: ["Verdana", "Segoe UI"]);

        RefreshBorderSelector();
    }

    private void RefreshBorderSelector()
    {
        AvailableBorders.Clear();
        AvailableBorders.Add("NoBorder");
        foreach (var borderName in _schemeService.ListBorderNames(_clientSchemeDocument))
        {
            if (!AvailableBorders.Contains(borderName, StringComparer.OrdinalIgnoreCase))
            {
                AvailableBorders.Add(borderName);
            }
        }

        if (SelectedItem is not null)
        {
            foreach (var extra in new[]
                     {
                         SelectedItem.Model.BorderName,
                         SelectedItem.Model.BorderDefaultName,
                         SelectedItem.Model.BorderArmedName
                     })
            {
                if (!string.IsNullOrWhiteSpace(extra) &&
                    !AvailableBorders.Contains(extra, StringComparer.OrdinalIgnoreCase))
                {
                    AvailableBorders.Add(extra.Trim());
                }
            }
        }
    }

    [RelayCommand]
    private async Task ConfirmAndApplyGlobalSettingsAsync()
    {
        await ApplyGlobalSettingsAsync();
        GlobalSettingsCloseRequested?.Invoke(true);
    }

    [RelayCommand]
    private void CancelGlobalSettings()
    {
        GlobalSettingsCloseRequested?.Invoke(false);
    }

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
            if (item.Model.SpecialTextOrFontModifiedByUser)
            {
                EnsureMedicLabelBoundsFitFont(item);
            }

            item.UpdateScheme(_clientSchemeDocument);
        }

        foreach (var cachedChild in _nestedChildVmCache.Values)
        {
            cachedChild.UpdateScheme(_clientSchemeDocument);
        }

        RefreshFontSelectors();
        GlobalFontSelector.SyncFromUnderlying(GlobalFontFamily, _clientSchemeDocument);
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
    private void ApplyDragSnap(HitboxSnapRequest? request)
    {
        if (request is null)
        {
            return;
        }

        if (!SnapToGuidesEnabled || request.DisableSnap)
        {
            ActiveSnapLines.Clear();
            var clamped = VguiLayoutResolver.ClampBoundsToCanvas(
                request.CandidateX,
                request.CandidateY,
                request.Width,
                request.Height,
                ActiveCanvasWidth,
                ActiveCanvasHeight);
            request.ApplyAdjustedPosition(clamped.X, clamped.Y);
            return;
        }

        var draggedItem = request.Target as HudCanvasItemViewModel;
        var draggedParentId = draggedItem?.Model.ParentContainerId;
        var otherTargets = new List<SnapBoundsRect>(CanvasItems.Count);
        foreach (var candidate in CanvasItems)
        {
            if (ReferenceEquals(candidate, draggedItem) ||
                !candidate.IsVisibleOnCanvas ||
                (SelectedItems.Count > 1 && SelectedItems.Contains(candidate)))
            {
                continue;
            }

            var isOwnParent = !string.IsNullOrWhiteSpace(draggedParentId) &&
                              candidate.Model.IsParentContainer &&
                              string.Equals(candidate.Model.Id, draggedParentId, StringComparison.OrdinalIgnoreCase);
            if (isOwnParent)
            {
                continue;
            }

            otherTargets.Add(new SnapBoundsRect(
                candidate.CanvasX,
                candidate.CanvasY,
                candidate.CanvasWidth,
                candidate.CanvasHeight,
                IsVisible: candidate.IsVisibleOnCanvas,
                IsExcludedParent: isOwnParent));
        }

        var snap = SnapGuideCalculator.ComputeSnap(
            new SnapBoundsRect(request.CandidateX, request.CandidateY, request.Width, request.Height),
            otherTargets,
            ActiveCanvasWidth,
            ActiveCanvasHeight);

        ActiveSnapLines.Clear();
        foreach (var guide in snap.Guides)
        {
            ActiveSnapLines.Add(guide);
        }

        if (draggedItem?.Model.IsNestedChild == true && HudChildBoundaryClamp.TryGetParentBounds(draggedItem.Model, out _))
        {
            var clamped = HudChildBoundaryClamp.ClampCanvasMove(
                draggedItem.Model,
                snap.X,
                snap.Y,
                request.Width,
                request.Height,
                ActiveCanvasWidth,
                ActiveCanvasHeight);
            request.ApplyAdjustedPosition(clamped.X, clamped.Y);
            return;
        }

        request.ApplyAdjustedPosition(snap.X, snap.Y);
    }

    [RelayCommand]
    private void ClearDragSnap() => ActiveSnapLines.Clear();

    [RelayCommand]
    private Task SaveAsync() => SaveCoreAsync();

    private async Task<bool> SaveCoreAsync()
    {
        CommitInspectorUndoIfChanged();
        if (_activeScreenDocument is null)
        {
            return false;
        }

        var result = await _hudScreenService.SaveScreenAsync(_activeScreenDocument);
        if (result.IsFailure)
        {
            await _dialogService.ShowMessageAsync("Error al guardar", result.ErrorMessage!, isError: true);
            return false;
        }

        HasUnsavedChanges = false;
        StatusMessage = $"Guardado en {_activeScreenDocument.RelativePath}.";
        return true;
    }

    private bool CanInstallToTf2Direct() => !IsInstallingToTf2;

    [RelayCommand(CanExecute = nameof(CanInstallToTf2Direct))]
    private async Task InstallToTf2DirectAsync()
    {
        if (IsInstallingToTf2)
        {
            return;
        }

        if (HasUnsavedChanges && _activeScreenDocument is not null)
        {
            var saved = await SaveCoreAsync();
            if (!saved)
            {
                return;
            }
        }

        var detection = await _tf2InstallationService.DetectAsync();
        await RefreshTf2ConfigurationStatusAsync(detection);

        if (!detection.IsValid || string.IsNullOrWhiteSpace(detection.CustomDirectory))
        {
            var pickNow = await _dialogService.ConfirmActionAsync(
                "Carpeta de TF2 no configurada",
                "Aún no se ha detectado la carpeta 'tf/custom/' de Team Fortress 2.\n\n¿Deseas seleccionarla ahora?");
            if (!pickNow)
            {
                return;
            }

            await ConfigureTf2FolderAsync();
            detection = await _tf2InstallationService.DetectAsync();
            await RefreshTf2ConfigurationStatusAsync(detection);
            if (!detection.IsValid || string.IsNullOrWhiteSpace(detection.CustomDirectory))
            {
                return;
            }
        }

        var customDir = detection.CustomDirectory;
        var conflicts = _hudScreenService.DetectConflictingCustomHuds(customDir, Project.Name);
        if (conflicts.Count > 0)
        {
            var proceed = await _dialogService.ConfirmActionAsync(
                "Otro HUD detectado en tf/custom/",
                $"Se encontró otro HUD instalado en tf/custom: {string.Join(", ", conflicts)}.\n\n¿Deseas instalar '{Project.Name}' de todas formas?");
            if (!proceed)
            {
                return;
            }
        }

        var targetDir = Path.Combine(customDir, Project.Name);
        if (Directory.Exists(targetDir))
        {
            var overwrite = await _dialogService.ConfirmActionAsync(
                "Sobrescribir HUD en tf/custom/",
                $"Ya existe '{Project.Name}' en:\n{targetDir}\n\nSe creará automáticamente una copia de seguridad en Backups/ antes de actualizarlo. ¿Continuar?");
            if (!overwrite)
            {
                return;
            }
        }

        IsInstallingToTf2 = true;
        InstallProgressPercentage = 0;
        InstallProgressStage = "Validando proyecto HUD...";
        try
        {
            var progressReporter = new Progress<HudExportProgress>(p =>
            {
                InstallProgressPercentage = p.Percentage;
                InstallProgressStage = string.IsNullOrWhiteSpace(p.Detail)
                    ? p.Stage
                    : $"{p.Stage} ({p.Detail})";
                StatusMessage = $"{p.Stage} ({p.Percentage}%)";
            });

            var installResult = await _hudScreenService.InstallToCustomAsync(
                Project,
                customDir,
                progress: progressReporter,
                differentialOnly: true);
            IsInstallingToTf2 = false;
            if (installResult.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error al instalar en TF2", installResult.ErrorMessage!, isError: true);
                return;
            }

            var info = installResult.Value!;
            if (File.Exists(Path.Combine(info.InstalledDirectory, "cfg", "tf2studio_autoexec.cfg")))
            {
                var conflictReport = _hudScreenService.InspectAutoexecConflicts(customDir, Project.Name);
                if (conflictReport.TfCfgAutoexecExists && !conflictReport.TfCfgAutoexecAlreadyExecsTf2Studio)
                {
                    var addExec = await _dialogService.ConfirmActionAsync(
                        "autoexec.cfg existente en tf/cfg/",
                        $"Se encontró '{conflictReport.TfCfgAutoexecPath}'. ¿Deseas añadir 'exec tf2studio_autoexec' protegido con marcadores (con respaldo .bak)?");
                    if (addExec)
                    {
                        await _hudScreenService.EnsureTfAutoexecExecAsync(conflictReport.TfCfgAutoexecPath);
                    }
                }
            }

            StatusMessage = $"HUD instalado en {info.InstalledDirectory} ({info.FilesCopied} archivos · {info.SkippedUnchangedCount} sin cambios omitidos).";
            var summary = $"HUD instalado correctamente en:\n{info.InstalledDirectory}\n\nArchivos copiados: {info.FilesCopied}\nSin cambios omitidos: {info.SkippedUnchangedCount}";
            if (info.Warnings.Count > 0)
            {
                summary += "\n\nNotas y advertencias:\n" + string.Join("\n", info.Warnings);
            }

            await _dialogService.ShowMessageAsync("Instalación completada", summary);
        }
        finally
        {
            IsInstallingToTf2 = false;
        }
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

        await LoadAndNavigateAsync(filePath);
    }

    [RelayCommand]
    private async Task ImportHudFolderAsync()
    {
        var folderPath = _dialogService.SelectFolder("Seleccionar carpeta de HUD de TF2 (p. ej. toonhud, budhud, jullxhud)");
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            return;
        }

        await LoadAndNavigateAsync(folderPath);
    }

    private async Task LoadAndNavigateAsync(string fileOrFolderPath)
    {
        var loadResult = await _loadProjectUseCase.ExecuteAsync(fileOrFolderPath);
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
            _filePickerService,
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
        await EnsureLocalizationLoadedAsync();
        await RefreshTf2ConfigurationStatusAsync();
        foreach (var item in CanvasItems)
        {
            item.SyncFromModel();
        }
    }

    [RelayCommand]
    private async Task PickButtonStateColorAsync(string? targetKey)
    {
        if (SelectedItem is null || string.IsNullOrWhiteSpace(targetKey))
        {
            return;
        }

        var currentRaw = targetKey switch
        {
            "DefaultBg" => InspectorDefaultBgColor,
            "ArmedBg" => InspectorArmedBgColor,
            "DepressedBg" => InspectorDepressedBgColor,
            "DefaultFg" => InspectorDefaultFgColor,
            "ArmedFg" => InspectorArmedFgColor,
            "DepressedFg" => InspectorDepressedFgColor,
            "ImageDraw" => InspectorImageDrawColor,
            "ImageArmed" => InspectorImageArmedColor,
            _ => null
        };

        if (currentRaw is null)
        {
            return;
        }

        var resolved = _schemeService.ResolveColor(_clientSchemeDocument, currentRaw)?.ToRgbaString() ?? currentRaw;
        var picked = await _dialogService.ShowColorPickerDialogAsync(resolved);
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        switch (targetKey)
        {
            case "DefaultBg": InspectorDefaultBgColor = picked; break;
            case "ArmedBg": InspectorArmedBgColor = picked; break;
            case "DepressedBg": InspectorDepressedBgColor = picked; break;
            case "DefaultFg": InspectorDefaultFgColor = picked; break;
            case "ArmedFg": InspectorArmedFgColor = picked; break;
            case "DepressedFg": InspectorDepressedFgColor = picked; break;
            case "ImageDraw": InspectorImageDrawColor = picked; break;
            case "ImageArmed": InspectorImageArmedColor = picked; break;
        }

        CommitInspectorUndoIfChanged();
    }

    [RelayCommand]
    private async Task PickInspectorImageAsync()
    {
        if (SelectedItem is null)
        {
            return;
        }

        var selectedFile = _filePickerService.PickMediaFile(isGif: false);
        if (string.IsNullOrWhiteSpace(selectedFile))
        {
            return;
        }

        var importResult = await _hudScreenService.ImportMediaAssetAsync(Project, selectedFile);
        if (importResult.IsFailure)
        {
            await _dialogService.ShowMessageAsync("Error al importar imagen PNG", importResult.ErrorMessage!, isError: true);
            return;
        }

        if (!SelectedItem.Model.BgColorModifiedByUser &&
            string.IsNullOrWhiteSpace(SelectedItem.Model.BgColorRaw))
        {
            SelectedItem.Model.PaintBackground = false;
        }

        InspectorImagePath = importResult.Value!.VguiImageValue;
        CommitInspectorUndoIfChanged();
    }

    [RelayCommand]
    private void ClearInspectorImage()
    {
        if (SelectedItem is null)
        {
            return;
        }

        InspectorImagePath = string.Empty;
        CommitInspectorUndoIfChanged();
    }

    [RelayCommand]
    private void ToggleTheme() => _themeService.ToggleTheme();

    [RelayCommand]
    private void ActivateSelectionTool()
    {
        IsSelectionToolActive = true;
        IsMarqueeVisible = false;
        StatusMessage = "Herramienta Seleccionar activa.";
    }

    private void OnThemeChanged(object? sender, AppTheme theme) => UpdateThemeProperties(theme);

    private void UpdateThemeProperties(AppTheme theme)
    {
        IsLightTheme = theme == AppTheme.Light;
    }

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
    private async Task OpenClientSchemeEditorAsync()
    {
        if (_clientSchemeDocument is null)
        {
            var loaded = await _hudScreenService.LoadClientSchemeAsync(Project);
            if (loaded.IsFailure || loaded.Value is null)
            {
                await _dialogService.ShowMessageAsync(
                    "ClientScheme no disponible",
                    loaded.ErrorMessage ?? "No se encontró resource/clientscheme.res en este proyecto.",
                    isError: true);
                return;
            }

            _clientSchemeDocument = loaded.Value;
        }

        var editorVm = new ClientSchemeEditorViewModel(
            Project,
            _clientSchemeDocument,
            _hudScreenService,
            _schemeService,
            _dialogService,
            RefreshAfterClientSchemeChangeAsync,
            _filePickerService,
            _fontRegistry,
            _textureCache);

        await _dialogService.ShowClientSchemeEditorDialogAsync(editorVm);
    }

    private async Task RefreshAfterClientSchemeChangeAsync()
    {
        if (_clientSchemeDocument is null)
        {
            return;
        }

        _fontRegistry.InvalidateCache();
        await _fontRegistry.EnsureFontsLoadedAsync(Project.RootDirectory, _clientSchemeDocument);

        var globals = _schemeService.ReadGlobalSettings(_clientSchemeDocument);
        GlobalFontColorText = globals.FontColorRgba;
        GlobalFontFamily = globals.FontFamily;
        RefreshGlobalColorSwatch();

        RefreshFontSelectors();

        foreach (var item in CanvasItems)
        {
            if (item.Model.SpecialTextOrFontModifiedByUser)
            {
                EnsureMedicLabelBoundsFitFont(item);
            }

            item.UpdateScheme(_clientSchemeDocument);
        }

        foreach (var cachedChild in _nestedChildVmCache.Values)
        {
            cachedChild.UpdateScheme(_clientSchemeDocument);
        }

        SyncInspectorFromSelection();
        GlobalFontSelector.SyncFromUnderlying(GlobalFontFamily, _clientSchemeDocument);
        StatusMessage = "Colores y fuentes de ClientScheme.res actualizados en el lienzo.";
    }

    [RelayCommand]
    private Task OpenProjectExtrasAsync() => OpenProjectExtrasCoreAsync(initialTabIndex: 0);

    [RelayCommand]
    private Task OpenProjectCfgPreviewAsync() => OpenProjectExtrasCoreAsync(initialTabIndex: 6);

    private async Task OpenProjectExtrasCoreAsync(int initialTabIndex)
    {
        var openMainMenuScreen = _activeScreenDocument is not null &&
            string.Equals(
                _activeScreenDocument.RelativePath.Replace('\\', '/'),
                MenuBackgroundService.MainMenuRelativePath,
                StringComparison.OrdinalIgnoreCase)
            ? _activeScreenDocument
            : null;

        var extrasVm = new ProjectExtrasViewModel(
            Project,
            _projectRepository,
            _audioAssetService,
            _transparentViewmodelService,
            _hudCrosshairService,
            _menuBackgroundService,
            _startupAndMusicService,
            _imageDecodeService,
            _cfgGeneratorService,
            _audioPreviewService,
            _filePickerService,
            _dialogService,
            _activeScreenDocument?.HudLayoutDocument,
            openMainMenuScreen,
            initialTabIndex,
            _tf2InstallationService,
            _hudAnimationsService,
            _schemeService,
            _clientSchemeDocument);

        var applied = await _dialogService.ShowProjectExtrasDialogAsync(extrasVm);
        if (applied)
        {
            _isSyncingExtrasState = true;
            TransparentViewmodelsEnabled = Project.Extras?.Visual.TransparentViewmodelsEnabled ?? false;
            _isSyncingExtrasState = false;

            if (openMainMenuScreen is not null)
            {
                _textureCache.InvalidateMaterialCache();
                var bgItem = CanvasItems.FirstOrDefault(
                    item => string.Equals(item.Model.Id, "Background", StringComparison.OrdinalIgnoreCase));
                bgItem?.SyncFromModel(IsMinmodePreview);
                RefreshAllCanvasVisibilities();
                RefreshLayerItems();
            }

            var reloadedScheme = await _hudScreenService.LoadClientSchemeAsync(Project);
            if (reloadedScheme.IsSuccess && reloadedScheme.Value is not null)
            {
                _clientSchemeDocument = reloadedScheme.Value;
                RefreshFontSelectors();
            }

            StatusMessage = "Configuración de Proyecto guardada (sound/, materials/, media/, scripts/ y cfg/).";
        }
    }

    private async Task ToggleTransparentViewmodelsAsync(bool enabled)
    {
        try
        {
            Project.Extras ??= new ProjectExtrasConfig();
            Project.Extras.Visual.TransparentViewmodelsEnabled = enabled;
            Project.UpdatedAtUtc = DateTimeOffset.UtcNow;

            var saveResult = await _projectRepository.SaveAsync(Project);
            if (saveResult.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error al guardar proyecto", saveResult.ErrorMessage!, isError: true);
                return;
            }

            var vmResult = await _transparentViewmodelService.ApplyAsync(
                Project,
                Project.Extras.Visual,
                _activeScreenDocument?.HudLayoutDocument);
            if (vmResult.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error en Viewmodels transparentes", vmResult.ErrorMessage!, isError: true);
                return;
            }

            var cfgResult = await _cfgGeneratorService.GenerateAllAsync(Project, Project.Extras);
            if (cfgResult.IsFailure)
            {
                await _dialogService.ShowMessageAsync("Error al actualizar CFG", cfgResult.ErrorMessage!, isError: true);
                return;
            }

            StatusMessage = enabled
                ? "Viewmodels transparentes activados (hudlayout.res, material Refract y cfg/)."
                : "Viewmodels transparentes desactivados.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al alternar viewmodels transparentes.");
            await _dialogService.ShowMessageAsync("Error en Viewmodels", ex.Message, isError: true);
        }
    }

    private async Task InitializeEditorAsync()
    {
        var schemeResult = await _hudScreenService.LoadClientSchemeAsync(Project);
        if (schemeResult.IsSuccess && schemeResult.Value is not null)
        {
            _clientSchemeDocument = schemeResult.Value;

            var globals = _schemeService.ReadGlobalSettings(_clientSchemeDocument);
            GlobalFontColorText = globals.FontColorRgba;
            GlobalFontFamily = globals.FontFamily;
        }

        await _fontRegistry.EnsureFontsLoadedAsync(Project.RootDirectory, _clientSchemeDocument);
        RefreshFontSelectors();
        GlobalFontSelector.SyncFromUnderlying(GlobalFontFamily, _clientSchemeDocument);
        await _textureCache.EnsureInitializedAsync();
        await EnsureLocalizationLoadedAsync();
        await RefreshTf2ConfigurationStatusAsync();
        if (!string.IsNullOrWhiteSpace(Project.RootDirectory) && Directory.Exists(Project.RootDirectory))
        {
            Project.Extras ??= new ProjectExtrasConfig();
            Project.Extras.Animations ??= new HudAnimationsSettings();
            _hudAnimationsService.LoadFromProject(Project.RootDirectory, Project.Extras.Animations, _clientSchemeDocument);
        }

        RefreshProjectDiagnostics();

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
        var query = TreeSearchText?.Trim();
        var hasQuery = !string.IsNullOrWhiteSpace(query);

        ProjectTreeRoots.Clear();
        var rootNode = new HudTreeNodeViewModel(Project.Name)
        {
            IsExpanded = true
        };

        foreach (var group in HudScreenCatalog.All.GroupBy(s => s.Category))
        {
            var categoryNode = new HudTreeNodeViewModel(group.Key)
            {
                IsExpanded = true
            };

            foreach (var screen in group)
            {
                if (hasQuery &&
                    !screen.DisplayName.Contains(query!, StringComparison.OrdinalIgnoreCase) &&
                    !screen.RelativePath.Contains(query!, StringComparison.OrdinalIgnoreCase) &&
                    !screen.Id.Contains(query!, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var resolvedPath = _hudScreenService.ResolveScreenFilePath(Project, screen);
                var screenNode = new HudTreeNodeViewModel(screen.DisplayName, screen, resolvedPath is not null);
                if (SelectedScreen is not null &&
                    string.Equals(SelectedScreen.Id, screen.Id, StringComparison.OrdinalIgnoreCase))
                {
                    screenNode.IsSelected = true;
                }

                categoryNode.Children.Add(screenNode);
            }

            if (categoryNode.Children.Count > 0)
            {
                rootNode.Children.Add(categoryNode);
            }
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
        ClearCanvasItemsWithHooks();
        _nestedChildVmCache.Clear();
        CanvasInteractiveOverlayChildren.Clear();
        ScreenContextualGuides.Clear();
        OnPropertyChanged(nameof(HasScreenContextualGuides));
        _batchMoveStartSnapshots.Clear();
        _topBarLiveDragStartSnapshots.Clear();
        _inspectorPairedBaselines.Clear();
        ClearMultiSelectionState();
        IsMarqueeVisible = false;
        ActiveSnapLines.Clear();
        HoveredElement = null;
        SelectedItem = null;
        _undoRedoService.Clear();
        _viewportState.Reset();
        NotifyViewportChanged();

        SelectedScreen = definition;
        ActiveScreenTitle = definition.DisplayName;
        ActiveScreenRelativePath = definition.RelativePath;

        if (result.IsFailure)
        {
            _activeScreenDocument = null;
            IsDraggingCanvasElement = false;
            RelatedScreenOutlines.Clear();
            OnPropertyChanged(nameof(IsMainMenuScreenActive));
            OnPropertyChanged(nameof(IsModeSelectorScreenActive));
            OnPropertyChanged(nameof(IsActionButtonSelected));
            OnPropertyChanged(nameof(HasRelatedScreens));
            OnPropertyChanged(nameof(RelatedScreensTooltip));
            OnPropertyChanged(nameof(ShowRelatedScreenOverlay));
            StatusMessage = result.ErrorMessage ?? "No se pudo cargar la pantalla.";
            return;
        }

        if (treeNode is not null)
        {
            treeNode.ExistsInProject = true;
        }

        var loadedDocument = result.Value!;
        _activeScreenDocument = loadedDocument;
        ActiveScreenRelativePath = loadedDocument.RelativePath;
        IsDraggingCanvasElement = false;
        OnPropertyChanged(nameof(IsMainMenuScreenActive));
        OnPropertyChanged(nameof(IsModeSelectorScreenActive));
        OnPropertyChanged(nameof(IsActionButtonSelected));
        OnPropertyChanged(nameof(HasRelatedScreens));
        OnPropertyChanged(nameof(RelatedScreensTooltip));
        OnPropertyChanged(nameof(ShowRelatedScreenOverlay));
        if (IsMinmodePreview)
        {
            _hudScreenService.ResolveLayoutForMode(loadedDocument, true);
        }

        if (loadedDocument.HudLayoutContainer is { } hudLayoutContainer &&
            HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(hudLayoutContainer))
        {
            var containerVm = new HudCanvasItemViewModel(
                hudLayoutContainer,
                Project.RootDirectory,
                _layoutResolver,
                _schemeService,
                _clientSchemeDocument,
                _fontRegistry,
                _textureCache,
                _localizationService);
            if (IsMinmodePreview)
            {
                containerVm.SyncFromModel(true);
            }

            AddCanvasItemWithHook(containerVm);
        }

        foreach (var element in _activeScreenDocument.Elements)
        {
            if (!HudPreviewVisibilityPolicy.ShouldIncludeInEditorCanvas(element))
            {
                continue;
            }

            var itemVm = new HudCanvasItemViewModel(
                element,
                Project.RootDirectory,
                _layoutResolver,
                _schemeService,
                _clientSchemeDocument,
                _fontRegistry,
                _textureCache,
                _localizationService);
            if (IsMinmodePreview)
            {
                itemVm.SyncFromModel(true);
            }

            AddCanvasItemWithHook(itemVm);
        }

        RefreshTopBarDynamicPreviewPositions();
        RefreshTopBarLiveAnchors();
        RefreshAllCanvasVisibilities();
        await RefreshScreenContextualGuidesAsync(loadedDocument);
        RefreshAspectOutOfBoundsIndicators();
        SelectedItem = CanvasItems.FirstOrDefault(i => i.IsVisibleOnCanvas) ?? CanvasItems.FirstOrDefault();
        HasUnsavedChanges = false;
        RefreshMainMenuBackdropPreview();
        if (HasRelatedScreens)
        {
            await RefreshRelatedScreenOutlinesAsync();
        }
        else
        {
            RelatedScreenOutlines.Clear();
            OnPropertyChanged(nameof(ShowRelatedScreenOverlay));
        }
        RefreshActiveDiagnostics(loadedDocument);
        StatusMessage = loadedDocument.Warnings.Count > 0
            ? $"{definition.DisplayName}: {CanvasItems.Count} elementos cargados ({loadedDocument.Warnings.Count} aviso(s))."
            : $"{definition.DisplayName}: {CanvasItems.Count} elementos cargados desde {loadedDocument.RelativePath}.";
        _logger.LogInformation("Pantalla {Screen} cargada ({Count} elementos).", definition.DisplayName, CanvasItems.Count);
    }

    private void RefreshMainMenuBackdropPreview()
    {
        if (!IsMainMenuScreenActive)
        {
            MainMenuBackdropImageSource = null;
            return;
        }

        var hasVisibleBackgroundElement = CanvasItems.Any(i =>
            i.IsVisibleOnCanvas &&
            string.Equals(i.TechnicalId, "Background", StringComparison.OrdinalIgnoreCase) &&
            i.HasResolvedImage);
        if (hasVisibleBackgroundElement)
        {
            MainMenuBackdropImageSource = null;
            return;
        }

        var consoleDir = Path.Combine(Project.RootDirectory, "materials", "console");
        if (!Directory.Exists(consoleDir))
        {
            MainMenuBackdropImageSource = null;
            return;
        }

        var candidateNames = new List<string>
        {
            "background01_widescreen.vtf",
            "background01.vtf"
        };

        try
        {
            candidateNames.AddRange(
                Directory.EnumerateFiles(consoleDir, "background*_widescreen.vtf", SearchOption.TopDirectoryOnly)
                    .Select(Path.GetFileName)
                    .Where(n => !string.IsNullOrWhiteSpace(n))!);
            candidateNames.AddRange(
                Directory.EnumerateFiles(consoleDir, "background*.vtf", SearchOption.TopDirectoryOnly)
                    .Select(Path.GetFileName)
                    .Where(n => !string.IsNullOrWhiteSpace(n))!);
        }
        catch
        {
            // Ignorar errores de lectura de carpeta console/.
        }

        foreach (var fileName in candidateNames.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var fullPath = Path.Combine(consoleDir, fileName);
            if (!File.Exists(fullPath))
            {
                continue;
            }

            var vguiRef = $"../console/{Path.GetFileNameWithoutExtension(fileName)}";
            var resolved = _textureCache.ResolveTexture(Project.RootDirectory, vguiRef);
            if (resolved is not null)
            {
                MainMenuBackdropImageSource = resolved;
                return;
            }
        }

        MainMenuBackdropImageSource = null;
    }

    [RelayCommand]
    private void ToggleDiagnosticsDetails() =>
        AreDiagnosticsDetailsExpanded = !AreDiagnosticsDetailsExpanded;

    [RelayCommand]
    private void DismissDiagnosticsBanner() =>
        IsDiagnosticsDismissed = true;

    private void RefreshProjectDiagnostics()
    {
        _projectDiagnostics.Clear();
        var report = _hudScreenService.InspectProjectDiagnostics(Project);
        _projectDiagnostics.AddRange(report.Notices);
        RefreshActiveDiagnostics(_activeScreenDocument);
    }

    private void RefreshActiveDiagnostics(HudScreenDocument? screenDocument)
    {
        DiagnosticNotices.Clear();
        foreach (var notice in _projectDiagnostics)
        {
            DiagnosticNotices.Add(notice);
        }

        if (screenDocument is not null)
        {
            foreach (var warning in screenDocument.Warnings)
            {
                DiagnosticNotices.Add(new HudDiagnosticNotice(
                    "Screen.Warning",
                    "Aviso de pantalla",
                    warning,
                    screenDocument.RelativePath));
            }
        }

        HasDiagnosticNotices = DiagnosticNotices.Count > 0;
        if (HasDiagnosticNotices)
        {
            DiagnosticCountBadge = DiagnosticNotices.Count.ToString(CultureInfo.InvariantCulture);
            DiagnosticBannerSummary = DiagnosticNotices.Count == 1
                ? DiagnosticNotices[0].Message
                : $"{DiagnosticNotices[0].Title}: {DiagnosticNotices[0].Message} (+{DiagnosticNotices.Count - 1} más)";
        }
        else
        {
            DiagnosticCountBadge = string.Empty;
            DiagnosticBannerSummary = string.Empty;
            AreDiagnosticsDetailsExpanded = false;
        }
    }

    private void AddShapeElement(
        HudElementKind kind,
        string controlName,
        string? labelText,
        double width,
        double height,
        string? fgColor,
        string? bgColor,
        string? commandRaw = null)
    {
        if (_activeScreenDocument is null)
        {
            StatusMessage = "Abre primero una pantalla del árbol para agregar elementos.";
            return;
        }

        if (_activeScreenDocument.IsVirtualHudLayoutScreen)
        {
            StatusMessage = "En Killfeed se edita únicamente el bloque HudDeathNotice de scripts/hudlayout.res; ajusta sus propiedades en el panel derecho.";
            return;
        }

        if (kind == HudElementKind.ActionButton && !IsMainMenuScreenActive)
        {
            StatusMessage = "El Botón de acción TF2 solo se puede agregar en Menú principal (mainmenuoverride.res).";
            return;
        }

        var id = GenerateUniqueElementId(kind.ToString());
        var centerX = Math.Round((_layoutResolver.CanvasWidth - width) / 2.0);
        var centerY = Math.Round((_layoutResolver.CanvasHeight - height) / 2.0);
        var halfW = (int)Math.Round(width / 2.0);
        var halfH = (int)Math.Round(height / 2.0);

        var parentContainer = CanvasItems.FirstOrDefault(c => c.Model.IsParentContainer && !c.Model.IsRootScreenLocked);
        var containerId = parentContainer?.Model.Id;
        var offsetX = parentContainer?.CanvasX ?? 0.0;
        var offsetY = parentContainer?.CanvasY ?? 0.0;
        var containerW = parentContainer?.CanvasWidth ?? _layoutResolver.CanvasWidth;
        var containerH = parentContainer?.CanvasHeight ?? _layoutResolver.CanvasHeight;

        var model = new HudVisualElement
        {
            Id = id,
            ControlName = controlName,
            FieldName = id,
            Kind = kind,
            XPosRaw = parentContainer is not null
                ? _layoutResolver.ToVguiCoordinate(centerX - offsetX, containerW, width)
                : $"c-{halfW}",
            YPosRaw = parentContainer is not null
                ? _layoutResolver.ToVguiCoordinate(centerY - offsetY, containerH, height)
                : $"c-{halfH}",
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
            BgColorModifiedByUser = kind == HudElementKind.ActionButton,
            FillColorRaw = kind is HudElementKind.Rectangle or HudElementKind.Circle ? bgColor : null,
            Font = kind == HudElementKind.Text
                ? "HudFontMediumBold"
                : kind == HudElementKind.ActionButton
                    ? "HudFontSmallBold"
                    : null,
            LabelText = labelText,
            CommandRaw = commandRaw,
            TextAlignmentRaw = kind == HudElementKind.ActionButton ? "center" : null,
            Alpha = 255,
            ParentContainerId = containerId,
            ParentOffsetX = offsetX,
            ParentOffsetY = offsetY,
            ParentContainerWidth = parentContainer is not null ? containerW : null,
            ParentContainerHeight = parentContainer is not null ? containerH : null,
            IsAddedByEditor = true
        };

        var itemVm = new HudCanvasItemViewModel(
            model,
            Project.RootDirectory,
            _layoutResolver,
            _schemeService,
            _clientSchemeDocument,
            _fontRegistry,
            _textureCache,
            _localizationService);
        itemVm.UpdateCanvasVisibility(ShowHiddenElements, showUserHiddenElements: ShowUserHiddenElements);

        _undoRedoService.RecordAndExecute(
            new AddHudElementAction(
                $"Agregar {kind}",
                _activeScreenDocument,
                CanvasItems,
                itemVm,
                selected =>
                {
                    SyncContainerLayoutAndRefresh(itemVm);
                    RefreshAllCanvasVisibilities();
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
        var centerX = Math.Round((_layoutResolver.CanvasWidth - size) / 2.0);
        var centerY = Math.Round((_layoutResolver.CanvasHeight - size) / 2.0);

        var parentContainer = CanvasItems.FirstOrDefault(c => c.Model.IsParentContainer && !c.Model.IsRootScreenLocked);
        var containerId = parentContainer?.Model.Id;
        var offsetX = parentContainer?.CanvasX ?? 0.0;
        var offsetY = parentContainer?.CanvasY ?? 0.0;
        var containerW = parentContainer?.CanvasWidth ?? _layoutResolver.CanvasWidth;
        var containerH = parentContainer?.CanvasHeight ?? _layoutResolver.CanvasHeight;

        var model = new HudVisualElement
        {
            Id = id,
            ControlName = "ImagePanel",
            FieldName = id,
            Kind = kind,
            XPosRaw = parentContainer is not null
                ? _layoutResolver.ToVguiCoordinate(centerX - offsetX, containerW, size)
                : $"c-{halfSize}",
            YPosRaw = parentContainer is not null
                ? _layoutResolver.ToVguiCoordinate(centerY - offsetY, containerH, size)
                : $"c-{halfSize}",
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
            ParentContainerId = containerId,
            ParentOffsetX = offsetX,
            ParentOffsetY = offsetY,
            ParentContainerWidth = parentContainer is not null ? containerW : null,
            ParentContainerHeight = parentContainer is not null ? containerH : null,
            IsAddedByEditor = true
        };

        var itemVm = new HudCanvasItemViewModel(
            model,
            Project.RootDirectory,
            _layoutResolver,
            _schemeService,
            _clientSchemeDocument,
            _fontRegistry,
            _textureCache,
            _localizationService);
        itemVm.UpdateCanvasVisibility(ShowHiddenElements, showUserHiddenElements: ShowUserHiddenElements);

        _undoRedoService.RecordAndExecute(
            new AddHudElementAction(
                $"Insertar {(imported.IsGif ? "GIF" : "PNG")}",
                _activeScreenDocument,
                CanvasItems,
                itemVm,
                selected =>
                {
                    SyncContainerLayoutAndRefresh(itemVm);
                    RefreshAllCanvasVisibilities();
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
            _inspectorPairedBaselines.Clear();
            if (SelectedItem is null)
            {
                _inspectorBaseline = null;
                InspectorBgColor = string.Empty;
                InspectorFgColor = string.Empty;
                InspectorFont = string.Empty;
                InspectorFontSelector.SyncFromUnderlying(string.Empty, _clientSchemeDocument);
                InspectorWidth = 0;
                InspectorHeight = 0;
                InspectorOpacityPercent = 100;
                InspectorX = 0;
                InspectorY = 0;
                InspectorLabelText = string.Empty;
                InspectorVisible = true;
                InspectorActionCommand = string.Empty;
                InspectorImagePath = string.Empty;
                SelectedImageFitModeIndex = 0;
                InspectorDefaultBgColor = string.Empty;
                InspectorArmedBgColor = string.Empty;
                InspectorDepressedBgColor = string.Empty;
                InspectorDefaultFgColor = string.Empty;
                InspectorArmedFgColor = string.Empty;
                InspectorDepressedFgColor = string.Empty;
                InspectorImageDrawColor = string.Empty;
                InspectorImageArmedColor = string.Empty;
                InspectorBorder = string.Empty;
                InspectorBorderDefault = string.Empty;
                InspectorBorderArmed = string.Empty;
                InspectorPaintBackgroundType = string.Empty;
                InspectorHorizontalAnchor = HudHorizontalAnchor.Left;
                InspectorVerticalAnchor = HudVerticalAnchor.Top;
                InspectorAnchorOffsetX = 0;
                InspectorAnchorOffsetY = 0;
                InspectorXPosExpression = "0";
                InspectorYPosExpression = "0";
                InspectorIsFullWidth = false;
                InspectorIsFullHeight = false;
                InspectorWideExpression = "80";
                InspectorTallExpression = "32";
                InspectorPinToSibling = NoneSiblingOption;
                InspectorPinToSiblingCorner = "0";
                InspectorPinCornerToSibling = "0";
                HasSelectedItemOutOfBoundsNotice = false;
                SelectedItemOutOfBoundsNotice = string.Empty;
                AvailableSiblingTargets.Clear();
                ClearPinToSiblingCommand.NotifyCanExecuteChanged();
                RebuildInspectorChildrenAndBreadcrumbs();
                RefreshSelectedCapabilities();
                RefreshInspectorSwatches();
                return;
            }

            _inspectorBaseline = SelectedItem.CaptureSnapshot();
            if (IsFindAGamePairActive(SelectedItem))
            {
                _inspectorPairedBaselines[SelectedItem] = _inspectorBaseline;
                if (FindTopBarCanvasItem() is { } pairTopBar)
                {
                    _inspectorPairedBaselines[pairTopBar] = pairTopBar.CaptureSnapshot();
                }

                if (FindTopBarChildCanvasItem("QuitButton") is { } pairQuit)
                {
                    _inspectorPairedBaselines[pairQuit] = pairQuit.CaptureSnapshot();
                }
            }

            InspectorBgColor = SelectedItem.BgColorText;
            InspectorFgColor = SelectedItem.FgColorText;
            InspectorFont = SelectedItem.Font;
            InspectorFontSelector.SyncFromUnderlying(SelectedItem.Font, _clientSchemeDocument);
            InspectorWidth = SelectedItem.CanvasWidth;
            InspectorHeight = SelectedItem.CanvasHeight;
            InspectorOpacityPercent = SelectedItem.OpacityPercent;
            InspectorX = ToInspectorX(SelectedItem);
            InspectorY = ToInspectorY(SelectedItem);
            InspectorLabelText = SelectedItem.LabelText;
            InspectorVisible = SelectedItem.Visible;
            InspectorActionCommand = SelectedItem.Model.CommandRaw ?? string.Empty;
            var (imgTarget, imgParent, _) = GetImageEditTarget(SelectedItem);
            InspectorImagePath = imgTarget.Image ?? string.Empty;
            SelectedImageFitModeIndex = (int)HudImageFitCalculator.InferFitMode(imgTarget, imgParent);
            InspectorDefaultBgColor = SelectedItem.Model.DefaultBgColorRaw ?? string.Empty;
            InspectorArmedBgColor = SelectedItem.Model.ArmedBgColorRaw ?? string.Empty;
            InspectorDepressedBgColor = SelectedItem.Model.DepressedBgColorRaw ?? string.Empty;
            InspectorDefaultFgColor = SelectedItem.Model.DefaultFgColorRaw ?? string.Empty;
            InspectorArmedFgColor = SelectedItem.Model.ArmedFgColorRaw ?? string.Empty;
            InspectorDepressedFgColor = SelectedItem.Model.DepressedFgColorRaw ?? string.Empty;
            InspectorImageDrawColor = SelectedItem.Model.ImageDrawColorRaw ?? string.Empty;
            InspectorImageArmedColor = SelectedItem.Model.ImageArmedColorRaw ?? string.Empty;
            InspectorBorder = SelectedItem.Model.BorderName ?? string.Empty;
            InspectorBorderDefault = SelectedItem.Model.BorderDefaultName ?? string.Empty;
            InspectorBorderArmed = SelectedItem.Model.BorderArmedName ?? string.Empty;
            InspectorPaintBackgroundType = SelectedItem.Model.PaintBackgroundTypeRaw ?? string.Empty;
            RefreshBorderSelector();

            AvailableSiblingTargets.Clear();
            AvailableSiblingTargets.Add(NoneSiblingOption);
            foreach (var candidate in CanvasItems.Where(c =>
                         !ReferenceEquals(c, SelectedItem) &&
                         !c.Model.IsParentContainer &&
                         !c.Model.IsRootScreenLocked))
            {
                AvailableSiblingTargets.Add(candidate.Model.Id);
            }

            if (!string.IsNullOrWhiteSpace(SelectedItem.Model.PinToSibling) &&
                !AvailableSiblingTargets.Any(t => string.Equals(t, SelectedItem.Model.PinToSibling, StringComparison.OrdinalIgnoreCase)))
            {
                AvailableSiblingTargets.Add(SelectedItem.Model.PinToSibling);
            }

            InspectorPinToSibling = string.IsNullOrWhiteSpace(SelectedItem.Model.PinToSibling)
                ? NoneSiblingOption
                : SelectedItem.Model.PinToSibling!;
            InspectorPinToSiblingCorner = string.IsNullOrWhiteSpace(SelectedItem.Model.PinToSiblingCorner)
                ? "0"
                : SelectedItem.Model.PinToSiblingCorner!;
            InspectorPinCornerToSibling = string.IsNullOrWhiteSpace(SelectedItem.Model.PinCornerToSibling)
                ? "0"
                : SelectedItem.Model.PinCornerToSibling!;

            SyncInspectorAnchorFieldsCore(SelectedItem);
            ClearPinToSiblingCommand.NotifyCanExecuteChanged();

            if (SelectedItem.Model.IsKillfeedPanel)
            {
                KillfeedMaxNotices = SelectedItem.Model.MaxDeathNotices;
                KillfeedLineHeight = SelectedItem.Model.LineHeight;
                KillfeedLineSpacing = SelectedItem.Model.LineSpacing;
                KillfeedCornerGap = SelectedItem.Model.CornerGap;
                KillfeedRightJustify = SelectedItem.Model.RightJustify;
                KillfeedBaseBgColor = SelectedItem.Model.BaseBackgroundColorRaw ?? "46 43 42 220";
                KillfeedLocalBgColor = SelectedItem.Model.LocalBackgroundColorRaw ?? "245 229 196 200";
                KillfeedTeamBlueColor = SelectedItem.Model.TeamBlueColorRaw ?? "HUDBlueTeamSolid";
                KillfeedTeamRedColor = SelectedItem.Model.TeamRedColorRaw ?? "HUDRedTeamSolid";
            }

            if (SelectedItem.Model.IsDamageAccountPanel)
            {
                DamagePositiveColor = SelectedItem.Model.PositiveColorRaw ?? "0 255 0 255";
                DamageNegativeColor = SelectedItem.Model.NegativeColorRaw ?? "255 0 0 255";
                DamageFont = SelectedItem.Model.DeltaItemFont ?? "HudFontSmall";
                DamageFontBig = SelectedItem.Model.DeltaItemFontBig ?? "HudFontMedium";
                DamageLifetime = SelectedItem.Model.DeltaLifetimeRaw ?? "1.5";
                DamageTextX = SelectedItem.Model.TextXRaw ?? "0";
                DamageTextY = SelectedItem.Model.TextYRaw ?? "0";
                DamageEndY = SelectedItem.Model.DeltaItemEndYRaw ?? "0";
            }

            RebuildInspectorChildrenAndBreadcrumbs();
            RefreshSelectedCapabilities();
            RefreshInspectorSwatches();
        }
        finally
        {
            _isSyncingInspector = false;
        }
    }

    private void RebuildInspectorChildrenAndBreadcrumbs()
    {
        InspectorChildElements.Clear();
        BreadcrumbPath.Clear();

        if (SelectedItem is null)
        {
            OnPropertyChanged(nameof(HasInspectorChildElements));
            OnPropertyChanged(nameof(HasBreadcrumbNavigation));
            return;
        }

        foreach (var child in GetNavigableChildren(SelectedItem))
        {
            InspectorChildElements.Add(child);
        }

        var crumbs = new List<HudBreadcrumbItem>();
        var cursor = SelectedItem;
        var guard = 0;
        while (cursor is not null && guard++ < 8)
        {
            crumbs.Add(new HudBreadcrumbItem(cursor.FriendlyName, cursor));
            if (cursor.Model.ParentContainerElement is { } parentModel)
            {
                cursor = GetOrCreateChildCanvasItem(parentModel);
            }
            else if (!string.IsNullOrWhiteSpace(cursor.Model.ParentContainerId))
            {
                cursor = CanvasItems.FirstOrDefault(c =>
                    c.Model.IsParentContainer &&
                    string.Equals(c.Model.Id, cursor.Model.ParentContainerId, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                cursor = null;
            }
        }

        crumbs.Reverse();
        foreach (var crumb in crumbs)
        {
            BreadcrumbPath.Add(crumb);
        }

        OnPropertyChanged(nameof(HasInspectorChildElements));
        OnPropertyChanged(nameof(HasBreadcrumbNavigation));
    }

    private void RefreshSelectedCapabilities()
    {
        _selectedCapabilities = SelectedItem?.Model.GetCapabilities(InspectorChildElements.Count > 0);
        OnPropertyChanged(nameof(SelectedCategoryDisplayName));
        OnPropertyChanged(nameof(InspectorSupportsText));
        OnPropertyChanged(nameof(InspectorSupportsFont));
        OnPropertyChanged(nameof(InspectorSupportsImage));
        OnPropertyChanged(nameof(InspectorSupportsButtonStates));
        OnPropertyChanged(nameof(InspectorSupportsButtonImageColors));
        OnPropertyChanged(nameof(InspectorSupportsImageDrawColor));
        OnPropertyChanged(nameof(InspectorSupportsBackgroundColor));
        OnPropertyChanged(nameof(InspectorSupportsForegroundColor));
        OnPropertyChanged(nameof(InspectorSupportsBorder));
        OnPropertyChanged(nameof(InspectorSupportsPaintBackgroundType));
        OnPropertyChanged(nameof(CanMaterializeInheritedBlock));
        OnPropertyChanged(nameof(CanMaterializeSubImage));
    }

    private HudCanvasItemViewModel GetOrCreateChildCanvasItem(HudVisualElement childModel)
    {
        var canvasExisting = CanvasItems.FirstOrDefault(c => ReferenceEquals(c.Model, childModel));
        if (canvasExisting is not null)
        {
            return canvasExisting;
        }

        if (_nestedChildVmCache.TryGetValue(childModel, out var cached))
        {
            return cached;
        }

        var vm = new HudCanvasItemViewModel(
            childModel,
            Project.RootDirectory,
            _layoutResolver,
            _schemeService,
            _clientSchemeDocument,
            _fontRegistry,
            _textureCache,
            _localizationService);
        vm.IsAnnotatedMenuScreen = IsCurrentScreenAnnotatedMenu;
        _nestedChildVmCache[childModel] = vm;
        return vm;
    }

    private List<HudCanvasItemViewModel> GetNavigableChildren(HudCanvasItemViewModel? item)
    {
        var result = new List<HudCanvasItemViewModel>();
        if (item is null)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var screenChild in CanvasItems.Where(c =>
                     !ReferenceEquals(c, item) &&
                     string.Equals(c.Model.ParentContainerId, item.Model.Id, StringComparison.OrdinalIgnoreCase)))
        {
            if (seen.Add(screenChild.Model.Id))
            {
                result.Add(screenChild);
            }
        }

        foreach (var nested in item.Model.NestedChildren)
        {
            var vm = GetOrCreateChildCanvasItem(nested);
            if (seen.Add(vm.Model.Id))
            {
                result.Add(vm);
            }
        }

        return result;
    }

    private void RefreshNestedAncestorPreview(HudCanvasItemViewModel item)
    {
        if (!item.Model.IsNestedChild || _activeScreenDocument is null)
        {
            return;
        }

        var rootModel = item.Model;
        while (rootModel.ParentContainerElement is { } parentModel)
        {
            rootModel = parentModel;
        }

        _hudScreenService.EnsureElementMaterialized(_activeScreenDocument, rootModel);
        SyncModifiedTreeToVdf(_activeScreenDocument, rootModel);

        var previewSource = rootModel.SourceBlock ?? rootModel.PreviewTemplateBlock;
        if (previewSource is not null)
        {
            HudScreenParser.PopulateSubElements(_layoutResolver, rootModel, previewSource, useMinmode: IsMinmodePreview);
        }

        var rootVm = CanvasItems.FirstOrDefault(c => ReferenceEquals(c.Model, rootModel));
        rootVm?.SyncFromModel(IsMinmodePreview);
        item.RefreshVisualBrushesAndFont();
    }

    private void SyncModifiedTreeToVdf(HudScreenDocument screenDoc, HudVisualElement node)
    {
        if (node.HasAnyUserEdits)
        {
            _hudScreenService.SyncElementToVdf(screenDoc, node);
            return;
        }

        foreach (var child in node.NestedChildren)
        {
            SyncModifiedTreeToVdf(screenDoc, child);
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

        InspectorDefaultBgSwatchBrush = ResolveInspectorColorSwatch(InspectorDefaultBgColor, Colors.Transparent);
        InspectorArmedBgSwatchBrush = ResolveInspectorColorSwatch(InspectorArmedBgColor, Colors.Transparent);
        InspectorDepressedBgSwatchBrush = ResolveInspectorColorSwatch(InspectorDepressedBgColor, Colors.Transparent);
        InspectorDefaultFgSwatchBrush = ResolveInspectorColorSwatch(InspectorDefaultFgColor, Color.FromRgb(235, 226, 202));
        InspectorArmedFgSwatchBrush = ResolveInspectorColorSwatch(InspectorArmedFgColor, Colors.White);
        InspectorDepressedFgSwatchBrush = ResolveInspectorColorSwatch(InspectorDepressedFgColor, Color.FromRgb(235, 226, 202));
        InspectorImageDrawSwatchBrush = ResolveInspectorColorSwatch(InspectorImageDrawColor, Colors.White);
        InspectorImageArmedSwatchBrush = ResolveInspectorColorSwatch(InspectorImageArmedColor, Colors.White);
    }

    private Brush ResolveInspectorColorSwatch(string? raw, Color fallback)
    {
        var resolved = _schemeService.ResolveColor(_clientSchemeDocument, raw);
        return CreateFrozenSwatch(resolved is not null
            ? resolved.Value
            : new HudColor(fallback.R, fallback.G, fallback.B, fallback.A));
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

        if (_inspectorPairedBaselines.Count > 1)
        {
            var pairedChanges = new List<BatchElementSnapshotChange>(_inspectorPairedBaselines.Count);
            foreach (var (pairedItem, pairedBefore) in _inspectorPairedBaselines)
            {
                var pairedAfter = pairedItem.CaptureSnapshot();
                if (!Equals(pairedBefore, pairedAfter))
                {
                    pairedChanges.Add(new BatchElementSnapshotChange(pairedItem, pairedBefore, pairedAfter));
                }
            }

            _inspectorPairedBaselines.Clear();
            if (pairedChanges.Count > 1)
            {
                var pairedContainer = FindTopBarCanvasItem() ?? SelectedItem;
                _inspectorBaseline = SelectedItem.CaptureSnapshot();
                _undoRedoService.RecordExecuted(
                    new BatchMoveElementsAction(
                        $"Editar {SelectedItem.DisplayName} (sincronizado)",
                        pairedChanges,
                        () =>
                        {
                            SyncBatchRestoredTopBarOffsets(FindTopBarCanvasItem(), pairedChanges);
                            SyncContainerLayoutAndRefresh(pairedContainer);
                            RefreshAllCanvasVisibilities();
                            SyncInspectorFromSelection();
                            MarkDirty();
                        }));

                RefreshAllCanvasVisibilities();
                return;
            }
        }

        _inspectorPairedBaselines.Clear();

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
                    SyncContainerLayoutAndRefresh(item);
                    RefreshNestedAncestorPreview(item);
                    RefreshAllCanvasVisibilities();
                    SyncInspectorFromSelection();
                    MarkDirty();
                }));

        RefreshNestedAncestorPreview(item);
        RefreshAllCanvasVisibilities();
    }

    private void SyncContainerLayoutAndRefresh(HudCanvasItemViewModel? changedItem)
    {
        if (changedItem?.Model.IsParentContainer == true)
        {
            SyncChildrenOffsetFromContainer(changedItem);
        }

        if (_activeScreenDocument is null)
        {
            return;
        }

        _hudScreenService.SyncContainerLayout(_activeScreenDocument);
        var container = _activeScreenDocument.HudLayoutContainer
            ?? _activeScreenDocument.Elements.FirstOrDefault(e => e.IsParentContainer);
        if (container is not null)
        {
            var containerVm = CanvasItems.FirstOrDefault(c => ReferenceEquals(c.Model, container));
            containerVm?.SyncFromModel(IsMinmodePreview);
        }

        if (IsModeSelectorScreenActive)
        {
            var mmItem = CanvasItems.FirstOrDefault(c => string.Equals(c.Model.Id, "MMDashboard", StringComparison.OrdinalIgnoreCase));
            mmItem?.SyncFromModel(IsMinmodePreview);
        }

        RefreshTopBarDynamicPreviewPositions();
        RefreshTopBarLiveAnchors();
        RefreshAspectOutOfBoundsIndicators();
        RefreshSelectionOverlay();
        RefreshHoverOverlay();
    }

    private void ApplyExplicitCoordinateAnchor(
        string description,
        Action<HudCanvasItemViewModel> mutate,
        bool reResolveScreenLayout = false)
    {
        if (SelectedItem is null)
        {
            return;
        }

        CommitInspectorUndoIfChanged();
        var item = SelectedItem;
        var before = item.CaptureSnapshot();

        mutate(item);
        if (reResolveScreenLayout && _activeScreenDocument is not null)
        {
            _hudScreenService.ResolveLayoutForMode(_activeScreenDocument, IsMinmodePreview);
            foreach (var vm in CanvasItems)
            {
                vm.SyncFromModel(IsMinmodePreview);
            }

            foreach (var nestedVm in _nestedChildVmCache.Values)
            {
                nestedVm.SyncFromModel(IsMinmodePreview);
            }
        }
        else
        {
            var containerW = item.Model.ParentContainerWidth ?? ActiveCanvasWidth;
            var containerH = item.Model.ParentContainerHeight ?? ActiveCanvasHeight;
            var resolved = _layoutResolver.ResolveElement(
                item.Model.XPosRaw,
                item.Model.YPosRaw,
                item.Model.WideRaw,
                item.Model.TallRaw,
                item.Model.XPosMinmodeRaw,
                item.Model.YPosMinmodeRaw,
                item.Model.WideMinmodeRaw,
                item.Model.TallMinmodeRaw,
                IsMinmodePreview,
                containerW,
                containerH);
            item.Model.CanvasX = Math.Round(item.Model.ParentOffsetX + resolved.X, 1);
            item.Model.CanvasY = Math.Round(item.Model.ParentOffsetY + resolved.Y, 1);
            item.Model.CanvasWidth = resolved.Width;
            item.Model.CanvasHeight = resolved.Height;
            item.SyncFromModel(IsMinmodePreview);
        }

        SyncContainerLayoutAndRefresh(item);
        RefreshNestedAncestorPreview(item);
        RefreshAspectOutOfBoundsIndicators();
        SyncInspectorAnchorFieldsOnly();

        var after = item.CaptureSnapshot();
        _inspectorBaseline = after;

        _undoRedoService.RecordExecuted(
            new ModifyHudElementAction(
                description,
                item,
                before,
                after,
                () =>
                {
                    if (reResolveScreenLayout && _activeScreenDocument is not null)
                    {
                        _hudScreenService.ResolveLayoutForMode(_activeScreenDocument, IsMinmodePreview);
                    }

                    SyncContainerLayoutAndRefresh(item);
                    RefreshNestedAncestorPreview(item);
                    RefreshAllCanvasVisibilities();
                    RefreshAspectOutOfBoundsIndicators();
                    SyncInspectorFromSelection();
                    MarkDirty();
                }));

        MarkDirty();
    }

    private void SyncInspectorAnchorFieldsOnly()
    {
        if (SelectedItem is null)
        {
            return;
        }

        var prevSync = _isSyncingInspector;
        _isSyncingInspector = true;
        try
        {
            InspectorWidth = SelectedItem.CanvasWidth;
            InspectorHeight = SelectedItem.CanvasHeight;
            InspectorX = ToInspectorX(SelectedItem);
            InspectorY = ToInspectorY(SelectedItem);
            SyncInspectorAnchorFieldsCore(SelectedItem);
        }
        finally
        {
            _isSyncingInspector = prevSync;
        }
    }

    private void SyncInspectorAnchorFieldsCore(HudCanvasItemViewModel item)
    {
        var effX = IsMinmodePreview && !string.IsNullOrWhiteSpace(item.Model.XPosMinmodeRaw)
            ? item.Model.XPosMinmodeRaw
            : item.Model.XPosRaw;
        var effY = IsMinmodePreview && !string.IsNullOrWhiteSpace(item.Model.YPosMinmodeRaw)
            ? item.Model.YPosMinmodeRaw
            : item.Model.YPosRaw;
        var effW = IsMinmodePreview && !string.IsNullOrWhiteSpace(item.Model.WideMinmodeRaw)
            ? item.Model.WideMinmodeRaw
            : item.Model.WideRaw;
        var effH = IsMinmodePreview && !string.IsNullOrWhiteSpace(item.Model.TallMinmodeRaw)
            ? item.Model.TallMinmodeRaw
            : item.Model.TallRaw;

        var containerW = item.Model.ParentContainerWidth ?? ActiveCanvasWidth;
        var containerH = item.Model.ParentContainerHeight ?? ActiveCanvasHeight;
        var localX = item.CanvasX - item.Model.ParentOffsetX;
        var localY = item.CanvasY - item.Model.ParentOffsetY;

        InspectorHorizontalAnchor = HudAnchorCalculator.ParseHorizontalAnchor(effX);
        InspectorVerticalAnchor = HudAnchorCalculator.ParseVerticalAnchor(effY);
        InspectorAnchorOffsetX = HudAnchorCalculator.ExtractCoordinateOffset(effX, localX, containerW);
        InspectorAnchorOffsetY = HudAnchorCalculator.ExtractCoordinateOffset(effY, localY, containerH);
        InspectorXPosExpression = effX ?? "0";
        InspectorYPosExpression = effY ?? "0";
        InspectorIsFullWidth = HudAnchorCalculator.IsFullFillSize(effW);
        InspectorIsFullHeight = HudAnchorCalculator.IsFullFillSize(effH);
        InspectorWideExpression = effW ?? ((int)Math.Round(item.CanvasWidth)).ToString(CultureInfo.InvariantCulture);
        InspectorTallExpression = effH ?? ((int)Math.Round(item.CanvasHeight)).ToString(CultureInfo.InvariantCulture);

        var aspectLabel = HudAnchorCalculator.FormatAspectShortLabel(SelectedAspectRatio);
        var boundsStatus = item.UpdateAspectOutOfBoundsState(
            ActiveCanvasWidth,
            ActiveCanvasHeight,
            aspectLabel,
            ResolveLiveCanvasRect);
        HasSelectedItemOutOfBoundsNotice = boundsStatus.Kind != HudOutOfBoundsKind.Inside;
        SelectedItemOutOfBoundsNotice = boundsStatus.InspectorNotice ?? string.Empty;
    }

    private void RefreshAspectOutOfBoundsIndicators()
    {
        var aspectLabel = HudAnchorCalculator.FormatAspectShortLabel(SelectedAspectRatio);
        foreach (var item in CanvasItems)
        {
            item.UpdateAspectOutOfBoundsState(ActiveCanvasWidth, ActiveCanvasHeight, aspectLabel, ResolveLiveCanvasRect);
        }

        foreach (var nestedVm in _nestedChildVmCache.Values)
        {
            nestedVm.UpdateAspectOutOfBoundsState(ActiveCanvasWidth, ActiveCanvasHeight, aspectLabel, ResolveLiveCanvasRect);
        }

        if (SelectedItem is not null)
        {
            var selectedStatus = SelectedItem.UpdateAspectOutOfBoundsState(
                ActiveCanvasWidth,
                ActiveCanvasHeight,
                aspectLabel,
                ResolveLiveCanvasRect);
            HasSelectedItemOutOfBoundsNotice = selectedStatus.Kind != HudOutOfBoundsKind.Inside;
            SelectedItemOutOfBoundsNotice = selectedStatus.InspectorNotice ?? string.Empty;
        }
        else
        {
            HasSelectedItemOutOfBoundsNotice = false;
            SelectedItemOutOfBoundsNotice = string.Empty;
        }
    }

    private void ClearCanvasItemsWithHooks()
    {
        foreach (var existing in CanvasItems)
        {
            existing.PropertyChanged -= OnCanvasItemPropertyChanged;
        }

        CanvasItems.Clear();
    }

    private void AddCanvasItemWithHook(HudCanvasItemViewModel item)
    {
        item.PropertyChanged += OnCanvasItemPropertyChanged;
        CanvasItems.Add(item);
    }

    private HudCanvasItemViewModel? FindTopBarCanvasItem() =>
        CanvasItems.FirstOrDefault(c =>
            c.Model.IsParentContainer &&
            string.Equals(c.Model.Id, "TopBar", StringComparison.OrdinalIgnoreCase));

    private HudCanvasItemViewModel? FindTopBarChildCanvasItem(string id) =>
        CanvasItems.FirstOrDefault(c =>
            string.Equals(c.Model.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(c.Model.Id, id, StringComparison.OrdinalIgnoreCase));

    private bool IsFindAGamePairActive(HudCanvasItemViewModel? item) =>
        IsModeSelectorScreenActive &&
        item is not null &&
        string.Equals(item.Model.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(item.Model.Id, "FindAGameButton", StringComparison.OrdinalIgnoreCase) &&
        FindTopBarCanvasItem() is not null &&
        FindTopBarChildCanvasItem("QuitButton") is not null;

    private bool IsQuitButtonPairActive(HudCanvasItemViewModel? item) =>
        IsModeSelectorScreenActive &&
        item is not null &&
        string.Equals(item.Model.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(item.Model.Id, "QuitButton", StringComparison.OrdinalIgnoreCase) &&
        FindTopBarCanvasItem() is not null &&
        FindTopBarChildCanvasItem("FindAGameButton") is not null;

    private void ApplyTopBarPairFromInspector(
        HudCanvasItemViewModel targetItem,
        double targetX,
        double targetY,
        double targetW,
        double targetH)
    {
        if (IsQuitButtonPairActive(targetItem))
        {
            ApplyQuitButtonPairBounds(targetItem, targetX, targetY, targetW, targetH);
        }
        else
        {
            ApplyFindAGamePairBounds(targetItem, targetX, targetY, targetW, targetH);
        }

        SyncContainerLayoutAndRefresh(FindTopBarCanvasItem() ?? targetItem);

        _isSyncingInspector = true;
        try
        {
            InspectorX = targetItem.CanvasX;
            InspectorY = targetItem.CanvasY;
            InspectorWidth = targetItem.CanvasWidth;
            InspectorHeight = targetItem.CanvasHeight;
            InspectorVisible = targetItem.Visible;
        }
        finally
        {
            _isSyncingInspector = false;
        }

        MarkDirty();
    }

    private void ApplyFindAGamePairBounds(
        HudCanvasItemViewModel findItem,
        double targetX,
        double targetY,
        double targetW,
        double targetH) =>
        ApplyTopBarPairBoundsCore(
            findItem,
            isQuitTarget: false,
            targetX,
            targetY,
            targetW,
            targetH);

    private void ApplyQuitButtonPairBounds(
        HudCanvasItemViewModel quitItem,
        double targetX,
        double targetY,
        double targetW,
        double targetH) =>
        ApplyTopBarPairBoundsCore(
            quitItem,
            isQuitTarget: true,
            targetX,
            targetY,
            targetW,
            targetH);

    private void ApplyTopBarPairBoundsCore(
        HudCanvasItemViewModel targetItem,
        bool isQuitTarget,
        double targetX,
        double targetY,
        double targetW,
        double targetH)
    {
        var topBar = FindTopBarCanvasItem();
        var quit = FindTopBarChildCanvasItem("QuitButton");
        var find = FindTopBarChildCanvasItem("FindAGameButton");
        if (_activeScreenDocument is null || topBar is null || quit is null || find is null)
        {
            targetItem.PreviewBounds(targetX, targetY, targetW, targetH);
            targetItem.CommitBoundsToModel(IsMinmodePreview);
            return;
        }

        _isSyncingTopBarLive = true;
        try
        {
            if (isQuitTarget)
            {
                MatchmakingTopBarSync.ApplyQuitButtonPairBounds(
                    _activeScreenDocument,
                    _layoutResolver,
                    targetX,
                    targetY,
                    targetW,
                    targetH,
                    IsMinmodePreview);
            }
            else
            {
                MatchmakingTopBarSync.ApplyFindAGamePairBounds(
                    _activeScreenDocument,
                    _layoutResolver,
                    targetX,
                    targetY,
                    targetW,
                    targetH,
                    IsMinmodePreview);
            }

            topBar.SyncFromModel(IsMinmodePreview);
            find.SyncFromModel(IsMinmodePreview);
            quit.SyncFromModel(IsMinmodePreview);

            var mmItem = CanvasItems.FirstOrDefault(c => string.Equals(c.Model.Id, "MMDashboard", StringComparison.OrdinalIgnoreCase));
            mmItem?.SyncFromModel(IsMinmodePreview);

            foreach (var child in CanvasItems)
            {
                if (!ReferenceEquals(child, topBar) &&
                    !ReferenceEquals(child, find) &&
                    !ReferenceEquals(child, quit) &&
                    string.Equals(child.Model.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase))
                {
                    child.SyncFromModel(IsMinmodePreview);
                }
            }

            _lastLiveTopBarX = topBar.CanvasX;
            _lastLiveTopBarY = topBar.CanvasY;
        }
        finally
        {
            _isSyncingTopBarLive = false;
        }
    }

    private void RefreshTopBarLiveAnchors()
    {
        if (!IsModeSelectorScreenActive || FindTopBarCanvasItem() is not { } topBar)
        {
            _lastLiveTopBarX = 0;
            _lastLiveTopBarY = 0;
            return;
        }

        _lastLiveTopBarX = topBar.CanvasX;
        _lastLiveTopBarY = topBar.CanvasY;
    }

    private void RefreshTopBarDynamicPreviewPositions()
    {
        if (!IsModeSelectorScreenActive || _activeScreenDocument is null)
        {
            return;
        }

        var topBar = FindTopBarCanvasItem();
        var quit = FindTopBarChildCanvasItem("QuitButton");
        var find = FindTopBarChildCanvasItem("FindAGameButton");
        if (topBar is null || quit is null || find is null)
        {
            return;
        }

        _isSyncingTopBarLive = true;
        try
        {
            MatchmakingTopBarSync.ApplyDynamicPreviewFollow(_activeScreenDocument);
            find.ApplyLiveDynamicPreviewPosition(find.Model.CanvasX, find.Model.CanvasY);
            if (FindTopBarChildCanvasItem("ResumeButton") is { } resume)
            {
                resume.ApplyLiveDynamicPreviewPosition(resume.Model.CanvasX, resume.Model.CanvasY);
            }
        }
        finally
        {
            _isSyncingTopBarLive = false;
        }
    }

    partial void OnShowRelatedScreenOutlinesChanged(bool value)
    {
        if (value && HasRelatedScreens)
        {
            _ = RefreshRelatedScreenOutlinesAsync();
        }

        OnPropertyChanged(nameof(ShowRelatedScreenOverlay));
    }

    [RelayCommand]
    private void BeginCanvasDrag(IHudHitboxTarget? target)
    {
        IsDraggingCanvasElement = true;
        RefreshFloatingCanvasBadgesSuppression();
        if (HasRelatedScreens && RelatedScreenOutlines.Count == 0)
        {
            _ = RefreshRelatedScreenOutlinesAsync();
        }
    }

    [RelayCommand]
    private void EndCanvasDrag(IHudHitboxTarget? target)
    {
        IsDraggingCanvasElement = false;
        RefreshFloatingCanvasBadgesSuppression();
    }

    private void RefreshFloatingCanvasBadgesSuppression()
    {
        var suppress = SelectedItem is not null || IsDraggingCanvasElement;
        foreach (var item in CanvasItems)
        {
            item.SuppressFloatingCanvasBadges = suppress;
        }

        foreach (var overlayChild in CanvasInteractiveOverlayChildren)
        {
            overlayChild.SuppressFloatingCanvasBadges = suppress;
        }
    }

    public async Task RefreshRelatedScreenOutlinesAsync()
    {
        var activePath = ActiveScreenRelativePath;
        RelatedScreenOutlines.Clear();
        if (!HudRelatedScreensOverlayService.HasRelatedScreens(activePath))
        {
            OnPropertyChanged(nameof(ShowRelatedScreenOverlay));
            return;
        }

        var outlines = await HudRelatedScreensOverlayService.BuildRelatedOutlinesAsync(
            Project,
            _hudScreenService,
            activePath,
            ActiveCanvasWidth,
            ActiveCanvasHeight,
            IsMinmodePreview);

        if (!string.Equals(ActiveScreenRelativePath, activePath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        foreach (var outline in outlines)
        {
            RelatedScreenOutlines.Add(outline);
        }

        OnPropertyChanged(nameof(ShowRelatedScreenOverlay));
    }

    private void UpdateLiveNestedSubElementPreview(HudCanvasItemViewModel childItem)
    {
        if (!childItem.Model.IsNestedChild)
        {
            return;
        }

        var rootModel = childItem.Model;
        while (rootModel.ParentContainerElement is { } parentModel)
        {
            rootModel = parentModel;
        }

        var rootVm = CanvasItems.FirstOrDefault(c => ReferenceEquals(c.Model, rootModel));
        if (rootVm is null)
        {
            return;
        }

        var subRender = rootVm.PreviewSubElements.FirstOrDefault(s =>
            string.Equals(s.Id, childItem.Model.Id, StringComparison.OrdinalIgnoreCase));
        if (subRender is not null)
        {
            subRender.X = Math.Round(childItem.CanvasX - rootVm.CanvasX, 1);
            subRender.Y = Math.Round(childItem.CanvasY - rootVm.CanvasY, 1);
            subRender.Width = Math.Max(4.0, Math.Round(childItem.CanvasWidth, 1));
            subRender.Height = Math.Max(4.0, Math.Round(childItem.CanvasHeight, 1));
        }
    }

    private void OnWatchedSelectedOverlayItemPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HudCanvasItemViewModel.CanvasX) or
                              nameof(HudCanvasItemViewModel.CanvasY) or
                              nameof(HudCanvasItemViewModel.CanvasWidth) or
                              nameof(HudCanvasItemViewModel.CanvasHeight) or
                              nameof(HudCanvasItemViewModel.FriendlyName))
        {
            if (sender is HudCanvasItemViewModel watchedChild)
            {
                UpdateLiveNestedSubElementPreview(watchedChild);
            }

            RefreshSelectionOverlay();
        }
    }

    private void RefreshSelectionOverlay()
    {
        var state = HudOverlayGeometry.BuildSelectionState(
            SelectedItem?.Model,
            ActiveCanvasWidth,
            ActiveCanvasHeight,
            ResolveLiveCanvasRect,
            ResolveLiveContainerRectById);

        HasSelectionOverlay = state.HasSelection;
        SelectionOverlayX = state.SelectionBounds.X;
        SelectionOverlayY = state.SelectionBounds.Y;
        SelectionOverlayWidth = state.SelectionBounds.Width;
        SelectionOverlayHeight = state.SelectionBounds.Height;
        SelectionOverlayLabel = state.Label;
        SelectionLabelX = state.LabelX;
        SelectionLabelY = state.LabelY;
        HasSelectedParentOutline = state.HasParentOutline;
        SelectedParentX = state.ParentBounds.X;
        SelectedParentY = state.ParentBounds.Y;
        SelectedParentWidth = state.ParentBounds.Width;
        SelectedParentHeight = state.ParentBounds.Height;
        OnPropertyChanged(nameof(IsSelectedNestedChildMovable));
        OnPropertyChanged(nameof(ShowSelectionOverlayLabel));
        OnPropertyChanged(nameof(ShowIdleOverlayTags));
    }

    private void RefreshHoverOverlay()
    {
        var state = HudOverlayGeometry.BuildHoverState(
            HoveredElement?.Model,
            SelectedItem?.Model,
            ActiveCanvasWidth,
            ActiveCanvasHeight,
            ResolveLiveCanvasRect);

        HasHoverOverlay = state.HasHover;
        HoverOverlayX = state.HoverBounds.X;
        HoverOverlayY = state.HoverBounds.Y;
        HoverOverlayWidth = state.HoverBounds.Width;
        HoverOverlayHeight = state.HoverBounds.Height;
        HoverOverlayLabel = state.Label;
        HoverLabelX = state.LabelX;
        HoverLabelY = state.LabelY;
    }

    private HudOverlayRect? ResolveLiveCanvasRect(HudVisualElement model)
    {
        var vm = CanvasItems.FirstOrDefault(c => ReferenceEquals(c.Model, model));
        if (vm is null && _nestedChildVmCache.TryGetValue(model, out var cachedChild))
        {
            vm = cachedChild;
        }

        return vm is not null
            ? new HudOverlayRect(vm.CanvasX, vm.CanvasY, vm.CanvasWidth, vm.CanvasHeight)
            : null;
    }

    private HudOverlayRect? ResolveLiveContainerRectById(string containerId)
    {
        var vm = CanvasItems.FirstOrDefault(c =>
            c.Model.IsParentContainer &&
            string.Equals(c.Model.Id, containerId, StringComparison.OrdinalIgnoreCase))
            ?? CanvasItems.FirstOrDefault(c =>
                string.Equals(c.Model.Id, containerId, StringComparison.OrdinalIgnoreCase));

        return vm is not null
            ? new HudOverlayRect(vm.CanvasX, vm.CanvasY, vm.CanvasWidth, vm.CanvasHeight)
            : null;
    }

    private static bool IsAncestorOrSame(HudVisualElement candidateAncestor, HudVisualElement node)
    {
        var current = node;
        var guard = 0;
        while (current is not null && guard++ < 16)
        {
            if (ReferenceEquals(current, candidateAncestor))
            {
                return true;
            }

            current = current.ParentContainerElement;
        }

        return false;
    }

    private void OnCanvasItemPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is HudCanvasItemViewModel changedItem &&
            e.PropertyName is nameof(HudCanvasItemViewModel.CanvasX) or
                              nameof(HudCanvasItemViewModel.CanvasY) or
                              nameof(HudCanvasItemViewModel.CanvasWidth) or
                              nameof(HudCanvasItemViewModel.CanvasHeight))
        {
            if (!_isSyncingNestedChildren && changedItem.Model.NestedChildren.Count > 0)
            {
                SyncNestedChildrenVmsWithParent(changedItem);
            }

            if (SelectedItem is not null &&
                (ReferenceEquals(changedItem, SelectedItem) || IsAncestorOrSame(changedItem.Model, SelectedItem.Model)))
            {
                RefreshSelectionOverlay();
            }

            if (HoveredElement is not null &&
                (ReferenceEquals(changedItem, HoveredElement) || IsAncestorOrSame(changedItem.Model, HoveredElement.Model)))
            {
                RefreshHoverOverlay();
            }
        }

        if (_isSyncingTopBarLive ||
            _isSyncingInspector ||
            sender is not HudCanvasItemViewModel item ||
            item.IsProgrammaticBoundsSync ||
            !IsModeSelectorScreenActive)
        {
            return;
        }

        if (e.PropertyName is not (nameof(HudCanvasItemViewModel.CanvasX) or
                                 nameof(HudCanvasItemViewModel.CanvasY) or
                                 nameof(HudCanvasItemViewModel.CanvasWidth) or
                                 nameof(HudCanvasItemViewModel.CanvasHeight)))
        {
            return;
        }

        var topBar = FindTopBarCanvasItem();
        var quit = FindTopBarChildCanvasItem("QuitButton");
        var find = FindTopBarChildCanvasItem("FindAGameButton");
        if (topBar is null || quit is null || find is null)
        {
            return;
        }

        _isSyncingTopBarLive = true;
        try
        {
            if (_topBarLiveDragStartSnapshots.Count == 0 &&
                (ReferenceEquals(item, quit) || ReferenceEquals(item, find)))
            {
                _topBarLiveDragStartSnapshots[topBar] = topBar.CaptureSnapshot();
                _topBarLiveDragStartSnapshots[quit] = quit.CaptureSnapshot();
                _topBarLiveDragStartSnapshots[find] = find.CaptureSnapshot();
            }

            if (ReferenceEquals(item, topBar))
            {
                var dx = item.CanvasX - _lastLiveTopBarX;
                var dy = item.CanvasY - _lastLiveTopBarY;
                if (Math.Abs(dx) > 0.01 || Math.Abs(dy) > 0.01)
                {
                    ShiftTopBarChildrenPreview(topBar, dx, dy, excludedChild: null);
                    _lastLiveTopBarX = item.CanvasX;
                    _lastLiveTopBarY = item.CanvasY;
                }
            }
            else if (ReferenceEquals(item, quit))
            {
                var clampedQuitX = Math.Clamp(Math.Round(item.CanvasX, 1), Math.Min(find.CanvasWidth, Math.Max(0.0, ActiveCanvasWidth - quit.CanvasWidth)), Math.Max(0.0, ActiveCanvasWidth - quit.CanvasWidth));
                var clampedY = Math.Clamp(Math.Round(item.CanvasY, 1), 0.0, Math.Max(0.0, ActiveCanvasHeight - quit.CanvasHeight));
                if (Math.Abs(clampedQuitX - item.CanvasX) > 0.05 || Math.Abs(clampedY - item.CanvasY) > 0.05)
                {
                    quit.PreviewBounds(clampedQuitX, clampedY, quit.CanvasWidth, quit.CanvasHeight);
                }

                var dy = clampedY - _lastLiveTopBarY;
                var compactH = Math.Max(35.0, Math.Max(quit.CanvasHeight, find.CanvasHeight));
                topBar.PreviewBounds(topBar.CanvasX, clampedY, topBar.CanvasWidth, compactH);
                if (Math.Abs(dy) > 0.01)
                {
                    ShiftTopBarChildrenPreview(topBar, 0.0, dy, excludedChild: quit);
                }

                _lastLiveTopBarY = clampedY;
                var nextFindX = Math.Round(Math.Max(topBar.CanvasX, clampedQuitX - find.CanvasWidth), 1);
                find.PreviewBounds(nextFindX, clampedY, find.CanvasWidth, find.CanvasHeight);
                if (FindTopBarChildCanvasItem("ResumeButton") is { } resume)
                {
                    var nextResumeX = Math.Round(Math.Max(topBar.CanvasX, nextFindX - resume.CanvasWidth), 1);
                    resume.PreviewBounds(nextResumeX, clampedY, resume.CanvasWidth, resume.CanvasHeight);
                }
            }
            else if (ReferenceEquals(item, find))
            {
                var maxQuitX = Math.Max(0.0, ActiveCanvasWidth - quit.CanvasWidth);
                var clampedX = Math.Clamp(Math.Round(find.CanvasX, 1), 0.0, Math.Max(0.0, maxQuitX - find.CanvasWidth));
                var clampedY = Math.Clamp(Math.Round(find.CanvasY, 1), 0.0, Math.Max(0.0, ActiveCanvasHeight - find.CanvasHeight));
                if (Math.Abs(clampedX - find.CanvasX) > 0.05 || Math.Abs(clampedY - find.CanvasY) > 0.05)
                {
                    find.PreviewBounds(clampedX, clampedY, find.CanvasWidth, find.CanvasHeight);
                }

                var dy = clampedY - _lastLiveTopBarY;
                var compactH = Math.Max(35.0, find.CanvasHeight);
                topBar.PreviewBounds(topBar.CanvasX, clampedY, topBar.CanvasWidth, compactH);
                if (Math.Abs(dy) > 0.01)
                {
                    ShiftTopBarChildrenPreview(topBar, 0.0, dy, excludedChild: find);
                }

                _lastLiveTopBarY = clampedY;
                quit.PreviewBounds(Math.Round(clampedX + find.CanvasWidth, 1), clampedY, quit.CanvasWidth, quit.CanvasHeight);

                if (FindTopBarChildCanvasItem("ResumeButton") is { } resume)
                {
                    var nextResumeX = Math.Round(Math.Max(topBar.CanvasX, clampedX - resume.CanvasWidth), 1);
                    resume.PreviewBounds(nextResumeX, clampedY, resume.CanvasWidth, resume.CanvasHeight);
                }
            }
        }
        finally
        {
            _isSyncingTopBarLive = false;
        }
    }

    private void ShiftTopBarChildrenPreview(
        HudCanvasItemViewModel topBar,
        double dx,
        double dy,
        HudCanvasItemViewModel? excludedChild)
    {
        foreach (var child in CanvasItems)
        {
            if (ReferenceEquals(child, topBar) ||
                ReferenceEquals(child, excludedChild) ||
                !string.Equals(child.Model.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            child.PreviewBounds(child.CanvasX + dx, child.CanvasY + dy, child.CanvasWidth, child.CanvasHeight);
        }
    }

    private static void SyncBatchRestoredTopBarOffsets(
        HudCanvasItemViewModel? topBar,
        IReadOnlyList<BatchElementSnapshotChange> changes)
    {
        if (topBar is null)
        {
            return;
        }

        foreach (var change in changes)
        {
            if (ReferenceEquals(change.Item, topBar))
            {
                continue;
            }

            if (string.Equals(change.Item.Model.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase))
            {
                change.Item.Model.ParentOffsetX = topBar.CanvasX;
                change.Item.Model.ParentOffsetY = topBar.CanvasY;
                change.Item.Model.ParentContainerWidth = topBar.CanvasWidth;
                change.Item.Model.ParentContainerHeight = topBar.CanvasHeight;
            }
        }
    }

    private void SyncNestedChildrenVmsWithParent(HudCanvasItemViewModel parent)
    {
        if (_isSyncingNestedChildren || parent.Model.NestedChildren.Count == 0)
        {
            return;
        }

        _isSyncingNestedChildren = true;
        try
        {
            HudScreenParser.SyncNestedChildrenToParentBounds(
                parent.Model,
                parent.CanvasX,
                parent.CanvasY,
                parent.CanvasWidth,
                parent.CanvasHeight);

            void SyncCachedVmsRecursive(HudVisualElement currentParent)
            {
                foreach (var nested in currentParent.NestedChildren)
                {
                    if (_nestedChildVmCache.TryGetValue(nested, out var childVm))
                    {
                        childVm.SyncFromModel(IsMinmodePreview);
                    }

                    if (string.Equals(parent.Model.Id, "RankPanel", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(nested.Id, "CycleRankTypeButton", StringComparison.OrdinalIgnoreCase) &&
                        CanvasItems.FirstOrDefault(c => string.Equals(c.Model.Id, "CycleRankTypeButton", StringComparison.OrdinalIgnoreCase)) is { } rootCycleVm)
                    {
                        rootCycleVm.ApplyLiveDynamicPreviewPosition(nested.CanvasX, nested.CanvasY);
                        if (parent.Model.BoundsModifiedByUser)
                        {
                            rootCycleVm.Model.BoundsModifiedByUser = true;
                            nested.BoundsModifiedByUser = true;
                        }
                    }

                    if (nested.NestedChildren.Count > 0)
                    {
                        SyncCachedVmsRecursive(nested);
                    }
                }
            }

            SyncCachedVmsRecursive(parent.Model);
        }
        finally
        {
            _isSyncingNestedChildren = false;
        }
    }

    private void SyncChildrenOffsetFromContainer(HudCanvasItemViewModel container)
    {
        if (container is null)
        {
            return;
        }

        if (container.Model.NestedChildren.Count > 0)
        {
            SyncNestedChildrenVmsWithParent(container);
        }

        if (!container.Model.IsParentContainer)
        {
            return;
        }

        foreach (var child in CanvasItems)
        {
            if (!ReferenceEquals(child, container) &&
                string.Equals(child.Model.ParentContainerId, container.Model.Id, StringComparison.OrdinalIgnoreCase))
            {
                child.UpdateParentContainerOffset(
                    container.CanvasX,
                    container.CanvasY,
                    container.CanvasWidth,
                    container.CanvasHeight);
            }
        }
    }

    private void MarkDirty()
    {
        HasUnsavedChanges = true;
    }

    [RelayCommand]
    private void ZoomIn()
    {
        _viewportState.ZoomIn();
        NotifyViewportChanged();
    }

    [RelayCommand]
    private void ZoomOut()
    {
        _viewportState.ZoomOut();
        NotifyViewportChanged();
    }

    [RelayCommand]
    private void ResetViewport()
    {
        _viewportState.Reset();
        NotifyViewportChanged();
    }

    [RelayCommand]
    private void AdjustZoomByWheel(int delta)
    {
        _viewportState.ApplyWheelDelta(delta);
        NotifyViewportChanged();
    }

    [RelayCommand]
    private void PanViewport(System.Windows.Vector delta)
    {
        _viewportState.ApplyPanDelta(delta.X, delta.Y);
        NotifyViewportChanged();
    }

    private void NotifyViewportChanged()
    {
        OnPropertyChanged(nameof(CanvasZoomScale));
        OnPropertyChanged(nameof(CanvasZoomText));
        OnPropertyChanged(nameof(CanvasPanX));
        OnPropertyChanged(nameof(CanvasPanY));
    }

    private void RefreshAllCanvasVisibilities()
    {
        var isAnnotated = IsCurrentScreenAnnotatedMenu;
        var allModels = CanvasItems.Select(c => c.Model).ToList();
        var showContextual = ShowContextualOverlays || ShowHiddenElements;

        foreach (var item in CanvasItems)
        {
            item.IsAnnotatedMenuScreen = isAnnotated;
            item.IsRevealedChildOverlay = false;
            var autoPreview = HudPreviewVisibilityPolicy.ShouldAutoPreview(allModels, item.Model);
            var suppressedOverlap = !ShowHiddenElements &&
                                    !ReferenceEquals(item, SelectedItem) &&
                                    HudPreviewVisibilityPolicy.ShouldSuppressOverlapPreview(allModels, item.Model);
            var contextualVisible = HudPreviewVisibilityPolicy.ShouldShowContextualOverlay(
                item.Model,
                showContextual,
                ReferenceEquals(item, SelectedItem));
            item.UpdateCanvasVisibility(
                ShowHiddenElements,
                autoPreview,
                suppressedOverlap,
                contextualVisible,
                ShowUserHiddenElements);
        }

        CanvasInteractiveOverlayChildren.Clear();
        var addedOverlayModels = new HashSet<HudVisualElement>(ReferenceEqualityComparer.Instance);

        // 1. Revelar hijos del contenedor padre seleccionado (o del padre de un hijo seleccionado)
        var activeParentModel = ResolveSelectedParentContainerForOverlay(SelectedItem?.Model);
        if (activeParentModel is not null &&
            !HudPreviewVisibilityPolicy.IsFullscreenTransparentWrapper(activeParentModel))
        {
            CollectInteractiveOverlayChildren(
                activeParentModel.NestedChildren,
                ancestorVisible: true,
                isAnnotated: isAnnotated,
                markAsRevealedChildOverlay: true,
                addedModels: addedOverlayModels);
        }

        // 2. Mantener interactivos controles directos de envoltorios a pantalla completa (Estadísticas / Marco)
        foreach (var wrapper in CanvasItems.Where(c => c.IsFullscreenTransparentWrapper))
        {
            CollectInteractiveOverlayChildren(
                wrapper.Model.NestedChildren,
                wrapper.Model.Visible,
                isAnnotated,
                markAsRevealedChildOverlay: ReferenceEquals(SelectedItem?.Model, wrapper.Model) ||
                                            activeParentModel is not null && ReferenceEquals(activeParentModel, wrapper.Model),
                addedModels: addedOverlayModels,
                includeOnlyPrimaryStatsControls: !ShowHiddenElements && !ReferenceEquals(SelectedItem?.Model, wrapper.Model));
        }

        RefreshLayerItems();
        RefreshFloatingCanvasBadgesSuppression();
    }

    private static HudVisualElement? ResolveSelectedParentContainerForOverlay(HudVisualElement? selectedModel)
    {
        if (selectedModel is null)
        {
            return null;
        }

        if (selectedModel.IsNestedChild && selectedModel.ParentContainerElement is { } parent)
        {
            var cursor = parent;
            while (cursor.IsNestedChild && cursor.ParentContainerElement is { } ancestor)
            {
                cursor = ancestor;
            }

            return cursor;
        }

        return selectedModel.NestedChildren.Count > 0 ? selectedModel : null;
    }

    private void CollectInteractiveOverlayChildren(
        IEnumerable<HudVisualElement> nestedChildren,
        bool ancestorVisible,
        bool isAnnotated,
        bool markAsRevealedChildOverlay,
        HashSet<HudVisualElement> addedModels,
        bool includeOnlyPrimaryStatsControls = false)
    {
        foreach (var childModel in nestedChildren)
        {
            if (HudPreviewVisibilityPolicy.IsFullscreenTransparentWrapper(childModel))
            {
                CollectInteractiveOverlayChildren(
                    childModel.NestedChildren,
                    ancestorVisible && (childModel.Visible || ShowHiddenElements),
                    isAnnotated,
                    markAsRevealedChildOverlay,
                    addedModels,
                    includeOnlyPrimaryStatsControls);
                continue;
            }

            if (includeOnlyPrimaryStatsControls &&
                !IsPrimaryStatsOverlayControl(childModel) &&
                !ReferenceEquals(SelectedItem?.Model, childModel))
            {
                continue;
            }

            if (!addedModels.Add(childModel))
            {
                continue;
            }

            var childVm = GetOrCreateChildCanvasItem(childModel);
            childVm.IsAnnotatedMenuScreen = isAnnotated;
            childVm.IsRevealedChildOverlay = markAsRevealedChildOverlay;
            var contextualVisible = HudPreviewVisibilityPolicy.ShouldShowContextualOverlay(
                childModel,
                ShowContextualOverlays || ShowHiddenElements,
                ReferenceEquals(childVm, SelectedItem));
            childVm.UpdateCanvasVisibility(
                ShowHiddenElements,
                false,
                !ancestorVisible && !ShowHiddenElements,
                contextualVisible,
                ShowUserHiddenElements);
            CanvasInteractiveOverlayChildren.Add(childVm);

            if (markAsRevealedChildOverlay && childModel.NestedChildren.Count > 0)
            {
                CollectInteractiveOverlayChildren(
                    childModel.NestedChildren,
                    ancestorVisible && childVm.IsVisibleOnCanvas,
                    isAnnotated,
                    markAsRevealedChildOverlay: true,
                    addedModels: addedModels);
            }
        }
    }

    private static bool IsPrimaryStatsOverlayControl(HudVisualElement childModel)
    {
        var id = childModel.Id;
        return string.Equals(id, "AveragesBG", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(id, "AveragesLabel", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(id, "BarChartComboA", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(id, "BarChartComboB", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(id, "ClassCombo", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(id, "RecordsBG", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(id, "RecordsLabel1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(id, "RecordsSubBG1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(id, "HeaderLine", StringComparison.OrdinalIgnoreCase);
    }

    private async Task RefreshScreenContextualGuidesAsync(HudScreenDocument loadedDocument)
    {
        ScreenContextualGuides.Clear();
        HudScreenDocument? charInfoDoc = null;
        var rel = loadedDocument.RelativePath.Replace('\\', '/');
        if (rel.EndsWith("classloadoutpanel.res", StringComparison.OrdinalIgnoreCase) ||
            rel.EndsWith("charinfoloadoutsubpanel.res", StringComparison.OrdinalIgnoreCase) ||
            rel.EndsWith("statsummary_embedded.res", StringComparison.OrdinalIgnoreCase))
        {
            var charInfoSpec = HudScreenCatalog.FindById("charinfo_frame");
            if (charInfoSpec is not null)
            {
                var charInfoResult = await _hudScreenService.LoadScreenAsync(Project, charInfoSpec);
                if (charInfoResult.IsSuccess)
                {
                    charInfoDoc = charInfoResult.Value;
                }
            }
        }

        foreach (var guide in HudOverlayGeometry.BuildScreenContextualGuides(
                     loadedDocument,
                     _layoutResolver,
                     ActiveCanvasWidth,
                     ActiveCanvasHeight,
                     charInfoDoc))
        {
            ScreenContextualGuides.Add(guide);
        }

        OnPropertyChanged(nameof(HasScreenContextualGuides));
    }

    private static bool IsAnnotatedMenuPath(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        var normalized = relativePath.Replace('\\', '/').ToLowerInvariant();
        return normalized.EndsWith("classloadoutpanel.res", StringComparison.Ordinal) ||
               normalized.EndsWith("charinfopanel.res", StringComparison.Ordinal) ||
               normalized.EndsWith("charinfoloadoutsubpanel.res", StringComparison.Ordinal) ||
               normalized.EndsWith("statsummary.res", StringComparison.Ordinal) ||
               normalized.EndsWith("statsummary_embedded.res", StringComparison.Ordinal) ||
               normalized.EndsWith("econ/backpackpanel.res", StringComparison.Ordinal);
    }

    private void RefreshLayerItems()
    {
        _isRefreshingLayerItems = true;
        try
        {
            var query = LayerSearchText?.Trim();
            var orderedTopLevel = CanvasItems
                .OrderByDescending(item => item.CanvasZPos)
                .ThenBy(item => item.FriendlyName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            LayerItems.Clear();

            void AddItemAndChildren(HudCanvasItemViewModel current, int depth)
            {
                var nestedChildren = current.Model.NestedChildren
                    .Select(GetOrCreateChildCanvasItem)
                    .OrderByDescending(c => c.ZPos)
                    .ThenBy(c => c.FriendlyName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                current.LayerIndentLevel = depth;
                current.HasExpandableChildren = nestedChildren.Count > 0;

                var matchesSelf = string.IsNullOrEmpty(query) ||
                                  current.FriendlyName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                  current.TechnicalId.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                  current.DisplayLabel.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                  current.LayerKindLabel.Contains(query, StringComparison.OrdinalIgnoreCase);

                if (string.IsNullOrEmpty(query))
                {
                    LayerItems.Add(current);
                    if (current.IsLayerExpanded)
                    {
                        foreach (var child in nestedChildren)
                        {
                            AddItemAndChildren(child, depth + 1);
                        }
                    }

                    return;
                }

                if (matchesSelf)
                {
                    LayerItems.Add(current);
                }

                foreach (var child in nestedChildren)
                {
                    AddItemAndChildren(child, depth + 1);
                }
            }

            foreach (var item in orderedTopLevel)
            {
                AddItemAndChildren(item, 0);
            }
        }
        finally
        {
            _isRefreshingLayerItems = false;
            OnPropertyChanged(nameof(SelectedLayerItem));
        }
    }

    partial void OnViewportWidthChanged(double value)
    {
        if (_responsiveState.UpdateViewportWidth(value) || IsCompactHeader != _responsiveState.IsCompactHeader)
        {
            IsCompactHeader = _responsiveState.IsCompactHeader;
        }
    }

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

    private async Task RefreshTf2ConfigurationStatusAsync(Tf2InstallationInfo? precomputed = null)
    {
        var info = precomputed ?? await _tf2InstallationService.DetectAsync();
        IsTf2Configured = info.IsValid && !string.IsNullOrWhiteSpace(info.CustomDirectory);
        Tf2InstallButtonTooltip = IsTf2Configured
            ? $"Instalar directamente en {Path.Combine(info.CustomDirectory, Project.Name)}"
            : "Carpeta de TF2 sin configurar (clic para detectar o elegir tf/custom/)";
    }

    private async Task EnsureLocalizationLoadedAsync()
    {
        var info = await _tf2InstallationService.DetectAsync();
        if (!info.IsValid || string.IsNullOrWhiteSpace(info.TfDirectory))
        {
            return;
        }

        var tfDir = info.TfDirectory;
        var miscVpk = Path.Combine(tfDir, "tf2_misc_dir.vpk");
        await Task.Run(() => _localizationService.LoadFromTf2Directory(
            tfDir,
            rel => File.Exists(miscVpk) ? VpkDirectoryReader.ReadEntryBytes(miscVpk, rel) : null));
    }

    public void Dispose()
    {
        _themeService.ThemeChanged -= OnThemeChanged;
    }
}

public sealed record HudBreadcrumbItem(string Label, HudCanvasItemViewModel Item);
public sealed record HudHorizontalAnchorOption(string Label, HudHorizontalAnchor Anchor);
public sealed record HudVerticalAnchorOption(string Label, HudVerticalAnchor Anchor);
public sealed record HudPinCornerOption(string Label, string CornerCode);
