using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using TF2Studio.App.Behaviors;
using TF2Studio.App.Services;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Localization;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.App.ViewModels;

public enum HudButtonPreviewState
{
    Default = 0,
    Armed = 1,
    Depressed = 2
}

public sealed record HudElementSnapshot(
    double CanvasX,
    double CanvasY,
    double CanvasWidth,
    double CanvasHeight,
    string XPosRaw,
    string YPosRaw,
    string WideRaw,
    string TallRaw,
    bool Visible,
    int Alpha,
    string? BgColorRaw,
    string? FgColorRaw,
    string? FillColorRaw,
    string? Font,
    string? LabelText,
    string? Image,
    int ZPos,
    bool BgColorModifiedByUser,
    bool BorderModifiedByUser,
    string? BorderName,
    string? BorderDefaultName,
    string? BorderArmedName,
    bool? PaintBorder,
    string? CustomBorderColorRaw,
    int CustomBorderThickness,
    bool CustomBorderRounded,
    string? CustomBorderImage,
    bool ImageModifiedByUser = false,
    bool ScaleImage = false,
    bool BoundsModifiedByUser = false,
    bool IsHiddenByUser = false,
    string? XPosMinmodeRaw = null,
    string? YPosMinmodeRaw = null,
    string? WideMinmodeRaw = null,
    string? TallMinmodeRaw = null,
    bool MinmodeBoundsModifiedByUser = false,
    string? CommandRaw = null,
    string? DefaultBgColorRaw = null,
    string? ArmedBgColorRaw = null,
    string? DepressedBgColorRaw = null,
    string? DefaultFgColorRaw = null,
    string? ArmedFgColorRaw = null,
    string? DepressedFgColorRaw = null,
    string? ImageDrawColorRaw = null,
    string? ImageArmedColorRaw = null,
    string? PaintBackgroundTypeRaw = null,
    bool? PaintBackground = null,
    bool ButtonStatesModifiedByUser = false,
    bool VisibleModifiedByUser = false,
    bool SpecialTextOrFontModifiedByUser = false,
    bool OpacityModifiedByUser = false,
    string? PinToSibling = null,
    string? PinToSiblingCorner = null,
    string? PinCornerToSibling = null,
    bool PinToSiblingModifiedByUser = false,
    bool ScaleImageModifiedByUser = false);

public sealed partial class HudSubElementRenderItem : ObservableObject
{
    [ObservableProperty]
    private double _x;

    [ObservableProperty]
    private double _y;

    [ObservableProperty]
    private double _width;

    [ObservableProperty]
    private double _height;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBorderImage))]
    private ImageSource? _borderImageSource;

    public string Id { get; init; } = string.Empty;
    public int ZPos { get; init; }
    public string LabelText { get; init; } = string.Empty;
    public string? AbsoluteImagePath { get; init; }
    public ImageSource? TextureSource { get; init; }
    public Brush BackgroundBrush { get; init; } = Brushes.Transparent;
    public Brush ForegroundBrush { get; init; } = Brushes.White;
    public Brush BorderBrush { get; init; } = Brushes.Transparent;
    public Thickness BorderThickness { get; init; } = new(0);
    public CornerRadius CornerRadius { get; init; } = new(0);
    public string? BorderImagePath { get; init; }
    public FontFamily FontFamily { get; init; } = new("Segoe UI");
    public double FontSize { get; init; } = 11.0;
    public HorizontalAlignment TextHorizontalAlignment { get; init; } = HorizontalAlignment.Center;
    public VerticalAlignment TextVerticalAlignment { get; init; } = VerticalAlignment.Center;
    public TextAlignment TextAlignment { get; init; } = TextAlignment.Center;
    public Stretch ImageStretch { get; init; } = Stretch.None;
    public bool HasImage => !string.IsNullOrWhiteSpace(AbsoluteImagePath) || TextureSource is not null;
    public bool HasBorderImage => !string.IsNullOrWhiteSpace(BorderImagePath) || BorderImageSource is not null;
    public bool HasText => !string.IsNullOrWhiteSpace(LabelText);
}

public sealed partial class HudCanvasItemViewModel : ObservableObject, IHudHitboxTarget
{
    private static readonly Brush StockHiddenOutlineBrush = CreateFrozenBrush(new HudColor(0xF5, 0x9E, 0x0B, 0xFF));
    private static readonly Brush UserHiddenOutlineBrush = CreateFrozenBrush(new HudColor(0xF4, 0x3F, 0x5E, 0xFF));

    private readonly string _projectRootDirectory;
    private readonly VguiLayoutResolver _layoutResolver;
    private readonly ClientSchemeService _schemeService;
    private readonly Tf2FontRegistryService? _fontRegistry;
    private readonly Tf2TextureCacheService? _textureCache;
    private readonly Tf2LocalizationService? _localizationService;
    private VdfDocument? _schemeDocument;
    private bool _isAutoPreviewVisible;
    private bool _isSyncingFromModel;
    private bool _isCommittingBounds;
    private bool _lastUseMinmode;
    private double _lastSubElementsWidth;
    private double _lastSubElementsHeight;

    [ObservableProperty]
    private double _canvasX;

    [ObservableProperty]
    private double _canvasY;

    [ObservableProperty]
    private double _canvasWidth;

