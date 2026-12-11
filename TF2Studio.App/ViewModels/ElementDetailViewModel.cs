using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TF2Studio.Application.Interfaces;
using TF2Studio.App.Services;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Localization;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.App.ViewModels;

public sealed class ElementLayerEntryViewModel
{
    public required string Id { get; init; }
    public required string FriendlyName { get; init; }
    public required int ZPos { get; init; }
    public required bool IsCurrentElement { get; init; }
    public string DisplayLine => IsCurrentElement
        ? $"★ {FriendlyName} · Orden {ZPos}"
        : $"{FriendlyName} · Orden {ZPos}";
}

public sealed record ContainerChildPreviewItem(
    double X,
    double Y,
    HudCanvasItemViewModel Item);

public sealed record DetailPendingElementChange(
    HudCanvasItemViewModel Target,
    HudElementSnapshot Before,
    HudElementSnapshot After);

public sealed record DetailSiblingNavigationItem(
    HudCanvasItemViewModel Item,
    string DisplayName,
    bool IsCurrent);

/// <summary>
/// ViewModel del modal "Editar en detalle" v2 con vista fiel, capas (zpos), navegación in-place de hijos,
/// imagen .vtf y bordes personalizados.
/// </summary>
public sealed partial class ElementDetailViewModel : ObservableObject
{
    private sealed class DetailElementDraft
    {
        public required HudElementSnapshot BaselineSnapshot { get; init; }
        public required HudElementSnapshot CurrentSnapshot { get; set; }
        public required string? InitialBgColorRaw { get; init; }
        public bool HasPendingCustomBorder { get; set; }
        public bool BorderRemovedByUser { get; set; }
        public bool BorderStateModifiedByUser { get; set; }
        public bool OpacityModifiedByUser { get; set; }
        public bool ImageModifiedByUser { get; set; }
        public bool ScaleImageModifiedByUser { get; set; }
        public bool ButtonStatesModifiedByUser { get; set; }
        public string BorderColorText { get; set; } = "235 226 202 255";
        public int BorderThickness { get; set; } = 2;
        public bool BorderRounded { get; set; }
        public string BorderImagePath { get; set; } = string.Empty;
        public string? PendingCustomBorderName { get; set; }
    }

    private HudCanvasItemViewModel _sourceItem;
    private readonly IReadOnlyList<HudCanvasItemViewModel> _screenItems;
    private readonly StudioProject _project;
    private readonly IHudScreenService _hudScreenService;
    private readonly IFilePickerService _filePickerService;
    private readonly IDialogService _dialogService;
    private readonly ClientSchemeService _schemeService;
    private readonly VguiLayoutResolver _layoutResolver;
    private readonly VdfDocument? _schemeDocument;
    private readonly Tf2FontRegistryService? _fontRegistry;
    private readonly Tf2TextureCacheService? _textureCache;
    private readonly Tf2LocalizationService? _localizationService;
    private readonly Func<HudCanvasItemViewModel, IReadOnlyList<HudCanvasItemViewModel>>? _childrenResolver;
    private readonly IReadOnlyList<string> _fallbackFontPresets;
    private readonly Dictionary<HudCanvasItemViewModel, DetailElementDraft> _draftsByItemFallback = [];
    private readonly HudDetailNavigationSession<HudCanvasItemViewModel, DetailElementDraft> _navigationSession;
    private string? _initialBgColorRaw;

    [ObservableProperty]
    private string _bgColorText;

    [ObservableProperty]
    private string _fgColorText;

    [ObservableProperty]
    private string _font;

    [ObservableProperty]
    private double _widthValue;

    [ObservableProperty]
    private double _heightValue;

    [ObservableProperty]
    private int _opacityPercent;

    [ObservableProperty]
    private double _xValue;

    [ObservableProperty]
    private double _yValue;

    [ObservableProperty]
    private string _labelText;

    [ObservableProperty]
    private bool _visible;

    [ObservableProperty]
    private int _zPosValue;

    [ObservableProperty]
    private Brush _bgSwatchBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _fgSwatchBrush = Brushes.White;

    [ObservableProperty]
    private string _borderStatusText = "Borde original";

    [ObservableProperty]
    private string _borderColorText = "235 226 202 255";

    [ObservableProperty]
    private int _borderThickness = 2;

    [ObservableProperty]
    private bool _borderRounded;

    [ObservableProperty]
    private string _borderImagePath = string.Empty;

    [ObservableProperty]
    private Brush _borderSwatchBrush = Brushes.Wheat;

    [ObservableProperty]
    private string _elementImagePath;

    [ObservableProperty]
    private int _imageFitModeIndex;

    public IReadOnlyList<string> AvailableImageFitModes { get; } =
    [
        "Llenar contenedor (Estirar)",
        "Ajustar manteniendo proporción (Centrado)",
        "Tamaño original (Sin estirar)"
    ];