    [ObservableProperty]
    private double _canvasHeight;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanvasZPos))]
    private int _zPos;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowHiddenOutline))]
    [NotifyPropertyChangedFor(nameof(HiddenPreviewBadgeText))]
    private bool _visible;

    [ObservableProperty]
    private int _opacityPercent;

    [ObservableProperty]
    private double _previewOpacity = 1.0;

    [ObservableProperty]
    private string _bgColorText = string.Empty;

    [ObservableProperty]
    private string _fgColorText = string.Empty;

    [ObservableProperty]
    private string _font = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayLabel))]
    private string _labelText = string.Empty;

    [ObservableProperty]
    private string _image = string.Empty;

    [ObservableProperty]
    private string? _absoluteImagePath;

    [ObservableProperty]
    private ImageSource? _previewImageSource;

    [ObservableProperty]
    private Stretch _previewImageStretch = Stretch.Uniform;

    [ObservableProperty]
    private Brush _previewBackgroundBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _previewForegroundBrush = new SolidColorBrush(Color.FromRgb(235, 226, 202));

    [ObservableProperty]
    private Brush _previewBorderBrush = Brushes.Transparent;

    [ObservableProperty]
    private Thickness _previewBorderThickness = new(0);

    [ObservableProperty]
    private CornerRadius _previewCornerRadius = new(0);

    [ObservableProperty]
    private string? _previewBorderImagePath;

    [ObservableProperty]
    private ImageSource? _previewBorderImageSource;
    private HudColor? _resolvedBorderFillColor;

    [ObservableProperty]
    private FontFamily _previewFontFamily = new("Segoe UI");

    [ObservableProperty]
    private double _previewFontSize = 13.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCanvasHitTestable))]
    [NotifyPropertyChangedFor(nameof(ShowAnnotatedCanvasLabel))]
    private bool _isSelected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAnnotatedCanvasLabel))]
    private bool _suppressFloatingCanvasBadges;

    [ObservableProperty]
    private bool _isVisibleOnCanvas = true;

    [ObservableProperty]
    private bool _showHiddenPreviewBadge;

    [ObservableProperty]
    private HudButtonPreviewState _buttonPreviewState = HudButtonPreviewState.Default;

    [ObservableProperty]
    private bool _isLayerExpanded;

    [ObservableProperty]
    private bool _hasExpandableChildren;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOffscreenOrZeroBadge))]
    [NotifyPropertyChangedFor(nameof(ShowOutOfBoundsAspectBadge))]
    private bool _isOutOfBoundsInActiveAspect;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAnnotatedCanvasLabel))]
    [NotifyPropertyChangedFor(nameof(ShowAnnotatedDelimitedBox))]
    private bool _isAnnotatedMenuScreen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAnnotatedCanvasLabel))]
    [NotifyPropertyChangedFor(nameof(ShowAnnotatedDelimitedBox))]
    private bool _isRevealedChildOverlay;

    [ObservableProperty]
    private string _outOfBoundsBadgeText = string.Empty;

    public bool IsExplicitlyOffscreenOrPreviewed =>
        Model.IsPreviewingOffscreenContainer || Model.IsExplicitlyOffscreenCoordinate;

    public bool IsExplicitlyZeroSized => Model.IsExplicitlyZeroSized;

    public string OffscreenOrZeroBadgeText
    {
        get
        {
            var isOffscreen = IsExplicitlyOffscreenOrPreviewed;
            var isZero = IsExplicitlyZeroSized;
            return (isOffscreen, isZero) switch
            {
                (true, true) => "fuera de pantalla · tamaño 0",
                (true, false) => "fuera de pantalla",
                (false, true) => "tamaño 0",
                _ => string.Empty
            };
        }
    }

    public bool HasOffscreenOrZeroBadge => !string.IsNullOrEmpty(OffscreenOrZeroBadgeText);
    public bool ShowOutOfBoundsAspectBadge => IsOutOfBoundsInActiveAspect && !IsExplicitlyOffscreenOrPreviewed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LayerIndentMargin))]
    private int _layerIndentLevel;

    public HudCanvasItemViewModel(
        HudVisualElement model,
        string projectRootDirectory,
        VguiLayoutResolver layoutResolver,
        ClientSchemeService schemeService,
        VdfDocument? schemeDocument,
        Tf2FontRegistryService? fontRegistry = null,
        Tf2TextureCacheService? textureCache = null,
        Tf2LocalizationService? localizationService = null)
    {
        Model = model;
        _projectRootDirectory = projectRootDirectory;
        _layoutResolver = layoutResolver;
        _schemeService = schemeService;
        _schemeDocument = schemeDocument;
        _fontRegistry = fontRegistry;
        _textureCache = textureCache;
        _localizationService = localizationService;

        SyncFromModel();
    }

    public HudVisualElement Model { get; }
    public string DisplayName => FriendlyName;
    public string FriendlyName => !string.IsNullOrWhiteSpace(Model.FriendlyName) &&
                                  !HudControlDisplayNames.IsLikelyRawTechnicalIdentifier(Model.FriendlyName)
        ? Model.FriendlyName
        : HudControlDisplayNames.GetFriendlyName(
            Model.Id,
            Model.FieldName,
            Model.ControlName,
            Model.LabelText,
            Model.Image,
            Model.CommandRaw,
            Model.Kind);
    public string TechnicalId => Model.Id;
    public ObservableCollection<HudSubElementRenderItem> PreviewSubElements { get; } = [];
    public HudElementKind Kind => Model.Kind;

    public Thickness LayerIndentMargin => new(LayerIndentLevel * 16, 0, 0, 0);
    public string LayerExpanderGlyph => IsLayerExpanded ? "▾" : "▸";

    partial void OnIsLayerExpandedChanged(bool value) => OnPropertyChanged(nameof(LayerExpanderGlyph));

    public HudControlCapabilities Capabilities => Model.GetCapabilities();
    public string ControlCategoryDisplayName => Capabilities.CategoryDisplayName;
    public bool IsTextKind => Kind == HudElementKind.Text;
    public bool IsRectangleKind => Kind == HudElementKind.Rectangle;
    public bool IsCircleKind => Kind == HudElementKind.Circle;
    public bool IsImageOrGifKind => Kind is HudElementKind.Image or HudElementKind.Gif;
    public bool IsActionButtonKind => Kind == HudElementKind.ActionButton;
    public bool IsGenericControlKind => Kind is HudElementKind.Control or HudElementKind.ActionButton;
    public double PreviewFallbackFontSize => IsActionButtonKind ? PreviewFontSize : 11.0;
    public bool IsListPanelControl => Model.ControlName.Contains("ListPanel", StringComparison.OrdinalIgnoreCase);
    public bool IsButtonWithLabel => Model.ControlName.Contains("Button", StringComparison.OrdinalIgnoreCase) &&
                                     !string.IsNullOrWhiteSpace(LabelText);
    public bool HasResolvedImage => !string.IsNullOrWhiteSpace(AbsoluteImagePath) || PreviewImageSource is not null;
    public bool HasResolvedBorderImage => !string.IsNullOrWhiteSpace(PreviewBorderImagePath) || PreviewBorderImageSource is not null;
    public bool HasVisibleSubElements => PreviewSubElements.Count > 0;
    public bool HasParentContainer => !string.IsNullOrWhiteSpace(Model.ParentContainerId);
    public bool IsPositionLocked => Model.IsPositionLocked;
    public bool CanMoveOrResize => !Model.IsRootScreenLocked &&
                                   !Model.IsPositionLocked &&
                                   !IsFullscreenTransparentWrapper;
    public bool IsFullscreenTransparentWrapper => HudPreviewVisibilityPolicy.IsFullscreenTransparentWrapper(Model);
    public bool IsMenuVisualBackdrop => HudPreviewVisibilityPolicy.IsMenuVisualBackdrop(Model);
    public bool IsCanvasHitTestable => !IsFullscreenTransparentWrapper && (!IsMenuVisualBackdrop || IsSelected);
    public bool IsProtectedBackground => HudPreviewVisibilityPolicy.IsProtectedBackground(Model);
    public bool ShowAnnotatedDelimitedBox =>
        !IsFullscreenTransparentWrapper &&
        !IsMenuVisualBackdrop &&
        (IsRevealedChildOverlay || (IsAnnotatedMenuScreen && Model.NestedChildren.Count == 0 && !Model.IsParentContainer));
    public bool ShowAnnotatedCanvasLabel =>
        HudPreviewVisibilityPolicy.ShouldShowInnerCanvasLabel(
            isSelected: IsSelected,
            hasAnySelection: SuppressFloatingCanvasBadges,
            isDragging: SuppressFloatingCanvasBadges,
            isAnnotatedMenuScreen: IsAnnotatedMenuScreen,
            canvasWidth: CanvasWidth,
            canvasHeight: CanvasHeight,
            isFullscreenTransparentWrapper: IsFullscreenTransparentWrapper,
            isMenuVisualBackdrop: IsMenuVisualBackdrop,
            isParentContainer: Model.IsParentContainer,
            nestedChildrenCount: Model.NestedChildren.Count);
    internal bool IsProgrammaticBoundsSync => _isSyncingFromModel || _isCommittingBounds;
    public int CanvasZPos => IsRevealedChildOverlay
        ? Math.Max(60, ZPos + 60)
        : HudPreviewVisibilityPolicy.ResolveCanvasZPos(Model, ZPos);
    private bool IsCleanRankSimulationAutoPreview =>
        _isAutoPreviewVisible &&
        !Model.IsHiddenByUser &&
        string.Equals(Model.Id, "RankPanel", StringComparison.OrdinalIgnoreCase);
    public bool ShowHiddenOutline =>
        IsVisibleOnCanvas &&
        !IsCleanRankSimulationAutoPreview &&
        (!Model.Visible || Model.IsHiddenByUser || Model.Alpha == 0);
    public Brush HiddenOutlineBrush => Model.IsHiddenByUser ? UserHiddenOutlineBrush : StockHiddenOutlineBrush;
    public string HiddenPreviewBadgeText => Model.IsHiddenByUser ? "oculto" : (!Model.Visible ? "visible 0" : "alpha 0");
    public string LayerKindLabel => Model.IsParentContainer
        ? "Contenedor"
        : IsMenuVisualBackdrop
            ? "Fondo / Visualización"
            : IsProtectedBackground
                ? "Fondo protegido"
                : Kind switch
                {
                    HudElementKind.Text => "Texto",
                    HudElementKind.Rectangle => "Panel",
                    HudElementKind.Circle => "Círculo",
                    HudElementKind.Image => "Imagen",
                    HudElementKind.Gif => "GIF",
                    HudElementKind.ActionButton => "Botón",
                    _ => "Control"
                };
    public bool CanToggleLayerVisibility => !HudPreviewVisibilityPolicy.IsProtectedStructuralContainer(Model);
    public string LayerVisibilityIcon => Visible ? "Ocultar" : "Mostrar";
    public bool ShowGenericControlFallbackLabel =>
        IsGenericControlKind &&
        !Model.IsParentContainer &&
        !IsFullscreenTransparentWrapper &&
        !IsMenuVisualBackdrop &&
        !HudPreviewVisibilityPolicy.IsInventoryInternalPlaceholder(Model) &&
        !string.Equals(Model.Id, "RankPanel", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(Model.Id, "EventPromo", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(Model.Id, "FriendsContainer", StringComparison.OrdinalIgnoreCase) &&
        !IsListPanelControl &&
        !HasResolvedImage &&
        !HasVisibleSubElements;

    public HorizontalAlignment PreviewTextHorizontalAlignment
    {
        get
        {
            var align = Model.TextAlignmentRaw;
            if (string.IsNullOrWhiteSpace(align))
            {
                return HorizontalAlignment.Center;
            }

            if (align.Contains("west", StringComparison.OrdinalIgnoreCase) ||
                align.Contains("left", StringComparison.OrdinalIgnoreCase))
            {
                return HorizontalAlignment.Left;
            }

            if (align.Contains("east", StringComparison.OrdinalIgnoreCase) ||
                align.Contains("right", StringComparison.OrdinalIgnoreCase))
            {
                return HorizontalAlignment.Right;
            }

            return HorizontalAlignment.Center;
        }
    }

    public TextAlignment PreviewTextAlignment => PreviewTextHorizontalAlignment switch
    {
        HorizontalAlignment.Left => TextAlignment.Left,
        HorizontalAlignment.Right => TextAlignment.Right,
        _ => TextAlignment.Center
    };

    public string DisplayLabel
    {
        get
        {
            if (string.IsNullOrWhiteSpace(LabelText))
            {
                return string.Equals(Model.Id, "SpectatorGUIHealth", StringComparison.OrdinalIgnoreCase) && Model.SubElements.Count == 0
                    ? "125"
                    : FriendlyName;
            }

            var resolved = ResolveDisplayText(LabelText);
            if (resolved.StartsWith('#') ||
                (resolved.StartsWith('%') && resolved.EndsWith('%')) ||
                HudControlDisplayNames.IsLikelyRawTechnicalIdentifier(resolved))
            {
                return FriendlyName;
            }

            return resolved;
        }
    }

    public void UpdateScheme(VdfDocument? schemeDocument)
    {
        _schemeDocument = schemeDocument;
        RefreshVisualBrushesAndFont();
        ResolveAbsoluteImagePath();
        RefreshPreviewSubElements();
    }

    public void UpdateCanvasVisibility(
        bool showHiddenElements,
        bool isAutoPreviewVisible = false,
        bool isSuppressedByOverlap = false,
        bool isContextualVisible = true,
        bool showUserHiddenElements = false)
    {
        _isAutoPreviewVisible = isAutoPreviewVisible;
        var showHiddenMatch = HudPreviewVisibilityPolicy.ShouldShowHiddenElement(
            Model,
            showHiddenElements,
            showUserHiddenElements);
        var suppressHiddenInventoryPlaceholder =
            !Model.Visible &&
            !showHiddenElements &&
            HudPreviewVisibilityPolicy.IsInventoryInternalPlaceholder(Model);
        IsVisibleOnCanvas = !suppressHiddenInventoryPlaceholder &&
                            isContextualVisible &&
                            ((Visible && !isSuppressedByOverlap) || showHiddenMatch || _isAutoPreviewVisible);
        ShowHiddenPreviewBadge = ShowHiddenOutline;
        RefreshHiddenHitboxMinimumSize();
        RefreshPreviewOpacity();
        OnPropertyChanged(nameof(ShowHiddenOutline));
        OnPropertyChanged(nameof(HiddenOutlineBrush));
        OnPropertyChanged(nameof(HiddenPreviewBadgeText));
        OnPropertyChanged(nameof(LayerVisibilityIcon));
    }

    private void RefreshHiddenHitboxMinimumSize()
    {
        var isHiddenState = !Model.Visible || Model.IsHiddenByUser || Model.Alpha == 0;
        var minSize = (isHiddenState && IsVisibleOnCanvas) ? 20.0 : 10.0;
        var targetW = Math.Max(minSize, Model.CanvasWidth);
        var targetH = Math.Max(minSize, Model.CanvasHeight);

        if (Math.Abs(CanvasWidth - targetW) > 0.05 || Math.Abs(CanvasHeight - targetH) > 0.05)
        {
            _isSyncingFromModel = true;
            try
            {
                CanvasWidth = targetW;
                CanvasHeight = targetH;
            }
            finally
            {
                _isSyncingFromModel = false;
            }
        }
    }

    private void RefreshPreviewOpacity()
    {
        var baseOpacity = Math.Clamp(Model.Alpha / 255.0, 0.0, 1.0);
        if (IsCleanRankSimulationAutoPreview)
        {
            PreviewOpacity = baseOpacity > 0.01 ? baseOpacity : 1.0;
            return;
        }

        if (IsVisibleOnCanvas && (!Model.Visible || Model.IsHiddenByUser || Model.Alpha == 0))
        {
            PreviewOpacity = baseOpacity > 0.01
                ? Math.Min(baseOpacity, HudPreviewVisibilityPolicy.DimmedHiddenPreviewOpacity)
                : HudPreviewVisibilityPolicy.DimmedHiddenPreviewOpacity;
            return;
        }

        PreviewOpacity = baseOpacity;
    }

    public bool TryGetMovementBounds(
        double canvasWidth,
        double canvasHeight,
        out double minX,
        out double minY,
        out double maxX,
        out double maxY)
    {
        if (HudChildBoundaryClamp.TryGetParentBounds(Model, out var parentRect))
        {
            minX = parentRect.X;
            minY = parentRect.Y;
            maxX = parentRect.X + parentRect.Width;
            maxY = parentRect.Y + parentRect.Height;
            return true;
        }

        minX = 0.0;
        minY = 0.0;
        maxX = canvasWidth;
        maxY = canvasHeight;
        return false;
    }

    public void PreviewBounds(double x, double y, double width, double height)
    {
        if (Model.IsRootScreenLocked || IsFullscreenTransparentWrapper)
        {
            return;
        }

        var nextW = Math.Round(Math.Max(10.0, width), 1);
        var nextH = Math.Round(Math.Max(10.0, height), 1);
        if (HudChildBoundaryClamp.TryGetParentBounds(Model, out _))
        {
            var clamped = HudChildBoundaryClamp.ClampCanvasResize(
                Model,
                x,
                y,
                nextW,
                nextH,
                _layoutResolver.CanvasWidth,
                _layoutResolver.CanvasHeight);
            CanvasX = clamped.X;
            CanvasY = clamped.Y;
            CanvasWidth = clamped.Width;
            CanvasHeight = clamped.Height;
            return;
        }

        CanvasX = Math.Round(x, 1);
        CanvasY = Math.Round(y, 1);
        CanvasWidth = nextW;
        CanvasHeight = nextH;
        if (Model.NestedChildren.Count > 0)
        {
            HudScreenParser.SyncNestedChildrenToParentBounds(Model, CanvasX, CanvasY, CanvasWidth, CanvasHeight);
        }
    }

    public void SyncFromModel() => SyncFromModel(useMinmode: false);

    public void SyncFromModel(bool useMinmode)
    {
        _isSyncingFromModel = true;
        _lastUseMinmode = useMinmode;
        try
        {
            var isHiddenShown = IsVisibleOnCanvas && (!Model.Visible || Model.IsHiddenByUser || Model.Alpha == 0);
            var minSize = isHiddenShown ? 20.0 : 10.0;
            CanvasX = Model.CanvasX;
            CanvasY = Model.CanvasY;
            CanvasWidth = Math.Max(minSize, Model.CanvasWidth);
            CanvasHeight = Math.Max(minSize, Model.CanvasHeight);
            ZPos = Model.ZPos;
            Visible = Model.Visible;
            OpacityPercent = (int)Math.Round(Model.Alpha * 100.0 / 255.0);
            RefreshPreviewOpacity();
            ShowHiddenPreviewBadge = ShowHiddenOutline;
            BgColorText = Model.BgColorRaw ?? Model.FillColorRaw ?? string.Empty;
            FgColorText = Model.FgColorRaw ?? string.Empty;
            Font = (useMinmode && !string.IsNullOrWhiteSpace(Model.FontMinmode)
                ? Model.FontMinmode
                : Model.Font) ?? string.Empty;
            LabelText = Model.LabelText ?? string.Empty;
            Image = Model.Image ?? string.Empty;

            if (Model.SubElements.Count > 0)
            {
                HudScreenParser.SyncNestedChildrenToParentBounds(Model, CanvasX, CanvasY, CanvasWidth, CanvasHeight);
                RecalculateSubElementsForSize(CanvasWidth, CanvasHeight);
            }
            else if (Model.NestedChildren.Count > 0)
            {
                HudScreenParser.SyncNestedChildrenToParentBounds(Model, CanvasX, CanvasY, CanvasWidth, CanvasHeight);
            }

            RefreshVisualBrushesAndFont();
            ResolveAbsoluteImagePath();
            RefreshPreviewSubElements();
            OnPropertyChanged(nameof(DisplayLabel));
            OnPropertyChanged(nameof(FriendlyName));
            OnPropertyChanged(nameof(TechnicalId));
            OnPropertyChanged(nameof(HasResolvedImage));
            OnPropertyChanged(nameof(HasResolvedBorderImage));
            OnPropertyChanged(nameof(HasVisibleSubElements));
            OnPropertyChanged(nameof(ShowGenericControlFallbackLabel));
            OnPropertyChanged(nameof(PreviewTextHorizontalAlignment));
            OnPropertyChanged(nameof(PreviewTextAlignment));
            OnPropertyChanged(nameof(HasParentContainer));
            OnPropertyChanged(nameof(Capabilities));
            OnPropertyChanged(nameof(ControlCategoryDisplayName));
            OnPropertyChanged(nameof(CanMoveOrResize));
            OnPropertyChanged(nameof(CanvasZPos));
            OnPropertyChanged(nameof(ShowHiddenOutline));
            OnPropertyChanged(nameof(HiddenOutlineBrush));
            OnPropertyChanged(nameof(HiddenPreviewBadgeText));
            OnPropertyChanged(nameof(LayerVisibilityIcon));
            OnPropertyChanged(nameof(IsExplicitlyOffscreenOrPreviewed));
            OnPropertyChanged(nameof(IsExplicitlyZeroSized));
            OnPropertyChanged(nameof(OffscreenOrZeroBadgeText));
            OnPropertyChanged(nameof(HasOffscreenOrZeroBadge));
            OnPropertyChanged(nameof(ShowOutOfBoundsAspectBadge));
        }
        finally
        {
            _isSyncingFromModel = false;
        }
    }

    partial void OnCanvasWidthChanged(double value)
    {
        if (_isSyncingFromModel || _isCommittingBounds)
        {
            return;
        }

        RefreshSubElementsForCurrentSize(fullRefresh: false);
    }

    partial void OnCanvasHeightChanged(double value)
    {
        if (_isSyncingFromModel || _isCommittingBounds)
        {
            return;
        }

        RefreshSubElementsForCurrentSize(fullRefresh: false);
    }

    public void UpdateParentContainerOffset(double parentX, double parentY, double parentW, double parentH)
    {
        var prevSync = _isSyncingFromModel;
        _isSyncingFromModel = true;
        try
        {
            var localX = CanvasX - Model.ParentOffsetX;
            var localY = CanvasY - Model.ParentOffsetY;

            Model.ParentOffsetX = parentX;
            Model.ParentOffsetY = parentY;
            Model.ParentContainerWidth = parentW;
            Model.ParentContainerHeight = parentH;

            CanvasX = Math.Round(parentX + localX, 1);
            CanvasY = Math.Round(parentY + localY, 1);
            Model.CanvasX = CanvasX;
            Model.CanvasY = CanvasY;
        }
        finally
        {
            _isSyncingFromModel = prevSync;
        }
    }

    internal void ApplyLiveDynamicPreviewPosition(double x, double y)
    {
        var prevSync = _isSyncingFromModel;
        _isSyncingFromModel = true;
        try
        {
            CanvasX = Math.Round(x, 1);
            CanvasY = Math.Round(y, 1);
            Model.CanvasX = CanvasX;
            Model.CanvasY = CanvasY;
        }
        finally
        {
            _isSyncingFromModel = prevSync;
        }
    }

    public void CommitBoundsToModel() => CommitBoundsToModel(isMinmode: false, autoAnchorByZone: false);

    public void CommitBoundsToModel(bool isMinmode) => CommitBoundsToModel(isMinmode, autoAnchorByZone: false);

    public void CommitBoundsToModel(bool isMinmode, bool autoAnchorByZone)
    {
        if (Model.IsRootScreenLocked)
        {
            return;
        }

        _isCommittingBounds = true;
        try
        {
            var clamped = Model.IsNestedChild && HudChildBoundaryClamp.TryGetParentBounds(Model, out _)
                ? HudChildBoundaryClamp.ClampCanvasResize(
                    Model,
                    CanvasX,
                    CanvasY,
                    CanvasWidth,
                    CanvasHeight,
                    _layoutResolver.CanvasWidth,
                    _layoutResolver.CanvasHeight)
                : VguiLayoutResolver.ClampBoundsToCanvas(
                    CanvasX,
                    CanvasY,
                    CanvasWidth,
                    CanvasHeight,
                    _layoutResolver.CanvasWidth,
                    _layoutResolver.CanvasHeight);
            CanvasWidth = clamped.Width;
            CanvasHeight = clamped.Height;
            CanvasX = clamped.X;
            CanvasY = clamped.Y;

            var localX = CanvasX - Model.ParentOffsetX;
            var localY = CanvasY - Model.ParentOffsetY;
            var containerW = Model.ParentContainerWidth ?? _layoutResolver.CanvasWidth;
            var containerH = Model.ParentContainerHeight ?? _layoutResolver.CanvasHeight;

            Model.CanvasX = CanvasX;
            Model.CanvasY = CanvasY;
            Model.CanvasWidth = CanvasWidth;
            Model.CanvasHeight = CanvasHeight;
            if (Model.NestedChildren.Count > 0)
            {
                HudScreenParser.SyncNestedChildrenToParentBounds(Model, CanvasX, CanvasY, CanvasWidth, CanvasHeight);
            }

            var allowRelative = HudAnchorCalculator.CanChildUseRelativeAnchors(
                Model,
                _layoutResolver.CanvasWidth,
                _layoutResolver.CanvasHeight);

            if (isMinmode)
            {
                Model.MinmodeBoundsModifiedByUser = true;
                Model.XPosMinmodeRaw = _layoutResolver.ToVguiCoordinate(
                    localX,
                    containerW,
                    CanvasWidth,
                    Model.XPosMinmodeRaw ?? Model.XPosRaw,
                    autoAnchorByZone,
                    isHorizontal: true,
                    allowRelativeTokens: allowRelative);
                Model.YPosMinmodeRaw = _layoutResolver.ToVguiCoordinate(
                    localY,
                    containerH,
                    CanvasHeight,
                    Model.YPosMinmodeRaw ?? Model.YPosRaw,
                    autoAnchorByZone,
                    isHorizontal: false,
                    allowRelativeTokens: allowRelative);
                Model.WideMinmodeRaw = _layoutResolver.ToVguiSize(
                    CanvasWidth,
                    containerW,
                    allowRelative ? (Model.WideMinmodeRaw ?? Model.WideRaw) : null);
                Model.TallMinmodeRaw = _layoutResolver.ToVguiSize(
                    CanvasHeight,
                    containerH,
                    allowRelative ? (Model.TallMinmodeRaw ?? Model.TallRaw) : null);
            }
            else
            {
                Model.BoundsModifiedByUser = true;
                Model.XPosRaw = _layoutResolver.ToVguiCoordinate(
                    localX,
                    containerW,
                    CanvasWidth,
                    Model.XPosRaw,
                    autoAnchorByZone,
                    isHorizontal: true,
                    allowRelativeTokens: allowRelative);
                Model.YPosRaw = _layoutResolver.ToVguiCoordinate(
                    localY,
                    containerH,
                    CanvasHeight,
                    Model.YPosRaw,
                    autoAnchorByZone,
                    isHorizontal: false,
                    allowRelativeTokens: allowRelative);
                Model.WideRaw = _layoutResolver.ToVguiSize(
                    CanvasWidth,
                    containerW,
                    allowRelative ? Model.WideRaw : null);
                Model.TallRaw = _layoutResolver.ToVguiSize(
                    CanvasHeight,
                    containerH,
                    allowRelative ? Model.TallRaw : null);
            }

            RefreshBorderPreview();
            RefreshSubElementsForCurrentSize(fullRefresh: true);
        }
        finally
        {
            _isCommittingBounds = false;
        }
    }

    public HudOutOfBoundsResult UpdateAspectOutOfBoundsState(
        double canvasWidth,
        double canvasHeight,
        string aspectShortLabel,
        Func<HudVisualElement, HudOverlayRect?>? liveRectLookup = null)
    {
        var abs = HudOverlayGeometry.ResolveAbsoluteBounds(Model, liveRectLookup);
        var isFullBackdrop = Model.IsRootScreenLocked ||
                             (abs.X <= 0.5 && abs.Y <= 0.5 && abs.Width >= canvasWidth - 0.5 && abs.Height >= canvasHeight - 0.5);
        var result = HudAnchorCalculator.EvaluateOutOfBounds(
            abs,
            canvasWidth,
            canvasHeight,
            Model.Visible && !Model.IsHiddenByUser,
            isFullBackdrop,
            aspectShortLabel);

        IsOutOfBoundsInActiveAspect = result.Kind != HudOutOfBoundsKind.Inside;
        OutOfBoundsBadgeText = result.BadgeText ?? string.Empty;
        OnPropertyChanged(nameof(IsExplicitlyOffscreenOrPreviewed));
        OnPropertyChanged(nameof(IsExplicitlyZeroSized));
        OnPropertyChanged(nameof(OffscreenOrZeroBadgeText));
        OnPropertyChanged(nameof(HasOffscreenOrZeroBadge));
        OnPropertyChanged(nameof(ShowOutOfBoundsAspectBadge));
        return result;
    }

    public HudElementSnapshot CaptureSnapshot() => new(
        Model.CanvasX,
        Model.CanvasY,
        Model.CanvasWidth,
        Model.CanvasHeight,
        Model.XPosRaw,
        Model.YPosRaw,
        Model.WideRaw,
        Model.TallRaw,
        Model.Visible,
        Model.Alpha,
        Model.BgColorRaw,
        Model.FgColorRaw,
        Model.FillColorRaw,
        Model.Font,
        Model.LabelText,
        Model.Image,
        Model.ZPos,
        Model.BgColorModifiedByUser,
        Model.BorderModifiedByUser,
        Model.BorderName,
        Model.BorderDefaultName,
        Model.BorderArmedName,
        Model.PaintBorder,
        Model.CustomBorderColorRaw,
        Model.CustomBorderThickness,
        Model.CustomBorderRounded,
        Model.CustomBorderImage,
        Model.ImageModifiedByUser,
        Model.ScaleImage,
        Model.BoundsModifiedByUser,
        Model.IsHiddenByUser,
        Model.XPosMinmodeRaw,
        Model.YPosMinmodeRaw,
        Model.WideMinmodeRaw,
        Model.TallMinmodeRaw,
        Model.MinmodeBoundsModifiedByUser,
        Model.CommandRaw,
        Model.DefaultBgColorRaw,
        Model.ArmedBgColorRaw,
        Model.DepressedBgColorRaw,
        Model.DefaultFgColorRaw,
        Model.ArmedFgColorRaw,
        Model.DepressedFgColorRaw,
        Model.ImageDrawColorRaw,
        Model.ImageArmedColorRaw,
        Model.PaintBackgroundTypeRaw,
        Model.PaintBackground,
        Model.ButtonStatesModifiedByUser,
        Model.VisibleModifiedByUser,
        Model.SpecialTextOrFontModifiedByUser,
        Model.OpacityModifiedByUser,
        Model.PinToSibling,
        Model.PinToSiblingCorner,
        Model.PinCornerToSibling,
        Model.PinToSiblingModifiedByUser,
        Model.ScaleImageModifiedByUser);

    public void ApplySnapshot(HudElementSnapshot snapshot)
    {
        Model.CanvasX = snapshot.CanvasX;
        Model.CanvasY = snapshot.CanvasY;
        Model.CanvasWidth = snapshot.CanvasWidth;
        Model.CanvasHeight = snapshot.CanvasHeight;
        Model.XPosRaw = snapshot.XPosRaw;
        Model.YPosRaw = snapshot.YPosRaw;
        Model.WideRaw = snapshot.WideRaw;
        Model.TallRaw = snapshot.TallRaw;
        Model.XPosMinmodeRaw = snapshot.XPosMinmodeRaw;
        Model.YPosMinmodeRaw = snapshot.YPosMinmodeRaw;
        Model.WideMinmodeRaw = snapshot.WideMinmodeRaw;
        Model.TallMinmodeRaw = snapshot.TallMinmodeRaw;
        Model.MinmodeBoundsModifiedByUser = snapshot.MinmodeBoundsModifiedByUser;
        Model.Visible = snapshot.Visible;
        Model.Alpha = snapshot.Alpha;
        Model.BgColorRaw = snapshot.BgColorRaw;
        Model.FgColorRaw = snapshot.FgColorRaw;
        Model.FillColorRaw = snapshot.FillColorRaw;
        Model.Font = snapshot.Font;
        Model.LabelText = snapshot.LabelText;
        Model.CommandRaw = snapshot.CommandRaw;
        Model.Image = snapshot.Image;
        Model.ImageModifiedByUser = snapshot.ImageModifiedByUser;
        Model.ScaleImage = snapshot.ScaleImage;
        Model.BoundsModifiedByUser = snapshot.BoundsModifiedByUser;
        Model.IsHiddenByUser = snapshot.IsHiddenByUser;
        Model.ZPos = snapshot.ZPos;
        Model.BgColorModifiedByUser = snapshot.BgColorModifiedByUser;
        Model.BorderModifiedByUser = snapshot.BorderModifiedByUser;
        Model.BorderName = snapshot.BorderName;
        Model.BorderDefaultName = snapshot.BorderDefaultName;
        Model.BorderArmedName = snapshot.BorderArmedName;
        Model.PaintBorder = snapshot.PaintBorder;
        Model.CustomBorderColorRaw = snapshot.CustomBorderColorRaw;
        Model.CustomBorderThickness = snapshot.CustomBorderThickness;
        Model.CustomBorderRounded = snapshot.CustomBorderRounded;
        Model.CustomBorderImage = snapshot.CustomBorderImage;
        Model.DefaultBgColorRaw = snapshot.DefaultBgColorRaw;
        Model.ArmedBgColorRaw = snapshot.ArmedBgColorRaw;
        Model.DepressedBgColorRaw = snapshot.DepressedBgColorRaw;
        Model.DefaultFgColorRaw = snapshot.DefaultFgColorRaw;
        Model.ArmedFgColorRaw = snapshot.ArmedFgColorRaw;
        Model.DepressedFgColorRaw = snapshot.DepressedFgColorRaw;
        Model.ImageDrawColorRaw = snapshot.ImageDrawColorRaw;
        Model.ImageArmedColorRaw = snapshot.ImageArmedColorRaw;
        Model.PaintBackgroundTypeRaw = snapshot.PaintBackgroundTypeRaw;
        Model.PaintBackground = snapshot.PaintBackground;
        Model.ButtonStatesModifiedByUser = snapshot.ButtonStatesModifiedByUser;
        Model.VisibleModifiedByUser = snapshot.VisibleModifiedByUser;
        Model.SpecialTextOrFontModifiedByUser = snapshot.SpecialTextOrFontModifiedByUser;
        Model.OpacityModifiedByUser = snapshot.OpacityModifiedByUser;
        Model.PinToSibling = snapshot.PinToSibling;
        Model.PinToSiblingCorner = snapshot.PinToSiblingCorner;
        Model.PinCornerToSibling = snapshot.PinCornerToSibling;
        Model.PinToSiblingModifiedByUser = snapshot.PinToSiblingModifiedByUser;
        Model.ScaleImageModifiedByUser = snapshot.ScaleImageModifiedByUser;

        SyncFromModel();
    }

    partial void OnButtonPreviewStateChanged(HudButtonPreviewState value)
    {
        RefreshVisualBrushesAndFont();
        RefreshPreviewSubElements();
    }

    public void RefreshVisualBrushesAndFont()
    {
        RefreshBorderPreview();

        var isButton = Capabilities.SupportsButtonStates;
        var stateBgRaw = isButton ? ResolveActiveButtonBgRaw() : null;
        var stateFgRaw = isButton ? ResolveActiveButtonFgRaw() : null;

        var isSpectatorGuiHealth = string.Equals(Model.Id, "SpectatorGUIHealth", StringComparison.OrdinalIgnoreCase);
        var fg = _schemeService.ResolveColor(_schemeDocument, stateFgRaw)
            ?? _schemeService.ResolveColor(_schemeDocument, FgColorText)
            ?? (isSpectatorGuiHealth
                ? _schemeService.ResolveColor(_schemeDocument, Model.SourceBlock?.GetPropertyValue("TextColor"))
                : null)
            ?? _schemeService.ResolveColor(_schemeDocument, "TanLight")
            ?? new HudColor(235, 226, 202, 255);

        PreviewForegroundBrush = CreateFrozenBrush(fg);

        var effectiveBgRaw = !string.IsNullOrWhiteSpace(stateBgRaw) ? stateBgRaw : BgColorText;
        var bg = _schemeService.ResolveColor(_schemeDocument, effectiveBgRaw);
        if (Model.IsKillfeedPanel)
        {
            PreviewBackgroundBrush = CreateFrozenBrush(new HudColor(16, 20, 28, 35));
        }
        else if (Model.IsDamageAccountPanel || isSpectatorGuiHealth)
        {
            PreviewBackgroundBrush = Brushes.Transparent;
        }
        else if (bg is not null &&
                 (!isButton ||
                  Model.PaintBackground != false ||
                  !string.IsNullOrWhiteSpace(stateBgRaw) ||
                  Model.BgColorModifiedByUser))
        {
            PreviewBackgroundBrush = CreateFrozenBrush(bg.Value);
        }
        else if (_resolvedBorderFillColor is { A: > 0 } borderFill && !HasResolvedBorderImage)
        {
            PreviewBackgroundBrush = CreateFrozenBrush(borderFill);
        }
        else if (bg is not null && isButton && Model.PaintBackground == false)
        {
            PreviewBackgroundBrush = Brushes.Transparent;
        }
        else if (Kind is HudElementKind.Rectangle or HudElementKind.Circle)
        {
            PreviewBackgroundBrush = CreateFrozenBrush(new HudColor(59, 130, 246, 175));
        }
        else if (HasResolvedImage || HasResolvedBorderImage || (isButton && Model.PaintBackground == false))
        {
            PreviewBackgroundBrush = Brushes.Transparent;
        }
        else if (IsListPanelControl)
        {
            PreviewBackgroundBrush = CreateFrozenBrush(new HudColor(16, 20, 28, 120));
        }
        else if (Model.IsParentContainer ||
                 Model.SubElements.Count > 0 ||
                 string.Equals(Model.ControlName, "CTFPlayerModelPanel", StringComparison.OrdinalIgnoreCase))
        {
            PreviewBackgroundBrush = Brushes.Transparent;
        }
        else if (IsButtonWithLabel)
        {
            PreviewBackgroundBrush = CreateFrozenBrush(new HudColor(52, 48, 44, 225));
        }
        else
        {
            PreviewBackgroundBrush = CreateFrozenBrush(new HudColor(45, 52, 68, 95));
        }

        if (string.Equals(Model.PaintBackgroundTypeRaw?.Trim(), "2", StringComparison.Ordinal) &&
            PreviewCornerRadius == new CornerRadius(0))
        {
            PreviewCornerRadius = new CornerRadius(6);
        }

        var fontMeta = _schemeService.ResolveFontMetadata(_schemeDocument, Font);
        PreviewFontFamily = _fontRegistry is not null
            ? _fontRegistry.ResolveWpfFontFamily(_schemeDocument, Font)
            : new FontFamily(fontMeta.FamilyName);
        PreviewFontSize = fontMeta.ApproximatePixelSize;
    }

    private string? ResolveActiveButtonBgRaw() => ButtonPreviewState switch
    {
        HudButtonPreviewState.Armed => NullIfEmpty(Model.ArmedBgColorRaw) ?? NullIfEmpty(Model.DefaultBgColorRaw) ?? NullIfEmpty(BgColorText),
        HudButtonPreviewState.Depressed => NullIfEmpty(Model.DepressedBgColorRaw) ?? NullIfEmpty(Model.ArmedBgColorRaw) ?? NullIfEmpty(Model.DefaultBgColorRaw) ?? NullIfEmpty(BgColorText),
        _ => NullIfEmpty(Model.DefaultBgColorRaw) ?? NullIfEmpty(BgColorText)
    };

    private string? ResolveActiveButtonFgRaw() => ButtonPreviewState switch
    {
        HudButtonPreviewState.Armed => NullIfEmpty(Model.ArmedFgColorRaw) ?? NullIfEmpty(Model.DefaultFgColorRaw) ?? NullIfEmpty(FgColorText),
        HudButtonPreviewState.Depressed => NullIfEmpty(Model.DepressedFgColorRaw) ?? NullIfEmpty(Model.ArmedFgColorRaw) ?? NullIfEmpty(Model.DefaultFgColorRaw) ?? NullIfEmpty(FgColorText),
        _ => NullIfEmpty(Model.DefaultFgColorRaw) ?? NullIfEmpty(FgColorText)
    };

    private string? ResolveActiveButtonBorderKey() => ButtonPreviewState switch
    {
        HudButtonPreviewState.Armed or HudButtonPreviewState.Depressed =>
            NullIfEmpty(Model.BorderArmedName) ?? NullIfEmpty(Model.BorderDefaultName) ?? NullIfEmpty(Model.BorderName),
        _ => NullIfEmpty(Model.BorderDefaultName) ?? NullIfEmpty(Model.BorderName) ?? NullIfEmpty(Model.BorderArmedName)
    };

    private string? ResolveActiveButtonImageTintRaw() => ButtonPreviewState switch
    {
        HudButtonPreviewState.Armed or HudButtonPreviewState.Depressed =>
            NullIfEmpty(Model.ImageArmedColorRaw) ?? NullIfEmpty(Model.ImageDrawColorRaw),
        _ => NullIfEmpty(Model.ImageDrawColorRaw)
    };

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public void RefreshBorderPreview()
    {
        if (Model.PaintBorder == false ||
            string.Equals(Model.BorderName, "NoBorder", StringComparison.OrdinalIgnoreCase))
        {
            _resolvedBorderFillColor = null;
            PreviewBorderBrush = Brushes.Transparent;
            PreviewBorderThickness = new Thickness(0);
            PreviewCornerRadius = new CornerRadius(0);
            PreviewBorderImagePath = null;
            PreviewBorderImageSource = null;
            OnPropertyChanged(nameof(HasResolvedBorderImage));
            return;
        }

        if (Model.BorderModifiedByUser && !string.IsNullOrWhiteSpace(Model.CustomBorderColorRaw))
        {
            _resolvedBorderFillColor = null;
            var customColor = _schemeService.ResolveColor(_schemeDocument, Model.CustomBorderColorRaw);
            var thickness = Math.Clamp(Model.CustomBorderThickness, 0, 8);
            PreviewBorderBrush = customColor is not null ? CreateFrozenBrush(customColor.Value) : Brushes.Transparent;
            PreviewBorderThickness = new Thickness(thickness);
            PreviewCornerRadius = new CornerRadius(Model.CustomBorderRounded ? Math.Max(4, thickness * 2) : 0);
            var customCorner = Math.Clamp(thickness * 4, 4, 24);
            var customNineSlice = _textureCache?.ResolveNineSliceBorder(
                _projectRootDirectory,
                Model.CustomBorderImage,
                (int)Math.Round(CanvasWidth),
                (int)Math.Round(CanvasHeight),
                16,
                16,
                customCorner,
                customCorner);
            PreviewBorderImageSource = customNineSlice ?? _textureCache?.ResolveTexture(_projectRootDirectory, Model.CustomBorderImage);
            PreviewBorderImagePath = PreviewBorderImageSource is not null ? null : ResolveMediaFilePath(Model.CustomBorderImage);
            OnPropertyChanged(nameof(HasResolvedBorderImage));
            return;
        }

        var borderKey = ResolveTargetIdActiveBorderKey()
            ?? (Capabilities.SupportsButtonStates
                ? ResolveActiveButtonBorderKey()
                : Model.BorderName ?? Model.BorderDefaultName ?? Model.BorderArmedName);
        var resolved = _schemeService.ResolveBorderPreview(_schemeDocument, borderKey);
        if (!resolved.HasBorder)
        {
            _resolvedBorderFillColor = null;
            PreviewBorderBrush = Brushes.Transparent;
            PreviewBorderThickness = new Thickness(0);
            PreviewCornerRadius = new CornerRadius(0);
            PreviewBorderImagePath = null;
            PreviewBorderImageSource = null;
            OnPropertyChanged(nameof(HasResolvedBorderImage));
            return;
        }

        _resolvedBorderFillColor = resolved.BackgroundColor;
        PreviewBorderBrush = CreateFrozenBrush(resolved.BorderColor);
        PreviewBorderThickness = new Thickness(resolved.Thickness <= 0 ? 0 : Math.Clamp(resolved.Thickness, 1, 8));
        PreviewCornerRadius = new CornerRadius(resolved.IsRounded ? 6 : 0);
        var borderTint = _schemeService.ResolveColor(_schemeDocument, resolved.ImageDrawColorRaw);
        PreviewBorderImageSource = resolved.IsScalableImage
            ? _textureCache?.ResolveNineSliceBorder(
                _projectRootDirectory,
                resolved.ImageName,
                (int)Math.Round(CanvasWidth),
                (int)Math.Round(CanvasHeight),
                resolved.SrcCornerWidth,
                resolved.SrcCornerHeight,
                resolved.DrawCornerWidth,
                resolved.DrawCornerHeight,
                borderTint)
            : _textureCache?.ResolveTexture(_projectRootDirectory, resolved.ImageName, borderTint);
        PreviewBorderImagePath = PreviewBorderImageSource is not null ? null : ResolveMediaFilePath(resolved.ImageName);
        OnPropertyChanged(nameof(HasResolvedBorderImage));
    }

    private string? ResolveTargetIdActiveBorderKey()
    {
        if (!string.Equals(Model.Id, "TargetIDBG", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var explicitBorder = Capabilities.SupportsButtonStates
            ? ResolveActiveButtonBorderKey()
            : Model.BorderName ?? Model.BorderDefaultName ?? Model.BorderArmedName;

        if (Model.BorderModifiedByUser ||
            (!string.IsNullOrWhiteSpace(explicitBorder) &&
             !string.Equals(explicitBorder, "TFFatLineBorder", StringComparison.OrdinalIgnoreCase)))
        {
            return explicitBorder;
        }

        if (Model.SourceBlock is { } src)
        {
            if (!string.IsNullOrWhiteSpace(src.GetPropertyValue("teambg_3")) &&
                _schemeService.ResolveBorderPreview(_schemeDocument, "TFFatLineBorderBlueBG").HasBorder)
            {
                return "TFFatLineBorderBlueBG";
            }

            if (!string.IsNullOrWhiteSpace(src.GetPropertyValue("teambg_2")) &&
                _schemeService.ResolveBorderPreview(_schemeDocument, "TFFatLineBorderRedBG").HasBorder)
            {
                return "TFFatLineBorderRedBG";
            }
        }

        return explicitBorder;
    }

    private void RefreshSubElementsForCurrentSize(bool fullRefresh)
    {
        if (Model.SubElements.Count == 0)
        {
            return;
        }

        var sizeChanged = Math.Abs(CanvasWidth - _lastSubElementsWidth) > 0.05 ||
                          Math.Abs(CanvasHeight - _lastSubElementsHeight) > 0.05;
        if (sizeChanged)
        {
            RecalculateSubElementsForSize(CanvasWidth, CanvasHeight);
        }
        else if (!fullRefresh)
        {
            return;
        }

        if (!fullRefresh)
        {
            var visibleSubs = Model.SubElements.Where(s => s.Visible).OrderBy(s => s.ZPos).ToList();
            if (visibleSubs.Count == PreviewSubElements.Count)
            {
                for (var i = 0; i < visibleSubs.Count; i++)
                {
                    var src = visibleSubs[i];
                    var dst = PreviewSubElements[i];
                    dst.X = src.X;
                    dst.Y = src.Y;
                    dst.Width = Math.Max(4, src.Width);
                    dst.Height = Math.Max(4, src.Height);
                }

                _lastSubElementsWidth = CanvasWidth;
                _lastSubElementsHeight = CanvasHeight;
                return;
            }
        }

        RefreshPreviewSubElements();
    }

    private void RecalculateSubElementsForSize(double targetWidth, double targetHeight)
    {
        if (Model.PreviewTemplateBlock is { } previewBlock)
        {
            HudScreenParser.PopulateSubElements(_layoutResolver, Model, previewBlock, targetWidth, targetHeight, _lastUseMinmode);
            return;
        }

        if (Model.SourceBlock is not null)
        {
            HudScreenParser.PopulateSubElements(_layoutResolver, Model, Model.SourceBlock, targetWidth, targetHeight, _lastUseMinmode);
            return;
        }

        if (_lastSubElementsWidth > 0 && _lastSubElementsHeight > 0)
        {
            var scaleX = targetWidth / _lastSubElementsWidth;
            var scaleY = targetHeight / _lastSubElementsHeight;
            foreach (var sub in Model.SubElements)
            {
                sub.X *= scaleX;
                sub.Width *= scaleX;
                sub.Y *= scaleY;
                sub.Height *= scaleY;
            }
        }
    }

    public void RefreshPreviewSubElements()
    {
        PreviewSubElements.Clear();
        _lastSubElementsWidth = CanvasWidth;
        _lastSubElementsHeight = CanvasHeight;

        foreach (var sub in Model.SubElements.Where(s => s.Visible).OrderBy(s => s.ZPos))
        {
            var isButtonSubImage = Capabilities.SupportsButtonStates &&
                                   string.Equals(sub.Id, "SubImage", StringComparison.OrdinalIgnoreCase);
            var bg = _schemeService.ResolveColor(_schemeDocument, sub.BgColorRaw);
            var fg = _schemeService.ResolveColor(_schemeDocument, sub.FgColorRaw)
                ?? _schemeService.ResolveColor(_schemeDocument, isButtonSubImage ? ResolveActiveButtonFgRaw() : FgColorText)
                ?? _schemeService.ResolveColor(_schemeDocument, FgColorText)
                ?? new HudColor(235, 226, 202, 255);
            var effectiveTintRaw = isButtonSubImage
                ? ResolveActiveButtonImageTintRaw() ?? sub.ImageDrawColorRaw
                : sub.ImageDrawColorRaw;
            var drawTint = _schemeService.ResolveColor(_schemeDocument, effectiveTintRaw);

            var borderInfo = _schemeService.ResolveBorderPreview(_schemeDocument, sub.BorderName);
            var subBorderBrush = borderInfo.HasBorder ? CreateFrozenBrush(borderInfo.BorderColor) : Brushes.Transparent;
            var subBorderThickness = borderInfo.HasBorder ? new Thickness(Math.Clamp(borderInfo.Thickness, 1, 8)) : new Thickness(0);
            var subCornerRadius = borderInfo.IsRounded ? new CornerRadius(6) : new CornerRadius(0);
            var subBorderTint = _schemeService.ResolveColor(_schemeDocument, borderInfo.ImageDrawColorRaw);
            var subW = Math.Max(4, sub.Width);
            var subH = Math.Max(4, sub.Height);
            var subBorderImageSource = borderInfo.HasBorder
                ? (borderInfo.IsScalableImage
                    ? _textureCache?.ResolveNineSliceBorder(
                        _projectRootDirectory,
                        borderInfo.ImageName,
                        (int)Math.Round(subW),
                        (int)Math.Round(subH),
                        borderInfo.SrcCornerWidth,
                        borderInfo.SrcCornerHeight,
                        borderInfo.DrawCornerWidth,
                        borderInfo.DrawCornerHeight,
                        subBorderTint)
                    : _textureCache?.ResolveTexture(_projectRootDirectory, borderInfo.ImageName, subBorderTint))
                : null;
            var subBorderImagePath = borderInfo.HasBorder && subBorderImageSource is null
                ? ResolveMediaFilePath(borderInfo.ImageName)
                : null;

            var subFontMeta = _schemeService.ResolveFontMetadata(_schemeDocument, sub.Font);
            var subFontFamily = _fontRegistry is not null
                ? _fontRegistry.ResolveWpfFontFamily(_schemeDocument, sub.Font)
                : new FontFamily(subFontMeta.FamilyName);
            var subHAlign = ParseHorizontalAlignment(sub.TextAlignmentRaw);
            var subVAlign = ParseVerticalAlignment(sub.TextAlignmentRaw);
            var subTextAlign = subHAlign switch
            {
                HorizontalAlignment.Left => TextAlignment.Left,
                HorizontalAlignment.Right => TextAlignment.Right,
                _ => TextAlignment.Center
            };

            PreviewSubElements.Add(new HudSubElementRenderItem
            {
                Id = sub.Id,
                X = sub.X,
                Y = sub.Y,
                Width = subW,
                Height = subH,
                ZPos = sub.ZPos,
                LabelText = ResolveDisplayText(sub.LabelText),
                AbsoluteImagePath = ResolveMediaFilePath(sub.Image),
                TextureSource = _textureCache?.ResolveTexture(_projectRootDirectory, sub.Image, drawTint),
                BackgroundBrush = bg is not null ? CreateFrozenBrush(bg.Value) : Brushes.Transparent,
                ForegroundBrush = CreateFrozenBrush(fg),
                BorderBrush = subBorderBrush,
                BorderThickness = subBorderThickness,
                CornerRadius = subCornerRadius,
                BorderImagePath = subBorderImagePath,
                BorderImageSource = subBorderImageSource,
                FontFamily = subFontFamily,
                FontSize = Math.Clamp(Math.Min(subFontMeta.ApproximatePixelSize, Math.Max(6.5, subH * 0.85)), 6.5, 32.0),
                TextHorizontalAlignment = subHAlign,
                TextVerticalAlignment = subVAlign,
                TextAlignment = subTextAlign,
                ImageStretch = sub.ScaleImage ? Stretch.Fill : Stretch.None
            });
        }

        OnPropertyChanged(nameof(HasVisibleSubElements));
        OnPropertyChanged(nameof(ShowGenericControlFallbackLabel));
    }

    private static HorizontalAlignment ParseHorizontalAlignment(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return HorizontalAlignment.Center;
        }

        if (raw.Contains("west", StringComparison.OrdinalIgnoreCase) ||
            raw.Contains("left", StringComparison.OrdinalIgnoreCase))
        {
            return HorizontalAlignment.Left;
        }

        if (raw.Contains("east", StringComparison.OrdinalIgnoreCase) ||
            raw.Contains("right", StringComparison.OrdinalIgnoreCase))
        {
            return HorizontalAlignment.Right;
        }

        return HorizontalAlignment.Center;
    }

    private static VerticalAlignment ParseVerticalAlignment(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return VerticalAlignment.Center;
        }

        if (raw.Contains("north", StringComparison.OrdinalIgnoreCase) ||
            raw.Contains("top", StringComparison.OrdinalIgnoreCase))
        {
            return VerticalAlignment.Top;
        }

        if (raw.Contains("south", StringComparison.OrdinalIgnoreCase) ||
            raw.Contains("bottom", StringComparison.OrdinalIgnoreCase))
        {
            return VerticalAlignment.Bottom;
        }

        return VerticalAlignment.Center;
    }

    private string ResolveDisplayText(string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return string.Empty;
        }

        return _localizationService?.ResolveText(rawText) ?? rawText;
    }

    private void ResolveAbsoluteImagePath()
    {
        var hasActiveButtonSubImage = Capabilities.SupportsButtonStates &&
                                      Model.HasSubImageBlock &&
                                      Model.SubElements.Any(s =>
                                          string.Equals(s.Id, "SubImage", StringComparison.OrdinalIgnoreCase) &&
                                          !string.IsNullOrWhiteSpace(s.Image));
        if (hasActiveButtonSubImage)
        {
            AbsoluteImagePath = null;
            PreviewImageSource = null;
            PreviewImageStretch = Model.ScaleImage ? Stretch.Fill : Stretch.None;
            OnPropertyChanged(nameof(HasResolvedImage));
            OnPropertyChanged(nameof(ShowGenericControlFallbackLabel));
            return;
        }

        var isTargetIdBg = string.Equals(Model.Id, "TargetIDBG", StringComparison.OrdinalIgnoreCase);
        if (isTargetIdBg && !Model.ImageModifiedByUser && HasResolvedBorderImage)
        {
            // TargetIDBG se previsualiza mediante su borde activo (TFFatLineBorderBlueBG / RedBG / personalizado)
            // para evitar que color_panel_brown plano tape el borde 9-slice del equipo.
            AbsoluteImagePath = null;
            PreviewImageSource = null;
            PreviewImageStretch = Stretch.Fill;
            OnPropertyChanged(nameof(HasResolvedImage));
            OnPropertyChanged(nameof(ShowGenericControlFallbackLabel));
            return;
        }

        var effectiveImage = Image;
        if (isTargetIdBg && !Model.ImageModifiedByUser && Model.SourceBlock is { } teamSrc)
        {
            effectiveImage = teamSrc.GetPropertyValue("teambg_3")
                ?? teamSrc.GetPropertyValue("teambg_2")
                ?? Image;
        }

        AbsoluteImagePath = ResolveMediaFilePath(effectiveImage);
        var imageTint = _schemeService.ResolveColor(_schemeDocument, Model.ImageDrawColorRaw);

        ImageSource? resolvedTex = null;
        if (Model.SourceBlock is { } src &&
            int.TryParse(src.GetPropertyValue("src_corner_width"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var srcW) && srcW > 0 &&
            int.TryParse(src.GetPropertyValue("src_corner_height"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var srcH) && srcH > 0 &&
            int.TryParse(src.GetPropertyValue("draw_corner_width"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var drawW) && drawW > 0 &&
            int.TryParse(src.GetPropertyValue("draw_corner_height"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var drawH) && drawH > 0)
        {
            resolvedTex = _textureCache?.ResolveNineSliceBorder(
                _projectRootDirectory,
                effectiveImage,
                (int)Math.Round(CanvasWidth),
                (int)Math.Round(CanvasHeight),
                srcW,
                srcH,
                drawW,
                drawH,
                imageTint);
        }

        PreviewImageSource = resolvedTex ?? _textureCache?.ResolveTexture(_projectRootDirectory, effectiveImage, imageTint);
        PreviewImageStretch = Model.ScaleImage ? Stretch.Fill : Stretch.None;
        OnPropertyChanged(nameof(HasResolvedImage));
        OnPropertyChanged(nameof(ShowGenericControlFallbackLabel));
    }

    private string? ResolveMediaFilePath(string? imageValue)
    {
        if (string.IsNullOrWhiteSpace(imageValue))
        {
            return null;
        }

        var normalized = imageValue.Trim().Replace('/', Path.DirectorySeparatorChar);
        var cleanRel = normalized.TrimStart('.', Path.DirectorySeparatorChar);
        if (cleanRel.StartsWith($"vgui{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
        {
            cleanRel = cleanRel[5..];
        }

        string[] candidates =
        [
            Path.Combine(_projectRootDirectory, "materials", "vgui", normalized),
            Path.Combine(_projectRootDirectory, "materials", "vgui", $"{cleanRel}.png"),
            Path.Combine(_projectRootDirectory, "materials", "vgui", $"{cleanRel}.gif"),
            Path.Combine(_projectRootDirectory, "materials", cleanRel),
            Path.Combine(_projectRootDirectory, normalized)
        ];

        return candidates.FirstOrDefault(File.Exists);
    }

    private static Brush CreateFrozenBrush(HudColor color)
    {
        var brush = new SolidColorBrush(Color.FromArgb(color.A, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }
}