    [ObservableProperty]
    private string _actionCommand = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefaultPreviewState))]
    [NotifyPropertyChangedFor(nameof(IsArmedPreviewState))]
    [NotifyPropertyChangedFor(nameof(IsDepressedPreviewState))]
    private HudButtonPreviewState _activePreviewState = HudButtonPreviewState.Default;

    [ObservableProperty]
    private string _defaultBgColorText = string.Empty;

    [ObservableProperty]
    private string _armedBgColorText = string.Empty;

    [ObservableProperty]
    private string _depressedBgColorText = string.Empty;

    [ObservableProperty]
    private string _defaultFgColorText = string.Empty;

    [ObservableProperty]
    private string _armedFgColorText = string.Empty;

    [ObservableProperty]
    private string _depressedFgColorText = string.Empty;

    [ObservableProperty]
    private string _imageDrawColorText = string.Empty;

    [ObservableProperty]
    private string _imageArmedColorText = string.Empty;

    [ObservableProperty]
    private string _borderNameText = string.Empty;

    [ObservableProperty]
    private string _borderDefaultText = string.Empty;

    [ObservableProperty]
    private string _borderArmedText = string.Empty;

    [ObservableProperty]
    private string _paintBackgroundTypeText = string.Empty;

    [ObservableProperty]
    private Brush _defaultBgSwatchBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _armedBgSwatchBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _depressedBgSwatchBrush = Brushes.Transparent;

    [ObservableProperty]
    private Brush _defaultFgSwatchBrush = Brushes.White;

    [ObservableProperty]
    private Brush _armedFgSwatchBrush = Brushes.White;

    [ObservableProperty]
    private Brush _depressedFgSwatchBrush = Brushes.White;

    [ObservableProperty]
    private Brush _imageDrawSwatchBrush = Brushes.White;

    [ObservableProperty]
    private Brush _imageArmedSwatchBrush = Brushes.White;

    [ObservableProperty]
    private HudCanvasItemViewModel? _hoveredChildElement;

    [ObservableProperty]
    private bool _hasDetailHoverOverlay;

    [ObservableProperty]
    private double _detailHoverX;

    [ObservableProperty]
    private double _detailHoverY;

    [ObservableProperty]
    private double _detailHoverWidth;

    [ObservableProperty]
    private double _detailHoverHeight;

    [ObservableProperty]
    private string _detailHoverLabel = string.Empty;

    [ObservableProperty]
    private double _detailHoverLabelX;

    [ObservableProperty]
    private double _detailHoverLabelY;

    private bool _hasPendingCustomBorder;
    private bool _borderRemovedByUser;
    private bool _borderStateModifiedByUser;
    private bool _opacityModifiedByUser;
    private bool _imageModifiedByUser;
    private bool _scaleImageModifiedByUser;
    private bool _buttonStatesModifiedByUser;
    private HudVisualElement? _previewSubImageModel;
    private bool _isInitializing;

    public ElementDetailViewModel(
        HudCanvasItemViewModel sourceItem,
        IReadOnlyList<HudCanvasItemViewModel> screenItems,
        StudioProject project,
        IHudScreenService hudScreenService,
        IFilePickerService filePickerService,
        VguiLayoutResolver layoutResolver,
        ClientSchemeService schemeService,
        VdfDocument? schemeDocument,
        IReadOnlyList<string> availableFonts,
        IDialogService dialogService,
        Tf2FontRegistryService? fontRegistry = null,
        Tf2TextureCacheService? textureCache = null,
        Tf2LocalizationService? localizationService = null,
        IReadOnlyList<HudCanvasItemViewModel>? navigableChildren = null,
        Func<HudCanvasItemViewModel, IReadOnlyList<HudCanvasItemViewModel>>? childrenResolver = null)
    {
        _sourceItem = sourceItem;
        _screenItems = screenItems;
        _project = project;
        _hudScreenService = hudScreenService;
        _filePickerService = filePickerService;
        _schemeService = schemeService;
        _layoutResolver = layoutResolver;
        _schemeDocument = schemeDocument;
        _fontRegistry = fontRegistry;
        _textureCache = textureCache;
        _localizationService = localizationService;
        _dialogService = dialogService;
        _childrenResolver = childrenResolver;
        _fallbackFontPresets = availableFonts
            .Where(f => !string.Equals(f, ClientSchemeService.CustomFontOptionLabel, StringComparison.OrdinalIgnoreCase))
            .ToList();

        _bgColorText = string.Empty;
        _fgColorText = string.Empty;
        _font = string.Empty;
        _labelText = string.Empty;
        _elementImagePath = string.Empty;

        FontSelector = new CustomFontSelectorState(
            FontPickerTargetMode.SchemeStyleKey,
            _schemeService,
            () => _schemeDocument,
            () => Font,
            committedStyle =>
            {
                if (!string.Equals(Font, committedStyle, StringComparison.Ordinal))
                {
                    Font = committedStyle;
                }
            },
            schemeModified =>
            {
                if (schemeModified)
                {
                    ClientSchemeModified = true;
                    if (_schemeDocument is not null && PreviewItem is not null)
                    {
                        EnsureMedicLabelBoundsFitFont();
                        PreviewItem.UpdateScheme(_schemeDocument);
                    }
                }
            });

        _navigationSession = new HudDetailNavigationSession<HudCanvasItemViewModel, DetailElementDraft>(
            sourceItem,
            ResolveChildrenForItem,
            item => item.FriendlyName,
            item =>
            {
                var baseline = item.CaptureSnapshot();
                return new DetailElementDraft
                {
                    BaselineSnapshot = baseline,
                    CurrentSnapshot = baseline,
                    InitialBgColorRaw = item.Model.BgColorRaw ?? item.Model.FillColorRaw
                };
            },
            navigableChildren);

        LoadItemIntoEditor(sourceItem);
    }

    public event Action<bool>? CloseRequested;

    public HudCanvasItemViewModel CurrentItem => _sourceItem;
    public HudCanvasItemViewModel PreviewItem { get; private set; } = null!;
    public CustomFontSelectorState FontSelector { get; }
    public ObservableCollection<string> AvailableFonts => FontSelector.PrimaryOptions;
    public ObservableCollection<string> AvailableBorders { get; } = [];
    public bool CustomFontsModified { get; private set; }
    public IReadOnlyList<Tf2MenuActionOption> AvailableMenuActions => Tf2MenuActionCatalog.All;
    public bool IsActionButton =>
        _sourceItem.Model.Kind == HudElementKind.ActionButton ||
        (_sourceItem.Model.ControlName.Contains("Button", StringComparison.OrdinalIgnoreCase) &&
         !_sourceItem.Model.IsPositionLocked &&
         !string.Equals(_sourceItem.Model.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase) &&
         !string.IsNullOrWhiteSpace(_sourceItem.Model.CommandRaw));
    public HudControlCapabilities Capabilities { get; private set; } = null!;
    public string ControlCategoryDisplayName => Capabilities.CategoryDisplayName;
    public bool SupportsText => Capabilities.SupportsText;
    public bool SupportsFont => Capabilities.SupportsFont;
    public bool SupportsImage => Capabilities.SupportsImage;
    public bool SupportsButtonStates => Capabilities.SupportsButtonStates;
    public bool SupportsButtonImageColors => Capabilities.SupportsButtonImageColors;
    public bool SupportsBackgroundColor => Capabilities.SupportsBackgroundColor;
    public bool SupportsForegroundColor => Capabilities.SupportsForegroundColor;
    public bool SupportsBorder => Capabilities.SupportsBorder;
    public bool SupportsPaintBackgroundType => Capabilities.SupportsPaintBackgroundType;
    public bool CanMaterializeSubImage => _sourceItem.Model.CanMaterializeSubImage;
    public bool IsDefaultPreviewState => ActivePreviewState == HudButtonPreviewState.Default;
    public bool IsArmedPreviewState => ActivePreviewState == HudButtonPreviewState.Armed;
    public bool IsDepressedPreviewState => ActivePreviewState == HudButtonPreviewState.Depressed;
    public ObservableCollection<HudCanvasItemViewModel> NavigableChildItems { get; } = [];
    public bool HasNavigableChildren => NavigableChildItems.Count > 0;
    public ObservableCollection<DetailSiblingNavigationItem> SiblingNavigationItems { get; } = [];
    public bool HasSiblingNavigationItems => SiblingNavigationItems.Count > 1;
    public bool CanNavigateBack => _navigationSession.CanNavigateBack;
    public string BreadcrumbText => _navigationSession.BreadcrumbText;
    public string ParentContainerLabel => _navigationSession.ParentLabel;
    public HudCanvasItemViewModel? RequestedChildToSelect { get; private set; }
    public bool RequestedMaterializeSubImage { get; private set; }
    public ObservableCollection<ElementLayerEntryViewModel> Layers { get; } = [];
    public ObservableCollection<ContainerChildPreviewItem> ContainerChildItems { get; } = [];
    public string ElementTitle => _sourceItem.FriendlyName;
    public string TechnicalId => _sourceItem.TechnicalId;
    public string ControlTypeName => _sourceItem.Model.ControlName;
    public bool ClientSchemeModified { get; private set; }
    public bool HasContainerChildren => ContainerChildItems.Count > 0;

    public ElementMockPreviewKind MockPreviewKind { get; private set; }
    public bool HasMockPreview => MockPreviewKind != ElementMockPreviewKind.None;
    public bool HasRealVisualContent =>
        HasContainerChildren ||
        PreviewItem.HasResolvedImage ||
        PreviewItem.HasResolvedBorderImage ||
        PreviewItem.PreviewSubElements.Any(s => s.HasImage || s.HasBorderImage || s.HasText);
    public bool HasRichResSubControls =>
        HasContainerChildren ||
        PreviewItem.PreviewSubElements.Count(s => s.HasImage || s.HasBorderImage || s.HasText) >= 2;
    public bool ShouldShowMockOverlay => HasMockPreview && !HasRichResSubControls;
    public bool ShouldShowMockFallback => ShouldShowMockOverlay;
    public bool HasBackgroundTextureBehindMock =>
        PreviewItem.HasResolvedImage || PreviewItem.HasResolvedBorderImage;
    public bool IsPositionLocked => _sourceItem.Model.IsPositionLocked;
    public string PositionLockedNoticeText => MatchmakingTopBarSync.GetLockedNotice(_sourceItem.Model);
    public string PositionSyncNoticeText => MatchmakingTopBarSync.GetSyncNotice(_sourceItem.Model);
    public bool HasPositionSyncNotice => !string.IsNullOrEmpty(PositionSyncNoticeText);
    public bool CanMoveOrResize => !_sourceItem.Model.IsRootScreenLocked && !_sourceItem.Model.IsPositionLocked;
    public double MockOverlayOpacity => HasBackgroundTextureBehindMock ? 0.90 : 1.0;
    public Brush MockCardOverlayBrush => HasBackgroundTextureBehindMock
        ? CreateTranslucentOverlayBrush(32, 29, 27, 175)
        : CreateTranslucentOverlayBrush(43, 39, 37, 235);
    public bool ShowElementControlFallbackLabel => PreviewItem.ShowGenericControlFallbackLabel && !ShouldShowMockOverlay;
    public bool IsFriendsContainerMock => MockPreviewKind == ElementMockPreviewKind.FriendsContainer;
    public bool IsBackpackMock => MockPreviewKind == ElementMockPreviewKind.Backpack;
    public bool IsStoreMock => MockPreviewKind == ElementMockPreviewKind.Store;
    public bool IsHealthMock => MockPreviewKind == ElementMockPreviewKind.Health;
    public bool IsAmmoMock => MockPreviewKind == ElementMockPreviewKind.Ammo;
    public bool IsScoreboardMock => MockPreviewKind == ElementMockPreviewKind.Scoreboard;
    public bool IsMenuCardMock => MockPreviewKind == ElementMockPreviewKind.MenuCard;

    public string HealthMockValue =>
        string.IsNullOrWhiteSpace(LabelText) || LabelText.StartsWith('%') ? "125" : PreviewItem.DisplayLabel;

    public string AmmoMockPrimaryValue =>
        string.IsNullOrWhiteSpace(LabelText) || LabelText.StartsWith('%') ? "6" : PreviewItem.DisplayLabel;

    public string MenuCardMockTitle =>
        string.IsNullOrWhiteSpace(LabelText) ? ElementTitle : PreviewItem.DisplayLabel;

    public double PreviewCanvasWidth => Math.Max(24, WidthValue);
    public double PreviewCanvasHeight => Math.Max(20, HeightValue);

    public bool HasParentContainer => !string.IsNullOrWhiteSpace(_sourceItem.Model.ParentContainerId);
    public string PositionXLabel => HasParentContainer ? "Posición (X local / Y local) y Capa" : "Posición (X / Y) y Capa (zpos)";

    private double ToDetailX(double canvasX) =>
        _sourceItem.HasParentContainer ? Math.Round(canvasX - _sourceItem.Model.ParentOffsetX, 1) : canvasX;

    private double ToDetailY(double canvasY) =>
        _sourceItem.HasParentContainer ? Math.Round(canvasY - _sourceItem.Model.ParentOffsetY, 1) : canvasY;

    private double FromDetailX(double detailX) =>
        _sourceItem.HasParentContainer ? Math.Round(_sourceItem.Model.ParentOffsetX + detailX, 1) : detailX;

    private double FromDetailY(double detailY) =>
        _sourceItem.HasParentContainer ? Math.Round(_sourceItem.Model.ParentOffsetY + detailY, 1) : detailY;

    public HudElementSnapshot BuildUpdatedSnapshot(HudElementSnapshot baseline)
    {
        var alpha = (int)Math.Round(Math.Clamp(OpacityPercent, 0, 100) * 255.0 / 100.0);
        var globalX = FromDetailX(XValue);
        var globalY = FromDetailY(YValue);
        var boundsEdited = CanMoveOrResize &&
            (Math.Abs(globalX - baseline.CanvasX) > 0.05 ||
             Math.Abs(globalY - baseline.CanvasY) > 0.05 ||
             Math.Abs(WidthValue - baseline.CanvasWidth) > 0.05 ||
             Math.Abs(HeightValue - baseline.CanvasHeight) > 0.05);

        var clamped = boundsEdited
            ? VguiLayoutResolver.ClampBoundsToCanvas(globalX, globalY, WidthValue, HeightValue, minSize: 10.0)
            : new ResolvedRect(baseline.CanvasX, baseline.CanvasY, baseline.CanvasWidth, baseline.CanvasHeight);
        var cleanW = clamped.Width;
        var cleanH = clamped.Height;
        var nextX = clamped.X;
        var nextY = clamped.Y;

        var cleanBg = string.IsNullOrWhiteSpace(BgColorText) ? null : BgColorText.Trim();
        var cleanFg = string.IsNullOrWhiteSpace(FgColorText) ? null : FgColorText.Trim();
        var bgEdited = baseline.BgColorModifiedByUser ||
                       !string.Equals(cleanBg ?? string.Empty, _initialBgColorRaw ?? string.Empty, StringComparison.Ordinal);

        var localX = nextX - _sourceItem.Model.ParentOffsetX;
        var localY = nextY - _sourceItem.Model.ParentOffsetY;
        var containerW = _sourceItem.Model.ParentContainerWidth ?? VguiLayoutResolver.DefaultCanvasWidth;
        var containerH = _sourceItem.Model.ParentContainerHeight ?? VguiLayoutResolver.DefaultCanvasHeight;

        var allowRelative = HudAnchorCalculator.CanChildUseRelativeAnchors(
            _sourceItem.Model,
            VguiLayoutResolver.DefaultCanvasWidth,
            VguiLayoutResolver.DefaultCanvasHeight);

        return baseline with
        {
            CanvasX = Math.Round(nextX, 1),
            CanvasY = Math.Round(nextY, 1),
            CanvasWidth = Math.Round(cleanW, 1),
            CanvasHeight = Math.Round(cleanH, 1),
            XPosRaw = boundsEdited
                ? _layoutResolver.ToVguiCoordinate(localX, containerW, cleanW, baseline.XPosRaw, autoAnchorByZone: false, isHorizontal: true, allowRelativeTokens: allowRelative)
                : baseline.XPosRaw,
            YPosRaw = boundsEdited
                ? _layoutResolver.ToVguiCoordinate(localY, containerH, cleanH, baseline.YPosRaw, autoAnchorByZone: false, isHorizontal: false, allowRelativeTokens: allowRelative)
                : baseline.YPosRaw,
            WideRaw = boundsEdited
                ? _layoutResolver.ToVguiSize(cleanW, containerW, allowRelative ? baseline.WideRaw : null)
                : baseline.WideRaw,
            TallRaw = boundsEdited
                ? _layoutResolver.ToVguiSize(cleanH, containerH, allowRelative ? baseline.TallRaw : null)
                : baseline.TallRaw,
            BoundsModifiedByUser = baseline.BoundsModifiedByUser || boundsEdited,
            Visible = Visible,
            IsHiddenByUser = !Visible && !_sourceItem.Model.IsHudLayoutContainer && (baseline.Visible || baseline.IsHiddenByUser),
            Alpha = alpha,
            ZPos = ZPosValue,
            BgColorRaw = cleanBg,
            BgColorModifiedByUser = bgEdited,
            FillColorRaw = _sourceItem.Kind is HudElementKind.Rectangle or HudElementKind.Circle || baseline.FillColorRaw is not null
                ? cleanBg
                : baseline.FillColorRaw,
            FgColorRaw = cleanFg,
            Font = string.IsNullOrWhiteSpace(Font) ? null : Font.Trim(),
            LabelText = string.IsNullOrEmpty(LabelText) && _sourceItem.Model.LabelText is null
                ? null
                : LabelText,
            CommandRaw = string.IsNullOrWhiteSpace(ActionCommand)
                ? baseline.CommandRaw
                : ActionCommand.Trim(),
            Image = string.IsNullOrWhiteSpace(ElementImagePath) ? null : ElementImagePath.Trim(),
            ImageModifiedByUser = baseline.ImageModifiedByUser || _imageModifiedByUser,
            ScaleImage = PreviewItem.Model.ScaleImage,
            ScaleImageModifiedByUser = baseline.ScaleImageModifiedByUser || _scaleImageModifiedByUser,
            BorderModifiedByUser = baseline.BorderModifiedByUser || _borderRemovedByUser || _hasPendingCustomBorder || _borderStateModifiedByUser,
            OpacityModifiedByUser = baseline.OpacityModifiedByUser || _opacityModifiedByUser,
            BorderName = PreviewItem.Model.BorderName,
            BorderDefaultName = Capabilities.SupportsButtonStates
                ? (string.IsNullOrWhiteSpace(BorderDefaultText) ? null : BorderDefaultText.Trim())
                : PreviewItem.Model.BorderDefaultName,
            BorderArmedName = Capabilities.SupportsButtonStates
                ? (string.IsNullOrWhiteSpace(BorderArmedText) ? null : BorderArmedText.Trim())
                : PreviewItem.Model.BorderArmedName,
            PaintBorder = PreviewItem.Model.PaintBorder,
            CustomBorderColorRaw = PreviewItem.Model.CustomBorderColorRaw,
            CustomBorderThickness = PreviewItem.Model.CustomBorderThickness,
            CustomBorderRounded = PreviewItem.Model.CustomBorderRounded,
            CustomBorderImage = PreviewItem.Model.CustomBorderImage,
            DefaultBgColorRaw = string.IsNullOrWhiteSpace(DefaultBgColorText) ? null : DefaultBgColorText.Trim(),
            ArmedBgColorRaw = string.IsNullOrWhiteSpace(ArmedBgColorText) ? null : ArmedBgColorText.Trim(),
            DepressedBgColorRaw = string.IsNullOrWhiteSpace(DepressedBgColorText) ? null : DepressedBgColorText.Trim(),
            DefaultFgColorRaw = string.IsNullOrWhiteSpace(DefaultFgColorText) ? null : DefaultFgColorText.Trim(),
            ArmedFgColorRaw = string.IsNullOrWhiteSpace(ArmedFgColorText) ? null : ArmedFgColorText.Trim(),
            DepressedFgColorRaw = string.IsNullOrWhiteSpace(DepressedFgColorText) ? null : DepressedFgColorText.Trim(),
            ImageDrawColorRaw = string.IsNullOrWhiteSpace(ImageDrawColorText) ? null : ImageDrawColorText.Trim(),
            ImageArmedColorRaw = string.IsNullOrWhiteSpace(ImageArmedColorText) ? null : ImageArmedColorText.Trim(),
            PaintBackgroundTypeRaw = string.IsNullOrWhiteSpace(PaintBackgroundTypeText) ? null : PaintBackgroundTypeText.Trim(),
            PaintBackground = PreviewItem.Model.PaintBackground,
            ButtonStatesModifiedByUser = baseline.ButtonStatesModifiedByUser || _buttonStatesModifiedByUser,
            VisibleModifiedByUser = baseline.VisibleModifiedByUser || (Visible != baseline.Visible),
            SpecialTextOrFontModifiedByUser = baseline.SpecialTextOrFontModifiedByUser ||
                !string.Equals(cleanFg ?? string.Empty, baseline.FgColorRaw ?? string.Empty, StringComparison.Ordinal) ||
                !string.Equals(string.IsNullOrWhiteSpace(Font) ? string.Empty : Font.Trim(), baseline.Font ?? string.Empty, StringComparison.Ordinal) ||
                !string.Equals(LabelText ?? string.Empty, baseline.LabelText ?? string.Empty, StringComparison.Ordinal)
        };
    }

    public void CommitClientSchemeChangesIfAny()
    {
        StashCurrentItemDraft();
        if (_schemeDocument is null)
        {
            return;
        }

        foreach (var draft in _navigationSession.DraftsByItem.Values)
        {
            if (!draft.HasPendingCustomBorder || string.IsNullOrWhiteSpace(draft.PendingCustomBorderName))
            {
                continue;
            }

            _schemeService.ApplyCustomBorder(
                _schemeDocument,
                draft.PendingCustomBorderName,
                draft.BorderColorText,
                draft.BorderThickness,
                draft.BorderRounded,
                string.IsNullOrWhiteSpace(draft.BorderImagePath) ? null : draft.BorderImagePath);
            ClientSchemeModified = true;
        }
    }

    public IReadOnlyList<DetailPendingElementChange> BuildPendingElementChanges()
    {
        StashCurrentItemDraft();

        var changes = new List<DetailPendingElementChange>();
        foreach (var (target, draft) in _navigationSession.DraftsByItem)
        {
            if (!Equals(draft.CurrentSnapshot, draft.BaselineSnapshot))
            {
                changes.Add(new DetailPendingElementChange(target, draft.BaselineSnapshot, draft.CurrentSnapshot));
            }
        }

        return changes;
    }

    partial void OnBgColorTextChanged(string value)
    {
        if (_isInitializing) return;
        PreviewItem.BgColorText = value;
        PreviewItem.RefreshVisualBrushesAndFont();
        RefreshSwatches();
    }

    partial void OnFgColorTextChanged(string value)
    {
        if (_isInitializing) return;
        PreviewItem.FgColorText = value;
        PreviewItem.Model.FgColorRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (HudScreenParser.IsSpecialPreviewControl(PreviewItem.Model))
        {
            HudScreenParser.PopulateSpecialPreviewSubElements(PreviewItem.Model);
            PreviewItem.RefreshPreviewSubElements();
        }

        PreviewItem.RefreshVisualBrushesAndFont();
        RefreshSwatches();
    }

    partial void OnFontChanged(string value)
    {
        if (_isInitializing) return;
        PreviewItem.Font = value;
        PreviewItem.Model.Font = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (HudScreenParser.IsSpecialPreviewControl(PreviewItem.Model))
        {
            HudScreenParser.PopulateSpecialPreviewSubElements(PreviewItem.Model);
            PreviewItem.RefreshPreviewSubElements();
        }

        EnsureMedicLabelBoundsFitFont();
        PreviewItem.RefreshVisualBrushesAndFont();
    }

    private void EnsureMedicLabelBoundsFitFont()
    {
        if (!HudScreenParser.IsMedicChargeLabel(PreviewItem.Model))
        {
            return;
        }

        var fontMeta = _schemeService.ResolveFontMetadata(_schemeDocument, Font);
        if (HudScreenParser.EnsureMedicLabelFitsFontHeight(PreviewItem.Model, fontMeta.ApproximatePixelSize, _layoutResolver))
        {
            var wasInit = _isInitializing;
            _isInitializing = true;
            WidthValue = PreviewItem.Model.CanvasWidth;
            HeightValue = PreviewItem.Model.CanvasHeight;
            _isInitializing = wasInit;
            PreviewItem.SyncFromModel();
            NotifyPreviewOverlayChanged();
        }
    }

    partial void OnActionCommandChanged(string value)
    {
        if (_isInitializing) return;
        PreviewItem.Model.CommandRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    partial void OnWidthValueChanged(double value)
    {
        if (_isInitializing) return;
        var prevW = PreviewItem.CanvasWidth;
        var prevH = PreviewItem.CanvasHeight;
        var nextW = Math.Max(10.0, value);
        if (PreviewItem.Model.IsNestedChild && HudChildBoundaryClamp.TryGetParentBounds(PreviewItem.Model, out _))
        {
            var clamped = HudChildBoundaryClamp.ClampCanvasResize(
                PreviewItem.Model,
                PreviewItem.CanvasX,
                PreviewItem.CanvasY,
                nextW,
                PreviewItem.CanvasHeight,
                854.0,
                480.0);
            nextW = clamped.Width;
            if (Math.Abs(nextW - value) > 0.05)
            {
                var wasInit = _isInitializing;
                _isInitializing = true;
                WidthValue = nextW;
                _isInitializing = wasInit;
            }
        }

        PreviewItem.CanvasWidth = nextW;
        PreviewItem.Model.CanvasWidth = nextW;
        if (_previewSubImageModel is not null &&
            HudImageFitCalculator.IsImageCapableButton(PreviewItem.Model))
        {
            HudImageFitCalculator.SyncSubImageWithParentButtonResize(
                PreviewItem.Model,
                prevW,
                prevH,
                _project.RootDirectory,
                raw => _textureCache?.TryGetTextureDimensions(_project.RootDirectory, raw));
            StashSubImagePreviewDraft();
            PreviewItem.SyncFromModel();
        }
        else
        {
            PreviewItem.RefreshBorderPreview();
        }

        OnPropertyChanged(nameof(PreviewCanvasWidth));
    }

    partial void OnHeightValueChanged(double value)
    {
        if (_isInitializing) return;
        var prevW = PreviewItem.CanvasWidth;
        var prevH = PreviewItem.CanvasHeight;
        var nextH = Math.Max(10.0, value);
        if (PreviewItem.Model.IsNestedChild && HudChildBoundaryClamp.TryGetParentBounds(PreviewItem.Model, out _))
        {
            var clamped = HudChildBoundaryClamp.ClampCanvasResize(
                PreviewItem.Model,
                PreviewItem.CanvasX,
                PreviewItem.CanvasY,
                PreviewItem.CanvasWidth,
                nextH,
                854.0,
                480.0);
            nextH = clamped.Height;
            if (Math.Abs(nextH - value) > 0.05)
            {
                var wasInit = _isInitializing;
                _isInitializing = true;
                HeightValue = nextH;
                _isInitializing = wasInit;
            }
        }

        PreviewItem.CanvasHeight = nextH;
        PreviewItem.Model.CanvasHeight = nextH;
        if (_previewSubImageModel is not null &&
            HudImageFitCalculator.IsImageCapableButton(PreviewItem.Model))
        {
            HudImageFitCalculator.SyncSubImageWithParentButtonResize(
                PreviewItem.Model,
                prevW,
                prevH,
                _project.RootDirectory,
                raw => _textureCache?.TryGetTextureDimensions(_project.RootDirectory, raw));
            StashSubImagePreviewDraft();
            PreviewItem.SyncFromModel();
        }
        else
        {
            PreviewItem.RefreshBorderPreview();
        }

        OnPropertyChanged(nameof(PreviewCanvasHeight));
    }

    partial void OnElementImagePathChanged(string value)
    {
        if (_isInitializing) return;
        _imageModifiedByUser = true;
        var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (!string.IsNullOrWhiteSpace(trimmed) &&
            string.Equals(PreviewItem.Model.Id, "Background", StringComparison.OrdinalIgnoreCase))
        {
            Visible = true;
            PreviewItem.Visible = true;
            PreviewItem.Model.Visible = true;
            PreviewItem.Model.Enabled = true;
            PreviewItem.Model.IsHiddenByUser = false;
            PreviewItem.Model.VisibleModifiedByUser = true;
            if (PreviewItem.Model.Alpha == 0)
            {
                PreviewItem.Model.Alpha = 255;
            }
        }

        if (!string.IsNullOrWhiteSpace(trimmed) &&
            _previewSubImageModel is null &&
            !string.Equals(PreviewItem.Model.Id, "SubImage", StringComparison.OrdinalIgnoreCase) &&
            HudImageFitCalculator.IsImageCapableButton(PreviewItem.Model))
        {
            _previewSubImageModel = new HudVisualElement
            {
                Id = "SubImage",
                ControlName = "ImagePanel",
                FieldName = "SubImage",
                FriendlyName = HudControlDisplayNames.GetFriendlyName("SubImage", "SubImage", "ImagePanel"),
                Kind = HudElementKind.Image,
                XPosRaw = "0",
                YPosRaw = "0",
                WideRaw = Math.Max(1, (int)Math.Round(PreviewItem.CanvasWidth)).ToString(CultureInfo.InvariantCulture),
                TallRaw = Math.Max(1, (int)Math.Round(PreviewItem.CanvasHeight)).ToString(CultureInfo.InvariantCulture),
                CanvasX = PreviewItem.CanvasX,
                CanvasY = PreviewItem.CanvasY,
                CanvasWidth = PreviewItem.CanvasWidth,
                CanvasHeight = PreviewItem.CanvasHeight,
                ParentOffsetX = PreviewItem.CanvasX,
                ParentOffsetY = PreviewItem.CanvasY,
                ParentContainerWidth = PreviewItem.CanvasWidth,
                ParentContainerHeight = PreviewItem.CanvasHeight,
                Visible = true,
                Enabled = true,
                ScaleImage = true,
                ScaleImageModifiedByUser = true,
                IsMaterializedByEditor = true
            };
            PreviewItem.Model.NestedChildren.Add(_previewSubImageModel);
        }

        var targetModel = _previewSubImageModel ?? PreviewItem.Model;
        var parentButton = _previewSubImageModel is not null
            ? PreviewItem.Model
            : GetParentButtonModelForSubImage();

        targetModel.Image = trimmed;
        targetModel.ImageModifiedByUser = true;
        PreviewItem.Image = trimmed ?? string.Empty;
        PreviewItem.Model.Image = trimmed;
        PreviewItem.Model.ImageModifiedByUser = true;

        if (!string.IsNullOrWhiteSpace(trimmed))
        {
            var mode = (HudImageFitMode)Math.Clamp(ImageFitModeIndex, 0, 2);
            if (mode == HudImageFitMode.OriginalUnscaled)
            {
                mode = HudImageFitMode.FillContainer;
                var wasInit = _isInitializing;
                _isInitializing = true;
                ImageFitModeIndex = (int)mode;
                _isInitializing = wasInit;
            }

            ApplyFitModeToDetailTarget(targetModel, parentButton, mode, trimmed);
        }

        if (_previewSubImageModel is not null)
        {
            StashSubImagePreviewDraft();
        }

        PreviewItem.SyncFromModel();
        NotifyPreviewOverlayChanged();
    }

    partial void OnImageFitModeIndexChanged(int value)
    {
        if (_isInitializing) return;
        var mode = (HudImageFitMode)Math.Clamp(value, 0, 2);
        var targetModel = _previewSubImageModel ?? PreviewItem.Model;
        var parentButton = _previewSubImageModel is not null
            ? PreviewItem.Model
            : GetParentButtonModelForSubImage();

        ApplyFitModeToDetailTarget(targetModel, parentButton, mode, targetModel.Image ?? parentButton?.Image);

        if (_previewSubImageModel is not null)
        {
            StashSubImagePreviewDraft();
        }
        else if (parentButton is null)
        {
            var wasInit = _isInitializing;
            _isInitializing = true;
            XValue = ToDetailX(PreviewItem.Model.CanvasX);
            YValue = ToDetailY(PreviewItem.Model.CanvasY);
            WidthValue = PreviewItem.Model.CanvasWidth;
            HeightValue = PreviewItem.Model.CanvasHeight;
            _isInitializing = wasInit;
        }
        else
        {
            var wasInit = _isInitializing;
            _isInitializing = true;
            XValue = ToDetailX(targetModel.CanvasX);
            YValue = ToDetailY(targetModel.CanvasY);
            WidthValue = targetModel.CanvasWidth;
            HeightValue = targetModel.CanvasHeight;
            _isInitializing = wasInit;
        }

        PreviewItem.SyncFromModel();
        NotifyPreviewOverlayChanged();
    }

    private void ApplyFitModeToDetailTarget(
        HudVisualElement targetModel,
        HudVisualElement? parentButton,
        HudImageFitMode mode,
        string? rawImageValue)
    {
        _scaleImageModifiedByUser = true;
        var dims = HudImageFitCalculator.TryReadNaturalDimensions(
            _project.RootDirectory,
            rawImageValue,
            raw => _textureCache?.TryGetTextureDimensions(_project.RootDirectory, raw));
        var allowRel = HudAnchorCalculator.CanChildUseRelativeAnchors(
            targetModel,
            _layoutResolver.CanvasWidth,
            _layoutResolver.CanvasHeight);

        HudImageFitCalculator.ApplyImageFit(
            targetModel,
            mode,
            parentButton,
            dims?.Width ?? 0,
            dims?.Height ?? 0,
            _layoutResolver,
            allowRel);
    }

    private HudVisualElement? GetParentButtonModelForSubImage()
    {
        if (!string.Equals(_sourceItem.Model.Id, "SubImage", StringComparison.OrdinalIgnoreCase) ||
            _sourceItem.Model.ParentContainerElement is not { } parentModel)
        {
            return null;
        }

        var parentItem = _navigationSession.DraftsByItem.Keys.FirstOrDefault(i => ReferenceEquals(i.Model, parentModel))
            ?? _screenItems.FirstOrDefault(i => ReferenceEquals(i.Model, parentModel));
        if (parentItem is not null && _navigationSession.TryGetDraft(parentItem, out var parentDraft) && parentDraft is not null)
        {
            return new HudVisualElement
            {
                Id = parentModel.Id,
                ControlName = parentModel.ControlName,
                CanvasX = parentDraft.CurrentSnapshot.CanvasX,
                CanvasY = parentDraft.CurrentSnapshot.CanvasY,
                CanvasWidth = parentDraft.CurrentSnapshot.CanvasWidth,
                CanvasHeight = parentDraft.CurrentSnapshot.CanvasHeight,
                ScaleImage = parentDraft.CurrentSnapshot.ScaleImage,
                ScaleImageModifiedByUser = parentDraft.CurrentSnapshot.ScaleImageModifiedByUser
            };
        }

        return parentModel;
    }

    private void StashSubImagePreviewDraft()
    {
        if (_previewSubImageModel is null)
        {
            return;
        }

        var subChildVm = NavigableChildItems.FirstOrDefault(c =>
            string.Equals(c.Model.Id, "SubImage", StringComparison.OrdinalIgnoreCase));
        if (subChildVm is null)
        {
            return;
        }

        var draft = _navigationSession.EnsureDraft(subChildVm);
        draft.ImageModifiedByUser = draft.ImageModifiedByUser || _previewSubImageModel.ImageModifiedByUser;
        draft.ScaleImageModifiedByUser = draft.ScaleImageModifiedByUser || _previewSubImageModel.ScaleImageModifiedByUser;
        draft.CurrentSnapshot = draft.CurrentSnapshot with
        {
            CanvasX = _previewSubImageModel.CanvasX,
            CanvasY = _previewSubImageModel.CanvasY,
            CanvasWidth = _previewSubImageModel.CanvasWidth,
            CanvasHeight = _previewSubImageModel.CanvasHeight,
            XPosRaw = _previewSubImageModel.XPosRaw,
            YPosRaw = _previewSubImageModel.YPosRaw,
            WideRaw = _previewSubImageModel.WideRaw,
            TallRaw = _previewSubImageModel.TallRaw,
            BoundsModifiedByUser = draft.CurrentSnapshot.BoundsModifiedByUser || _previewSubImageModel.BoundsModifiedByUser,
            Image = _previewSubImageModel.Image,
            ImageModifiedByUser = draft.CurrentSnapshot.ImageModifiedByUser || _previewSubImageModel.ImageModifiedByUser,
            ScaleImage = _previewSubImageModel.ScaleImage,
            ScaleImageModifiedByUser = draft.CurrentSnapshot.ScaleImageModifiedByUser || _previewSubImageModel.ScaleImageModifiedByUser
        };
    }

    [RelayCommand]
    private async Task PickElementImageAsync()
    {
        var selectedFile = _filePickerService.PickMediaFile(isGif: false);
        if (string.IsNullOrWhiteSpace(selectedFile))
        {
            return;
        }

        var importResult = await _hudScreenService.ImportMediaAssetAsync(_project, selectedFile);
        if (importResult.IsFailure)
        {
            await _dialogService.ShowMessageAsync("Error al importar imagen PNG", importResult.ErrorMessage!, isError: true);
            return;
        }

        // VGUI resuelve "image" relativo a materials/vgui/ sin prefijo ni extensión .vtf
        if (!PreviewItem.Model.BgColorModifiedByUser &&
            string.IsNullOrWhiteSpace(BgColorText))
        {
            PreviewItem.Model.PaintBackground = false;
        }

        ElementImagePath = importResult.Value!.VguiImageValue;
    }

    [RelayCommand]
    private void ClearElementImage()
    {
        ElementImagePath = string.Empty;
    }

    partial void OnOpacityPercentChanged(int value)
    {
        if (!_isInitializing)
        {
            _opacityModifiedByUser = true;
            PreviewItem.Model.OpacityModifiedByUser = true;
        }

        PreviewItem.OpacityPercent = value;
        PreviewItem.PreviewOpacity = Math.Clamp(value / 100.0, 0.0, 1.0);
    }

    partial void OnLabelTextChanged(string value)
    {
        if (_isInitializing) return;
        PreviewItem.LabelText = value;
        OnPropertyChanged(nameof(HealthMockValue));
        OnPropertyChanged(nameof(AmmoMockPrimaryValue));
        OnPropertyChanged(nameof(MenuCardMockTitle));
    }

    partial void OnVisibleChanged(bool value)
    {
        if (_isInitializing) return;
        PreviewItem.Visible = value;
    }

    partial void OnActivePreviewStateChanged(HudButtonPreviewState value)
    {
        if (_isInitializing) return;
        PreviewItem.ButtonPreviewState = value;
    }

    [RelayCommand]
    private void SetPreviewState(string? stateName)
    {
        ActivePreviewState = stateName switch
        {
            "Armed" => HudButtonPreviewState.Armed,
            "Depressed" => HudButtonPreviewState.Depressed,
            _ => HudButtonPreviewState.Default
        };
    }

    [RelayCommand]
    private void EditChildElement(HudCanvasItemViewModel? child)
    {
        if (child is not null && _navigationSession.NavigateToChild(child, StashCurrentItemDraft))
        {
            LoadItemIntoEditor(_navigationSession.CurrentItem);
        }
    }

    [RelayCommand(CanExecute = nameof(CanNavigateBack))]
    private void NavigateBack()
    {
        if (_navigationSession.NavigateBack(StashCurrentItemDraft))
        {
            LoadItemIntoEditor(_navigationSession.CurrentItem);
        }
    }

    [RelayCommand]
    private void SelectSiblingElement(HudCanvasItemViewModel? sibling)
    {
        if (sibling is not null && _navigationSession.NavigateToSibling(sibling, StashCurrentItemDraft))
        {
            LoadItemIntoEditor(_navigationSession.CurrentItem);
        }
    }

    [RelayCommand]
    private void MaterializeSubImage()
    {
        RequestedMaterializeSubImage = true;
        CloseRequested?.Invoke(true);
    }

    partial void OnDefaultBgColorTextChanged(string value)
    {
        if (_isInitializing) return;
        _buttonStatesModifiedByUser = true;
        PreviewItem.Model.DefaultBgColorRaw = NullIfWhiteSpace(value);
        PreviewItem.RefreshVisualBrushesAndFont();
        RefreshSwatches();
    }

    partial void OnArmedBgColorTextChanged(string value)
    {
        if (_isInitializing) return;
        _buttonStatesModifiedByUser = true;
        PreviewItem.Model.ArmedBgColorRaw = NullIfWhiteSpace(value);
        PreviewItem.RefreshVisualBrushesAndFont();
        RefreshSwatches();
    }

    partial void OnDepressedBgColorTextChanged(string value)
    {
        if (_isInitializing) return;
        _buttonStatesModifiedByUser = true;
        PreviewItem.Model.DepressedBgColorRaw = NullIfWhiteSpace(value);
        PreviewItem.RefreshVisualBrushesAndFont();
        RefreshSwatches();
    }

    partial void OnDefaultFgColorTextChanged(string value)
    {
        if (_isInitializing) return;
        _buttonStatesModifiedByUser = true;
        PreviewItem.Model.DefaultFgColorRaw = NullIfWhiteSpace(value);
        PreviewItem.RefreshVisualBrushesAndFont();
        RefreshSwatches();
    }

    partial void OnArmedFgColorTextChanged(string value)
    {
        if (_isInitializing) return;
        _buttonStatesModifiedByUser = true;
        PreviewItem.Model.ArmedFgColorRaw = NullIfWhiteSpace(value);
        PreviewItem.RefreshVisualBrushesAndFont();
        RefreshSwatches();
    }

    partial void OnDepressedFgColorTextChanged(string value)
    {
        if (_isInitializing) return;
        _buttonStatesModifiedByUser = true;
        PreviewItem.Model.DepressedFgColorRaw = NullIfWhiteSpace(value);
        PreviewItem.RefreshVisualBrushesAndFont();
        RefreshSwatches();
    }

    partial void OnImageDrawColorTextChanged(string value)
    {
        if (_isInitializing) return;
        _buttonStatesModifiedByUser = true;
        _imageModifiedByUser = true;
        PreviewItem.Model.ImageDrawColorRaw = NullIfWhiteSpace(value);
        PreviewItem.RefreshVisualBrushesAndFont();
        PreviewItem.RefreshPreviewSubElements();
        PreviewItem.SyncFromModel();
        RefreshSwatches();
    }

    partial void OnImageArmedColorTextChanged(string value)
    {
        if (_isInitializing) return;
        _buttonStatesModifiedByUser = true;
        PreviewItem.Model.ImageArmedColorRaw = NullIfWhiteSpace(value);
        PreviewItem.RefreshPreviewSubElements();
        RefreshSwatches();
    }

    partial void OnBorderNameTextChanged(string value)
    {
        if (_isInitializing) return;
        var trimmed = NullIfWhiteSpace(value);
        _hasPendingCustomBorder = false;
        _borderRemovedByUser = string.Equals(trimmed, "NoBorder", StringComparison.OrdinalIgnoreCase);
        _borderStateModifiedByUser = true;
        PreviewItem.Model.BorderModifiedByUser = true;
        PreviewItem.Model.CustomBorderColorRaw = null;
        PreviewItem.Model.CustomBorderImage = null;
        PreviewItem.Model.BorderName = trimmed;
        PreviewItem.Model.PaintBorder = string.IsNullOrEmpty(trimmed)
            ? null
            : !string.Equals(trimmed, "NoBorder", StringComparison.OrdinalIgnoreCase);
        PreviewItem.RefreshBorderPreview();
        PreviewItem.RefreshVisualBrushesAndFont();
        UpdateBorderStatus();
        NotifyPreviewOverlayChanged();
    }

    partial void OnBorderDefaultTextChanged(string value)
    {
        if (_isInitializing) return;
        _buttonStatesModifiedByUser = true;
        _borderStateModifiedByUser = true;
        PreviewItem.Model.BorderDefaultName = NullIfWhiteSpace(value);
        PreviewItem.RefreshBorderPreview();
    }

    partial void OnBorderArmedTextChanged(string value)
    {
        if (_isInitializing) return;
        _buttonStatesModifiedByUser = true;
        _borderStateModifiedByUser = true;
        PreviewItem.Model.BorderArmedName = NullIfWhiteSpace(value);
        PreviewItem.RefreshBorderPreview();
    }

    partial void OnPaintBackgroundTypeTextChanged(string value)
    {
        if (_isInitializing) return;
        _buttonStatesModifiedByUser = true;
        PreviewItem.Model.PaintBackgroundTypeRaw = NullIfWhiteSpace(value);
        PreviewItem.RefreshVisualBrushesAndFont();
    }

    [RelayCommand]
    private async Task PickButtonColorAsync(string? targetKey)
    {
        var currentRaw = targetKey switch
        {
            "DefaultBg" => DefaultBgColorText,
            "ArmedBg" => ArmedBgColorText,
            "DepressedBg" => DepressedBgColorText,
            "DefaultFg" => DefaultFgColorText,
            "ArmedFg" => ArmedFgColorText,
            "DepressedFg" => DepressedFgColorText,
            "ImageDraw" => ImageDrawColorText,
            "ImageArmed" => ImageArmedColorText,
            _ => null
        };

        if (targetKey is null) return;
        var resolved = _schemeService.ResolveColor(_schemeDocument, currentRaw)?.ToRgbaString() ?? currentRaw ?? string.Empty;
        var picked = await _dialogService.ShowColorPickerDialogAsync(resolved);
        if (string.IsNullOrWhiteSpace(picked))
        {
            return;
        }

        switch (targetKey)
        {
            case "DefaultBg": DefaultBgColorText = picked; break;
            case "ArmedBg": ArmedBgColorText = picked; break;
            case "DepressedBg": DepressedBgColorText = picked; break;
            case "DefaultFg": DefaultFgColorText = picked; break;
            case "ArmedFg": ArmedFgColorText = picked; break;
            case "DepressedFg": DepressedFgColorText = picked; break;
            case "ImageDraw": ImageDrawColorText = picked; break;
            case "ImageArmed": ImageArmedColorText = picked; break;
        }
    }

    private static string? NullIfWhiteSpace(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    partial void OnZPosValueChanged(int value)
    {
        if (_isInitializing) return;
        PreviewItem.ZPos = value;
        PreviewItem.Model.ZPos = value;
        RebuildLayers();
    }

    partial void OnBorderColorTextChanged(string value)
    {
        if (_isInitializing) return;
        RefreshSwatches();
    }

    [RelayCommand]
    private void MoveLayerUp()
    {
        var list = Layers.ToList();
        var currentIndex = list.FindIndex(l => l.IsCurrentElement);
        if (currentIndex > 0)
        {
            var above = list[currentIndex - 1];
            ZPosValue = Math.Max(ZPosValue + 1, above.ZPos + 1);
            return;
        }

        ZPosValue++;
    }

    [RelayCommand]
    private void MoveLayerDown()
    {
        var list = Layers.ToList();
        var currentIndex = list.FindIndex(l => l.IsCurrentElement);
        if (currentIndex >= 0 && currentIndex < list.Count - 1)
        {
            var below = list[currentIndex + 1];
            ZPosValue = Math.Min(ZPosValue - 1, below.ZPos - 1);
            return;
        }

        ZPosValue--;
    }

    [RelayCommand]
    private void RemoveOriginalBorder()
    {
        _borderRemovedByUser = true;
        _hasPendingCustomBorder = false;

        PreviewItem.Model.BorderModifiedByUser = true;
        PreviewItem.Model.PaintBorder = false;
        PreviewItem.Model.BorderName = "NoBorder";
        PreviewItem.Model.BorderDefaultName = "NoBorder";
        PreviewItem.Model.BorderArmedName = "NoBorder";
        PreviewItem.Model.CustomBorderColorRaw = null;
        PreviewItem.Model.CustomBorderImage = null;
        SetBorderTextsSilent("NoBorder", "NoBorder", "NoBorder");
        PreviewItem.RefreshBorderPreview();
        PreviewItem.RefreshVisualBrushesAndFont();

        UpdateBorderStatus();
        NotifyPreviewOverlayChanged();
    }

    [RelayCommand]
    private async Task PickBorderColorAsync()
    {
        var resolved = _schemeService.ResolveColor(_schemeDocument, BorderColorText)?.ToRgbaString() ?? BorderColorText;
        var picked = await _dialogService.ShowColorPickerDialogAsync(resolved);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            BorderColorText = picked;
        }
    }

    [RelayCommand]
    private async Task PickBorderImageAsync()
    {
        var selectedFile = _filePickerService.PickMediaFile(isGif: false);
        if (string.IsNullOrWhiteSpace(selectedFile))
        {
            return;
        }

        var importResult = await _hudScreenService.ImportMediaAssetAsync(_project, selectedFile);
        if (importResult.IsFailure)
        {
            await _dialogService.ShowMessageAsync("Error al importar imagen PNG", importResult.ErrorMessage!, isError: true);
            return;
        }

        var schemeRelative = importResult.Value!.VguiImageValue;
        if (schemeRelative.StartsWith("vgui/", StringComparison.OrdinalIgnoreCase))
        {
            schemeRelative = schemeRelative[5..];
        }

        BorderImagePath = schemeRelative;
        ApplyCustomBorder();
    }

    [RelayCommand]
    private void ClearBorderImage()
    {
        BorderImagePath = string.Empty;
        PreviewItem.Model.CustomBorderImage = null;

        if (_hasPendingCustomBorder || (PreviewItem.Model.BorderModifiedByUser && PreviewItem.Model.PaintBorder != false))
        {
            ApplyCustomBorder();
        }
        else
        {
            PreviewItem.RefreshBorderPreview();
            PreviewItem.RefreshVisualBrushesAndFont();
            UpdateBorderStatus();
            NotifyPreviewOverlayChanged();
        }
    }

    [RelayCommand]
    private void ApplyCustomBorder()
    {
        _borderRemovedByUser = false;
        _hasPendingCustomBorder = true;

        var customBorderName = $"TF2StudioBorder_{SanitizeBorderIdentifier(_sourceItem.Model.Id)}";
        PreviewItem.Model.BorderModifiedByUser = true;
        PreviewItem.Model.PaintBorder = true;
        PreviewItem.Model.BorderName = customBorderName;
        PreviewItem.Model.BorderDefaultName = customBorderName;
        PreviewItem.Model.BorderArmedName = customBorderName;
        PreviewItem.Model.CustomBorderColorRaw = string.IsNullOrWhiteSpace(BorderColorText) ? "235 226 202 255" : BorderColorText.Trim();
        PreviewItem.Model.CustomBorderThickness = Math.Clamp(BorderThickness, 1, 8);
        PreviewItem.Model.CustomBorderRounded = BorderRounded;
        PreviewItem.Model.CustomBorderImage = string.IsNullOrWhiteSpace(BorderImagePath) ? null : BorderImagePath.Trim();
        SetBorderTextsSilent(customBorderName, customBorderName, customBorderName);

        PreviewItem.RefreshBorderPreview();
        PreviewItem.RefreshVisualBrushesAndFont();
        UpdateBorderStatus();
        NotifyPreviewOverlayChanged();
    }

    [RelayCommand]
    private async Task PickBgColorAsync()
    {
        var resolved = _schemeService.ResolveColor(_schemeDocument, BgColorText)?.ToRgbaString() ?? BgColorText;
        var picked = await _dialogService.ShowColorPickerDialogAsync(resolved);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            BgColorText = picked;
        }
    }

    [RelayCommand]
    private async Task PickFgColorAsync()
    {
        var resolved = _schemeService.ResolveColor(_schemeDocument, FgColorText)?.ToRgbaString() ?? FgColorText;
        var picked = await _dialogService.ShowColorPickerDialogAsync(resolved);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            FgColorText = picked;
        }
    }

    [RelayCommand]
    private void HoverChildElement(HudCanvasItemViewModel? child) => HoveredChildElement = child;

    [RelayCommand]
    private void ClearHoveredChild(HudCanvasItemViewModel? child)
    {
        if (child is null || ReferenceEquals(HoveredChildElement, child))
        {
            HoveredChildElement = null;
        }
    }

    partial void OnHoveredChildElementChanged(HudCanvasItemViewModel? value)
    {
        if (value is null)
        {
            HasDetailHoverOverlay = false;
            DetailHoverLabel = string.Empty;
            return;
        }

        var parentAbs = HudOverlayGeometry.ResolveAbsoluteBounds(_sourceItem.Model);
        var childAbs = HudOverlayGeometry.ResolveAbsoluteBounds(value.Model);
        var localRect = new HudOverlayRect(
            Math.Round(childAbs.X - parentAbs.X, 1),
            Math.Round(childAbs.Y - parentAbs.Y, 1),
            Math.Max(2.0, childAbs.Width),
            Math.Max(2.0, childAbs.Height));
        var label = HudOverlayGeometry.ResolveCompactLabel(value.Model);
        var (labelX, labelY) = HudOverlayGeometry.ComputeFloatingLabelPosition(
            localRect,
            PreviewCanvasWidth,
            PreviewCanvasHeight,
            label);

        HasDetailHoverOverlay = true;
        DetailHoverX = localRect.X;
        DetailHoverY = localRect.Y;
        DetailHoverWidth = localRect.Width;
        DetailHoverHeight = localRect.Height;
        DetailHoverLabel = label;
        DetailHoverLabelX = labelX;
        DetailHoverLabelY = labelY;
    }

    [RelayCommand]
    private async Task ImportCustomFontAsync()
    {
        var sourcePath = _filePickerService.PickCustomFontFile();
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return;
        }

        var referenceKey = Font;
        Core.Results.Result<ProjectCustomFont> result;
        if (_fontRegistry is not null)
        {
            result = await _fontRegistry.ImportAndRegisterCustomFontAsync(
                _project,
                sourcePath,
                _schemeDocument,
                _hudScreenService,
                prepareSchemeBeforeSave: (imported, doc) =>
                    _schemeService.EnsureCustomSchemeFontStyle(doc, imported.FamilyName, referenceKey));
        }
        else
        {
            var rawImport = _schemeService.ImportCustomFont(_project.RootDirectory, sourcePath, _schemeDocument);
            result = rawImport.IsSuccess && rawImport.Value is not null
                ? Core.Results.Result<ProjectCustomFont>.Success(rawImport.Value.CustomFont)
                : Core.Results.Result<ProjectCustomFont>.Failure(
                    rawImport.ErrorCode ?? "Font.ImportFailed",
                    rawImport.ErrorMessage ?? "No se pudo importar la fuente.");

            if (result.IsSuccess && result.Value is not null && _schemeDocument is not null)
            {
                _schemeService.EnsureCustomSchemeFontStyle(_schemeDocument, result.Value.FamilyName, referenceKey);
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

        CustomFontsModified = true;
        ClientSchemeModified = true;

        var importedFont = result.Value;
        FontSelector.LoadOptions(
            _project.RootDirectory,
            _schemeDocument,
            _fontRegistry is not null ? _fontRegistry.ReadFontFamilyName : null);

        if (_schemeDocument is not null)
        {
            PreviewItem.UpdateScheme(_schemeDocument);
        }

        FontSelector.ApplyCustomFontSelection(importedFont, _schemeDocument);
        PreviewItem.RefreshVisualBrushesAndFont();
    }

    [RelayCommand]
    private void Apply() => CloseRequested?.Invoke(true);

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(false);

    private void InitializeBorderControls()
    {
        if (!string.IsNullOrWhiteSpace(_sourceItem.Model.CustomBorderColorRaw))
        {
            BorderColorText = _sourceItem.Model.CustomBorderColorRaw;
        }
        else
        {
            var resolved = _schemeService.ResolveBorderPreview(
                _schemeDocument,
                _sourceItem.Model.BorderName ?? _sourceItem.Model.BorderDefaultName);
            if (resolved.HasBorder)
            {
                BorderColorText = resolved.BorderColor.ToRgbaString();
                BorderThickness = Math.Clamp(resolved.Thickness, 1, 8);
                BorderRounded = resolved.IsRounded;
            }
        }

        if (_sourceItem.Model.BorderModifiedByUser)
        {
            if (_sourceItem.Model.CustomBorderThickness > 0)
            {
                BorderThickness = Math.Clamp(_sourceItem.Model.CustomBorderThickness, 1, 8);
            }

            BorderRounded = _sourceItem.Model.CustomBorderRounded;
        }

        BorderImagePath = _sourceItem.Model.CustomBorderImage ?? string.Empty;
        UpdateBorderStatus();
    }

    private void PopulateAvailableBorders()
    {
        AvailableBorders.Clear();
        AvailableBorders.Add("NoBorder");
        foreach (var borderName in _schemeService.ListBorderNames(_schemeDocument))
        {
            if (!AvailableBorders.Contains(borderName, StringComparer.OrdinalIgnoreCase))
            {
                AvailableBorders.Add(borderName);
            }
        }

        foreach (var existing in new[]
                 {
                     _sourceItem.Model.BorderName,
                     _sourceItem.Model.BorderDefaultName,
                     _sourceItem.Model.BorderArmedName
                 })
        {
            if (!string.IsNullOrWhiteSpace(existing) &&
                !AvailableBorders.Contains(existing, StringComparer.OrdinalIgnoreCase))
            {
                AvailableBorders.Add(existing.Trim());
            }
        }
    }

    private void SetBorderTextsSilent(string borderName, string borderDefault, string borderArmed)
    {
        var wasInit = _isInitializing;
        _isInitializing = true;
        try
        {
            BorderNameText = borderName;
            if (Capabilities.SupportsButtonStates)
            {
                BorderDefaultText = borderDefault;
                BorderArmedText = borderArmed;
            }
        }
        finally
        {
            _isInitializing = wasInit;
        }
    }

    private void UpdateBorderStatus()
    {
        if (PreviewItem.Model.PaintBorder == false ||
            string.Equals(PreviewItem.Model.BorderName, "NoBorder", StringComparison.OrdinalIgnoreCase))
        {
            BorderStatusText = "Sin borde (NoBorder / paintborder \"0\")";
            return;
        }

        if (!string.IsNullOrWhiteSpace(PreviewItem.Model.CustomBorderImage))
        {
            BorderStatusText = $"Borde PNG (.vtf): {PreviewItem.Model.BorderName}";
            return;
        }

        var active = PreviewItem.Model.BorderName ?? PreviewItem.Model.BorderDefaultName;
        BorderStatusText = string.IsNullOrWhiteSpace(active)
            ? "Sin borde explícito"
            : $"Borde activo: {active}";
    }

    private void RebuildLayers()
    {
        var entries = _screenItems
            .Where(item =>
            {
                var isCurrent = ReferenceEquals(item, _sourceItem);
                return isCurrent || !(!item.Model.Visible && item.ZPos >= 9000);
            })
            .Select(item =>
            {
                var isCurrent = ReferenceEquals(item, _sourceItem);
                return new ElementLayerEntryViewModel
                {
                    Id = item.TechnicalId,
                    FriendlyName = item.FriendlyName,
                    ZPos = isCurrent ? ZPosValue : item.ZPos,
                    IsCurrentElement = isCurrent
                };
            })
            .OrderByDescending(entry => entry.ZPos)
            .ThenBy(entry => entry.FriendlyName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Layers.Clear();
        foreach (var entry in entries)
        {
            Layers.Add(entry);
        }
    }

    private void RefreshSwatches()
    {
        var bg = _schemeService.ResolveColor(_schemeDocument, BgColorText);
        var bgBrush = bg is not null
            ? new SolidColorBrush(Color.FromArgb(bg.Value.A, bg.Value.R, bg.Value.G, bg.Value.B))
            : new SolidColorBrush(Colors.Transparent);
        bgBrush.Freeze();
        BgSwatchBrush = bgBrush;

        var fg = _schemeService.ResolveColor(_schemeDocument, FgColorText) ?? new HudColor(235, 226, 202, 255);
        var fgBrush = new SolidColorBrush(Color.FromArgb(fg.A, fg.R, fg.G, fg.B));
        fgBrush.Freeze();
        FgSwatchBrush = fgBrush;

        var borderCol = _schemeService.ResolveColor(_schemeDocument, BorderColorText) ?? new HudColor(235, 226, 202, 255);
        var borderBrush = new SolidColorBrush(Color.FromArgb(borderCol.A, borderCol.R, borderCol.G, borderCol.B));
        borderBrush.Freeze();
        BorderSwatchBrush = borderBrush;

        DefaultBgSwatchBrush = ResolveSwatchBrush(DefaultBgColorText, Colors.Transparent);
        ArmedBgSwatchBrush = ResolveSwatchBrush(ArmedBgColorText, Colors.Transparent);
        DepressedBgSwatchBrush = ResolveSwatchBrush(DepressedBgColorText, Colors.Transparent);
        DefaultFgSwatchBrush = ResolveSwatchBrush(DefaultFgColorText, Color.FromRgb(235, 226, 202));
        ArmedFgSwatchBrush = ResolveSwatchBrush(ArmedFgColorText, Colors.White);
        DepressedFgSwatchBrush = ResolveSwatchBrush(DepressedFgColorText, Color.FromRgb(235, 226, 202));
        ImageDrawSwatchBrush = ResolveSwatchBrush(ImageDrawColorText, Colors.White);
        ImageArmedSwatchBrush = ResolveSwatchBrush(ImageArmedColorText, Colors.White);
    }

    private Brush ResolveSwatchBrush(string? raw, Color fallback)
    {
        var c = _schemeService.ResolveColor(_schemeDocument, raw);
        var color = c is not null ? Color.FromArgb(c.Value.A, c.Value.R, c.Value.G, c.Value.B) : fallback;
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static string SanitizeBorderIdentifier(string id)
    {
        var chars = id.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_').ToArray();
        return new string(chars);
    }

    private void NotifyPreviewOverlayChanged()
    {
        OnPropertyChanged(nameof(HasContainerChildren));
        OnPropertyChanged(nameof(HasRealVisualContent));
        OnPropertyChanged(nameof(HasRichResSubControls));
        OnPropertyChanged(nameof(ShouldShowMockOverlay));
        OnPropertyChanged(nameof(ShouldShowMockFallback));
        OnPropertyChanged(nameof(HasBackgroundTextureBehindMock));
        OnPropertyChanged(nameof(MockOverlayOpacity));
        OnPropertyChanged(nameof(MockCardOverlayBrush));
        OnPropertyChanged(nameof(ShowElementControlFallbackLabel));
    }

    private void StashCurrentItemDraft()
    {
        if (PreviewItem is null || _sourceItem is null)
        {
            return;
        }

        var draft = _navigationSession.EnsureDraft(_sourceItem);

        draft.CurrentSnapshot = BuildUpdatedSnapshot(draft.BaselineSnapshot);
        draft.HasPendingCustomBorder = _hasPendingCustomBorder;
        draft.BorderRemovedByUser = _borderRemovedByUser;
        draft.BorderStateModifiedByUser = _borderStateModifiedByUser;
        draft.OpacityModifiedByUser = _opacityModifiedByUser;
        draft.ImageModifiedByUser = _imageModifiedByUser;
        draft.ScaleImageModifiedByUser = _scaleImageModifiedByUser;
        draft.ButtonStatesModifiedByUser = _buttonStatesModifiedByUser;
        draft.BorderColorText = BorderColorText;
        draft.BorderThickness = BorderThickness;
        draft.BorderRounded = BorderRounded;
        draft.BorderImagePath = BorderImagePath;
        draft.PendingCustomBorderName = PreviewItem.Model.BorderName;
    }

    private void LoadItemIntoEditor(HudCanvasItemViewModel targetItem)
    {
        _sourceItem = targetItem;
        var draft = _navigationSession.EnsureDraft(targetItem);

        var activeSnapshot = draft.CurrentSnapshot;
        _initialBgColorRaw = draft.InitialBgColorRaw;
        _hasPendingCustomBorder = draft.HasPendingCustomBorder;
        _borderRemovedByUser = draft.BorderRemovedByUser;
        _borderStateModifiedByUser = draft.BorderStateModifiedByUser;
        _opacityModifiedByUser = draft.OpacityModifiedByUser;
        _imageModifiedByUser = draft.ImageModifiedByUser;
        _scaleImageModifiedByUser = draft.ScaleImageModifiedByUser;
        _buttonStatesModifiedByUser = draft.ButtonStatesModifiedByUser;

        var previewModel = new HudVisualElement
        {
            Id = targetItem.Model.Id,
            ControlName = targetItem.Model.ControlName,
            FieldName = targetItem.Model.FieldName,
            FriendlyName = targetItem.FriendlyName,
            Kind = targetItem.Model.Kind,
            XPosRaw = activeSnapshot.XPosRaw,
            YPosRaw = activeSnapshot.YPosRaw,
            WideRaw = activeSnapshot.WideRaw,
            TallRaw = activeSnapshot.TallRaw,
            CanvasX = activeSnapshot.CanvasX,
            CanvasY = activeSnapshot.CanvasY,
            CanvasWidth = activeSnapshot.CanvasWidth,
            CanvasHeight = activeSnapshot.CanvasHeight,
            Visible = activeSnapshot.Visible,
            Enabled = targetItem.Model.Enabled,
            ZPos = activeSnapshot.ZPos,
            FgColorRaw = activeSnapshot.FgColorRaw,
            BgColorRaw = activeSnapshot.BgColorRaw,
            FillColorRaw = activeSnapshot.FillColorRaw,
            DefaultBgColorRaw = activeSnapshot.DefaultBgColorRaw,
            ArmedBgColorRaw = activeSnapshot.ArmedBgColorRaw,
            DepressedBgColorRaw = activeSnapshot.DepressedBgColorRaw,
            DefaultFgColorRaw = activeSnapshot.DefaultFgColorRaw,
            ArmedFgColorRaw = activeSnapshot.ArmedFgColorRaw,
            DepressedFgColorRaw = activeSnapshot.DepressedFgColorRaw,
            Font = activeSnapshot.Font,
            LabelText = activeSnapshot.LabelText,
            CommandRaw = activeSnapshot.CommandRaw,
            TextAlignmentRaw = targetItem.Model.TextAlignmentRaw,
            Image = activeSnapshot.Image,
            ImageModifiedByUser = activeSnapshot.ImageModifiedByUser,
            ImageDrawColorRaw = activeSnapshot.ImageDrawColorRaw,
            ImageArmedColorRaw = activeSnapshot.ImageArmedColorRaw,
            ScaleImage = activeSnapshot.ScaleImage,
            Alpha = activeSnapshot.Alpha,
            BorderName = activeSnapshot.BorderName,
            BorderDefaultName = activeSnapshot.BorderDefaultName,
            BorderArmedName = activeSnapshot.BorderArmedName,
            PaintBorder = activeSnapshot.PaintBorder,
            PaintBackground = activeSnapshot.PaintBackground,
            PaintBackgroundTypeRaw = activeSnapshot.PaintBackgroundTypeRaw,
            BgColorModifiedByUser = activeSnapshot.BgColorModifiedByUser,
            ButtonStatesModifiedByUser = activeSnapshot.ButtonStatesModifiedByUser,
            BorderModifiedByUser = activeSnapshot.BorderModifiedByUser,
            ScaleImageModifiedByUser = activeSnapshot.ScaleImageModifiedByUser,
            CustomBorderColorRaw = activeSnapshot.CustomBorderColorRaw,
            CustomBorderThickness = activeSnapshot.CustomBorderThickness,
            CustomBorderRounded = activeSnapshot.CustomBorderRounded,
            CustomBorderImage = activeSnapshot.CustomBorderImage,
            OpacityModifiedByUser = activeSnapshot.OpacityModifiedByUser,
            IsParentContainer = targetItem.Model.IsParentContainer,
            IsHudLayoutContainer = targetItem.Model.IsHudLayoutContainer,
            IsRootScreenLocked = targetItem.Model.IsRootScreenLocked,
            IsPositionLocked = targetItem.Model.IsPositionLocked,
            IsNestedChild = targetItem.Model.IsNestedChild,
            ParentContainerId = targetItem.Model.ParentContainerId,
            ParentOffsetX = targetItem.Model.ParentOffsetX,
            ParentOffsetY = targetItem.Model.ParentOffsetY,
            ParentContainerWidth = targetItem.Model.ParentContainerWidth,
            ParentContainerHeight = targetItem.Model.ParentContainerHeight,
            SourceBlock = targetItem.Model.SourceBlock,
            BaseMergedBlock = targetItem.Model.BaseMergedBlock,
            PreviewTemplateBlock = targetItem.Model.PreviewTemplateBlock
        };
        previewModel.SubElements.AddRange(targetItem.Model.SubElements);
        _previewSubImageModel = null;
        foreach (var nested in targetItem.Model.NestedChildren)
        {
            if (string.Equals(nested.Id, "SubImage", StringComparison.OrdinalIgnoreCase))
            {
                var matchedVm = ResolveChildrenForItem(targetItem).FirstOrDefault(c =>
                    string.Equals(c.Model.Id, "SubImage", StringComparison.OrdinalIgnoreCase));
                DetailElementDraft? childDraft = null;
                if (matchedVm is not null)
                {
                    _navigationSession.TryGetDraft(matchedVm, out childDraft);
                }

                var snap = childDraft?.CurrentSnapshot;
                var subClone = new HudVisualElement
                {
                    Id = nested.Id,
                    ControlName = nested.ControlName,
                    FieldName = nested.FieldName,
                    FriendlyName = nested.FriendlyName,
                    Kind = nested.Kind,
                    XPosRaw = snap?.XPosRaw ?? nested.XPosRaw,
                    YPosRaw = snap?.YPosRaw ?? nested.YPosRaw,
                    WideRaw = snap?.WideRaw ?? nested.WideRaw,
                    TallRaw = snap?.TallRaw ?? nested.TallRaw,
                    CanvasX = snap?.CanvasX ?? nested.CanvasX,
                    CanvasY = snap?.CanvasY ?? nested.CanvasY,
                    CanvasWidth = snap?.CanvasWidth ?? nested.CanvasWidth,
                    CanvasHeight = snap?.CanvasHeight ?? nested.CanvasHeight,
                    Visible = snap?.Visible ?? nested.Visible,
                    Enabled = nested.Enabled,
                    ZPos = snap?.ZPos ?? nested.ZPos,
                    Image = snap is not null ? snap.Image : nested.Image,
                    ImageModifiedByUser = snap?.ImageModifiedByUser ?? nested.ImageModifiedByUser,
                    ScaleImage = snap?.ScaleImage ?? nested.ScaleImage,
                    ScaleImageModifiedByUser = snap?.ScaleImageModifiedByUser ?? nested.ScaleImageModifiedByUser,
                    BoundsModifiedByUser = snap?.BoundsModifiedByUser ?? nested.BoundsModifiedByUser,
                    ParentOffsetX = previewModel.CanvasX,
                    ParentOffsetY = previewModel.CanvasY,
                    ParentContainerWidth = previewModel.CanvasWidth,
                    ParentContainerHeight = previewModel.CanvasHeight,
                    SourceBlock = nested.SourceBlock,
                    BaseMergedBlock = nested.BaseMergedBlock,
                    PreviewTemplateBlock = nested.PreviewTemplateBlock
                };
                _previewSubImageModel = subClone;
                previewModel.NestedChildren.Add(subClone);
            }
            else
            {
                previewModel.NestedChildren.Add(nested);
            }
        }

        PreviewItem = new HudCanvasItemViewModel(
            previewModel,
            _project.RootDirectory,
            _layoutResolver,
            _schemeService,
            _schemeDocument,
            _fontRegistry,
            _textureCache,
            _localizationService);

        MockPreviewKind = ElementMockPreviewResolver.Resolve(
            targetItem.Model.Id,
            targetItem.Model.ControlName);

        NavigableChildItems.Clear();
        foreach (var child in _navigationSession.CurrentChildren)
        {
            NavigableChildItems.Add(child);
        }

        SiblingNavigationItems.Clear();
        foreach (var sibling in _navigationSession.CurrentSiblings)
        {
            SiblingNavigationItems.Add(new DetailSiblingNavigationItem(
                sibling,
                sibling.FriendlyName,
                ReferenceEquals(sibling, targetItem)));
        }

        Capabilities = targetItem.Model.GetCapabilities(NavigableChildItems.Count > 0);

        _isInitializing = true;
        try
        {
            ActivePreviewState = HudButtonPreviewState.Default;
            BgColorText = activeSnapshot.BgColorRaw ?? activeSnapshot.FillColorRaw ?? string.Empty;
            FgColorText = activeSnapshot.FgColorRaw ?? string.Empty;
            Font = activeSnapshot.Font ?? string.Empty;
            WidthValue = activeSnapshot.CanvasWidth;
            HeightValue = activeSnapshot.CanvasHeight;
            OpacityPercent = (int)Math.Round(activeSnapshot.Alpha * 100.0 / 255.0);
            XValue = ToDetailX(activeSnapshot.CanvasX);
            YValue = ToDetailY(activeSnapshot.CanvasY);
            LabelText = activeSnapshot.LabelText ?? string.Empty;
            Visible = activeSnapshot.Visible;
            ZPosValue = activeSnapshot.ZPos;
            if (_previewSubImageModel is not null &&
                HudImageFitCalculator.IsImageCapableButton(PreviewItem.Model))
            {
                ElementImagePath = _previewSubImageModel.Image ?? string.Empty;
                ImageFitModeIndex = (int)HudImageFitCalculator.InferFitMode(_previewSubImageModel, PreviewItem.Model);
            }
            else
            {
                ElementImagePath = activeSnapshot.Image ?? string.Empty;
                ImageFitModeIndex = (int)HudImageFitCalculator.InferFitMode(
                    PreviewItem.Model,
                    GetParentButtonModelForSubImage());
            }
            ActionCommand = activeSnapshot.CommandRaw ?? string.Empty;
            DefaultBgColorText = activeSnapshot.DefaultBgColorRaw ?? string.Empty;
            ArmedBgColorText = activeSnapshot.ArmedBgColorRaw ?? string.Empty;
            DepressedBgColorText = activeSnapshot.DepressedBgColorRaw ?? string.Empty;
            DefaultFgColorText = activeSnapshot.DefaultFgColorRaw ?? string.Empty;
            ArmedFgColorText = activeSnapshot.ArmedFgColorRaw ?? string.Empty;
            DepressedFgColorText = activeSnapshot.DepressedFgColorRaw ?? string.Empty;
            ImageDrawColorText = activeSnapshot.ImageDrawColorRaw ?? string.Empty;
            ImageArmedColorText = activeSnapshot.ImageArmedColorRaw ?? string.Empty;
            BorderNameText = activeSnapshot.BorderName ?? string.Empty;
            BorderDefaultText = activeSnapshot.BorderDefaultName ?? string.Empty;
            BorderArmedText = activeSnapshot.BorderArmedName ?? string.Empty;
            PaintBackgroundTypeText = activeSnapshot.PaintBackgroundTypeRaw ?? string.Empty;
            HoveredChildElement = null;
        }
        finally
        {
            _isInitializing = false;
        }

        BuildContainerChildPreviews();
        InitializeBorderControls();
        if (draft.HasPendingCustomBorder)
        {
            _isInitializing = true;
            try
            {
                BorderColorText = draft.BorderColorText;
                BorderThickness = draft.BorderThickness;
                BorderRounded = draft.BorderRounded;
                BorderImagePath = draft.BorderImagePath;
            }
            finally
            {
                _isInitializing = false;
            }
        }

        PopulateAvailableBorders();
        RefreshSwatches();
        RebuildLayers();

        FontSelector.LoadOptions(
            _project.RootDirectory,
            _schemeDocument,
            _fontRegistry is not null ? _fontRegistry.ReadFontFamilyName : null,
            fallbackPresets: _fallbackFontPresets);
        FontSelector.SyncFromUnderlying(Font, _schemeDocument);

        NotifyElementSwappedProperties();
    }

    private IReadOnlyList<HudCanvasItemViewModel> ResolveChildrenForItem(HudCanvasItemViewModel parent)
    {
        if (_childrenResolver is not null)
        {
            return _childrenResolver(parent);
        }

        var result = new List<HudCanvasItemViewModel>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var candidate in _screenItems.Where(c =>
                     !ReferenceEquals(c, parent) &&
                     string.Equals(c.Model.ParentContainerId, parent.Model.Id, StringComparison.OrdinalIgnoreCase)))
        {
            if (seen.Add(candidate.Model.Id))
            {
                result.Add(candidate);
            }
        }

        foreach (var nested in parent.Model.NestedChildren)
        {
            var nestedVm = _screenItems.FirstOrDefault(c => ReferenceEquals(c.Model, nested));
            if (nestedVm is null)
            {
                nestedVm = new HudCanvasItemViewModel(
                    nested,
                    _project.RootDirectory,
                    _layoutResolver,
                    _schemeService,
                    _schemeDocument,
                    _fontRegistry,
                    _textureCache,
                    _localizationService);
            }

            if (seen.Add(nestedVm.Model.Id))
            {
                result.Add(nestedVm);
            }
        }

        return result;
    }

    private void NotifyElementSwappedProperties()
    {
        OnPropertyChanged(nameof(CurrentItem));
        OnPropertyChanged(nameof(PreviewItem));
        OnPropertyChanged(nameof(ElementTitle));
        OnPropertyChanged(nameof(TechnicalId));
        OnPropertyChanged(nameof(ControlTypeName));
        OnPropertyChanged(nameof(IsActionButton));
        OnPropertyChanged(nameof(Capabilities));
        OnPropertyChanged(nameof(ControlCategoryDisplayName));
        OnPropertyChanged(nameof(SupportsText));
        OnPropertyChanged(nameof(SupportsFont));
        OnPropertyChanged(nameof(SupportsImage));
        OnPropertyChanged(nameof(SupportsButtonStates));
        OnPropertyChanged(nameof(SupportsButtonImageColors));
        OnPropertyChanged(nameof(SupportsBackgroundColor));
        OnPropertyChanged(nameof(SupportsForegroundColor));
        OnPropertyChanged(nameof(SupportsBorder));
        OnPropertyChanged(nameof(SupportsPaintBackgroundType));
        OnPropertyChanged(nameof(CanMaterializeSubImage));
        OnPropertyChanged(nameof(HasNavigableChildren));
        OnPropertyChanged(nameof(HasSiblingNavigationItems));
        OnPropertyChanged(nameof(CanNavigateBack));
        OnPropertyChanged(nameof(BreadcrumbText));
        OnPropertyChanged(nameof(HasParentContainer));
        OnPropertyChanged(nameof(PositionXLabel));
        OnPropertyChanged(nameof(ParentContainerLabel));
        OnPropertyChanged(nameof(MockPreviewKind));
        OnPropertyChanged(nameof(HasMockPreview));
        OnPropertyChanged(nameof(IsPositionLocked));
        OnPropertyChanged(nameof(PositionLockedNoticeText));
        OnPropertyChanged(nameof(PositionSyncNoticeText));
        OnPropertyChanged(nameof(HasPositionSyncNotice));
        OnPropertyChanged(nameof(CanMoveOrResize));
        OnPropertyChanged(nameof(IsFriendsContainerMock));
        OnPropertyChanged(nameof(IsBackpackMock));
        OnPropertyChanged(nameof(IsStoreMock));
        OnPropertyChanged(nameof(IsHealthMock));
        OnPropertyChanged(nameof(IsAmmoMock));
        OnPropertyChanged(nameof(IsScoreboardMock));
        OnPropertyChanged(nameof(IsMenuCardMock));
        OnPropertyChanged(nameof(HealthMockValue));
        OnPropertyChanged(nameof(AmmoMockPrimaryValue));
        OnPropertyChanged(nameof(MenuCardMockTitle));
        OnPropertyChanged(nameof(PreviewCanvasWidth));
        OnPropertyChanged(nameof(PreviewCanvasHeight));
        NotifyPreviewOverlayChanged();
        NavigateBackCommand.NotifyCanExecuteChanged();
    }

    private void BuildContainerChildPreviews()
    {
        ContainerChildItems.Clear();
        if (!_sourceItem.Model.IsParentContainer)
        {
            return;
        }

        var children = _screenItems
            .Where(item => !ReferenceEquals(item, _sourceItem) &&
                           string.Equals(item.Model.ParentContainerId, _sourceItem.Model.Id, StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.ZPos);

        foreach (var child in children)
        {
            var effectiveChild = child;
            if (_navigationSession.TryGetDraft(child, out var childDraft) && childDraft is not null)
            {
                var cloneModel = new HudVisualElement
                {
                    Id = child.Model.Id,
                    ControlName = child.Model.ControlName,
                    FieldName = child.Model.FieldName,
                    FriendlyName = child.FriendlyName,
                    Kind = child.Model.Kind,
                    ParentContainerId = child.Model.ParentContainerId,
                    ParentOffsetX = child.Model.ParentOffsetX,
                    ParentOffsetY = child.Model.ParentOffsetY,
                    ParentContainerWidth = child.Model.ParentContainerWidth,
                    ParentContainerHeight = child.Model.ParentContainerHeight,
                    TextAlignmentRaw = child.Model.TextAlignmentRaw,
                    SourceBlock = child.Model.SourceBlock,
                    BaseMergedBlock = child.Model.BaseMergedBlock,
                    PreviewTemplateBlock = child.Model.PreviewTemplateBlock
                };
                cloneModel.SubElements.AddRange(child.Model.SubElements);
                effectiveChild = new HudCanvasItemViewModel(
                    cloneModel,
                    _project.RootDirectory,
                    _layoutResolver,
                    _schemeService,
                    _schemeDocument,
                    _fontRegistry,
                    _textureCache,
                    _localizationService);
                effectiveChild.ApplySnapshot(childDraft.CurrentSnapshot);
                if (!effectiveChild.Visible)
                {
                    continue;
                }
            }
            else if (!child.IsVisibleOnCanvas)
            {
                continue;
            }

            ContainerChildItems.Add(new ContainerChildPreviewItem(
                effectiveChild.CanvasX - PreviewItem.CanvasX,
                effectiveChild.CanvasY - PreviewItem.CanvasY,
                effectiveChild));
        }
    }

    private static Brush CreateTranslucentOverlayBrush(byte r, byte g, byte b, byte a)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
