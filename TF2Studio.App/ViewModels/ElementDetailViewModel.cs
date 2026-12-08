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
        ? $"★ {FriendlyName} ({Id}) · zpos {ZPos}"
        : $"{FriendlyName} ({Id}) · zpos {ZPos}";
}

public sealed record ContainerChildPreviewItem(
    double X,
    double Y,
    HudCanvasItemViewModel Item);

/// <summary>
/// ViewModel del modal "Editar en detalle" v2 con vista fiel, capas (zpos), imagen .vtf y bordes personalizados.
/// </summary>
public sealed partial class ElementDetailViewModel : ObservableObject
{
    private readonly HudCanvasItemViewModel _sourceItem;
    private readonly IReadOnlyList<HudCanvasItemViewModel> _screenItems;
    private readonly StudioProject _project;
    private readonly IHudScreenService _hudScreenService;
    private readonly IFilePickerService _filePickerService;
    private readonly IDialogService _dialogService;
    private readonly ClientSchemeService _schemeService;
    private readonly VguiLayoutResolver _layoutResolver;
    private readonly VdfDocument? _schemeDocument;
    private readonly Tf2FontRegistryService? _fontRegistry;
    private readonly string? _initialBgColorRaw;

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
    private bool _buttonStatesModifiedByUser;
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
        IReadOnlyList<HudCanvasItemViewModel>? navigableChildren = null)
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
        _dialogService = dialogService;
        _initialBgColorRaw = sourceItem.Model.BgColorRaw ?? sourceItem.Model.FillColorRaw;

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
                        PreviewItem.UpdateScheme(_schemeDocument);
                    }
                }
            });

        var previewModel = new HudVisualElement
        {
            Id = sourceItem.Model.Id,
            ControlName = sourceItem.Model.ControlName,
            FieldName = sourceItem.Model.FieldName,
            FriendlyName = sourceItem.FriendlyName,
            Kind = sourceItem.Model.Kind,
            XPosRaw = sourceItem.Model.XPosRaw,
            YPosRaw = sourceItem.Model.YPosRaw,
            WideRaw = sourceItem.Model.WideRaw,
            TallRaw = sourceItem.Model.TallRaw,
            CanvasX = sourceItem.CanvasX,
            CanvasY = sourceItem.CanvasY,
            CanvasWidth = sourceItem.CanvasWidth,
            CanvasHeight = sourceItem.CanvasHeight,
            Visible = sourceItem.Visible,
            Enabled = sourceItem.Model.Enabled,
            ZPos = sourceItem.ZPos,
            FgColorRaw = sourceItem.FgColorText,
            BgColorRaw = sourceItem.BgColorText,
            FillColorRaw = sourceItem.Model.FillColorRaw,
            DefaultBgColorRaw = sourceItem.Model.DefaultBgColorRaw,
            ArmedBgColorRaw = sourceItem.Model.ArmedBgColorRaw,
            DepressedBgColorRaw = sourceItem.Model.DepressedBgColorRaw,
            DefaultFgColorRaw = sourceItem.Model.DefaultFgColorRaw,
            ArmedFgColorRaw = sourceItem.Model.ArmedFgColorRaw,
            DepressedFgColorRaw = sourceItem.Model.DepressedFgColorRaw,
            Font = sourceItem.Font,
            LabelText = sourceItem.LabelText,
            CommandRaw = sourceItem.Model.CommandRaw,
            TextAlignmentRaw = sourceItem.Model.TextAlignmentRaw,
            Image = sourceItem.Image,
            ImageModifiedByUser = sourceItem.Model.ImageModifiedByUser,
            ImageDrawColorRaw = sourceItem.Model.ImageDrawColorRaw,
            ImageArmedColorRaw = sourceItem.Model.ImageArmedColorRaw,
            ScaleImage = sourceItem.Model.ScaleImage,
            Alpha = sourceItem.Model.Alpha,
            BorderName = sourceItem.Model.BorderName,
            BorderDefaultName = sourceItem.Model.BorderDefaultName,
            BorderArmedName = sourceItem.Model.BorderArmedName,
            PaintBorder = sourceItem.Model.PaintBorder,
            PaintBackground = sourceItem.Model.PaintBackground,
            PaintBackgroundTypeRaw = sourceItem.Model.PaintBackgroundTypeRaw,
            BgColorModifiedByUser = sourceItem.Model.BgColorModifiedByUser,
            ButtonStatesModifiedByUser = sourceItem.Model.ButtonStatesModifiedByUser,
            BorderModifiedByUser = sourceItem.Model.BorderModifiedByUser,
            CustomBorderColorRaw = sourceItem.Model.CustomBorderColorRaw,
            CustomBorderThickness = sourceItem.Model.CustomBorderThickness,
            CustomBorderRounded = sourceItem.Model.CustomBorderRounded,
            CustomBorderImage = sourceItem.Model.CustomBorderImage
        };
        previewModel.SubElements.AddRange(sourceItem.Model.SubElements);
        previewModel.NestedChildren.AddRange(sourceItem.Model.NestedChildren);

        PreviewItem = new HudCanvasItemViewModel(
            previewModel,
            project.RootDirectory,
            layoutResolver,
            schemeService,
            schemeDocument,
            fontRegistry,
            textureCache,
            localizationService);

        MockPreviewKind = ElementMockPreviewResolver.Resolve(
            sourceItem.Model.Id,
            sourceItem.Model.ControlName);

        _isInitializing = true;
        _bgColorText = sourceItem.BgColorText;
        _fgColorText = sourceItem.FgColorText;
        _font = sourceItem.Font;
        _widthValue = sourceItem.CanvasWidth;
        _heightValue = sourceItem.CanvasHeight;
        _opacityPercent = sourceItem.OpacityPercent;
        _xValue = sourceItem.CanvasX;
        _yValue = sourceItem.CanvasY;
        _labelText = sourceItem.LabelText;
        _visible = sourceItem.Visible;
        _zPosValue = sourceItem.ZPos;
        _elementImagePath = sourceItem.Image;
        _actionCommand = sourceItem.Model.CommandRaw ?? string.Empty;
        _defaultBgColorText = sourceItem.Model.DefaultBgColorRaw ?? string.Empty;
        _armedBgColorText = sourceItem.Model.ArmedBgColorRaw ?? string.Empty;
        _depressedBgColorText = sourceItem.Model.DepressedBgColorRaw ?? string.Empty;
        _defaultFgColorText = sourceItem.Model.DefaultFgColorRaw ?? string.Empty;
        _armedFgColorText = sourceItem.Model.ArmedFgColorRaw ?? string.Empty;
        _depressedFgColorText = sourceItem.Model.DepressedFgColorRaw ?? string.Empty;
        _imageDrawColorText = sourceItem.Model.ImageDrawColorRaw ?? string.Empty;
        _imageArmedColorText = sourceItem.Model.ImageArmedColorRaw ?? string.Empty;
        _borderDefaultText = sourceItem.Model.BorderDefaultName ?? string.Empty;
        _borderArmedText = sourceItem.Model.BorderArmedName ?? string.Empty;
        _paintBackgroundTypeText = sourceItem.Model.PaintBackgroundTypeRaw ?? string.Empty;

        if (navigableChildren is not null)
        {
            foreach (var child in navigableChildren)
            {
                NavigableChildItems.Add(child);
            }
        }

        Capabilities = sourceItem.Model.GetCapabilities(NavigableChildItems.Count > 0);
        _isInitializing = false;

        BuildContainerChildPreviews();
        InitializeBorderControls();
        RefreshSwatches();
        RebuildLayers();

        FontSelector.LoadOptions(
            _project.RootDirectory,
            _schemeDocument,
            _fontRegistry is not null ? _fontRegistry.ReadFontFamilyName : null,
            fallbackPresets: availableFonts
                .Where(f => !string.Equals(f, ClientSchemeService.CustomFontOptionLabel, StringComparison.OrdinalIgnoreCase))
                .ToList());
        FontSelector.SyncFromUnderlying(sourceItem.Font, _schemeDocument);
    }

    public event Action<bool>? CloseRequested;

    public HudCanvasItemViewModel PreviewItem { get; }
    public CustomFontSelectorState FontSelector { get; }
    public ObservableCollection<string> AvailableFonts => FontSelector.PrimaryOptions;
    public bool CustomFontsModified { get; private set; }
    public IReadOnlyList<Tf2MenuActionOption> AvailableMenuActions => Tf2MenuActionCatalog.All;
    public bool IsActionButton =>
        _sourceItem.Model.Kind == HudElementKind.ActionButton ||
        (_sourceItem.Model.ControlName.Contains("Button", StringComparison.OrdinalIgnoreCase) &&
         !_sourceItem.Model.IsPositionLocked &&
         !string.Equals(_sourceItem.Model.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase) &&
         !string.IsNullOrWhiteSpace(_sourceItem.Model.CommandRaw));
    public HudControlCapabilities Capabilities { get; }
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
    public HudCanvasItemViewModel? RequestedChildToSelect { get; private set; }
    public bool RequestedMaterializeSubImage { get; private set; }
    public ObservableCollection<ElementLayerEntryViewModel> Layers { get; } = [];
    public ObservableCollection<ContainerChildPreviewItem> ContainerChildItems { get; } = [];
    public string ElementTitle => _sourceItem.FriendlyName;
    public string TechnicalId => _sourceItem.TechnicalId;
    public string ControlTypeName => _sourceItem.Model.ControlName;
    public bool ClientSchemeModified { get; private set; }
    public bool HasContainerChildren => ContainerChildItems.Count > 0;

    public ElementMockPreviewKind MockPreviewKind { get; }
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

    public HudElementSnapshot BuildUpdatedSnapshot(HudElementSnapshot baseline)
    {
        var alpha = (int)Math.Round(Math.Clamp(OpacityPercent, 0, 100) * 255.0 / 100.0);
        var boundsEdited = CanMoveOrResize &&
            (Math.Abs(XValue - baseline.CanvasX) > 0.05 ||
             Math.Abs(YValue - baseline.CanvasY) > 0.05 ||
             Math.Abs(WidthValue - baseline.CanvasWidth) > 0.05 ||
             Math.Abs(HeightValue - baseline.CanvasHeight) > 0.05);

        var clamped = boundsEdited
            ? VguiLayoutResolver.ClampBoundsToCanvas(XValue, YValue, WidthValue, HeightValue, minSize: 10.0)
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

        return baseline with
        {
            CanvasX = Math.Round(nextX, 1),
            CanvasY = Math.Round(nextY, 1),
            CanvasWidth = Math.Round(cleanW, 1),
            CanvasHeight = Math.Round(cleanH, 1),
            XPosRaw = boundsEdited
                ? _layoutResolver.ToVguiCoordinate(localX, containerW, cleanW, baseline.XPosRaw)
                : baseline.XPosRaw,
            YPosRaw = boundsEdited
                ? _layoutResolver.ToVguiCoordinate(localY, containerH, cleanH, baseline.YPosRaw)
                : baseline.YPosRaw,
            WideRaw = boundsEdited
                ? _layoutResolver.ToVguiSize(cleanW, containerW, baseline.WideRaw)
                : baseline.WideRaw,
            TallRaw = boundsEdited
                ? _layoutResolver.ToVguiSize(cleanH, containerH, baseline.TallRaw)
                : baseline.TallRaw,
            BoundsModifiedByUser = baseline.BoundsModifiedByUser || boundsEdited,
            Visible = Visible,
            IsHiddenByUser = !Visible && (baseline.Visible || baseline.IsHiddenByUser),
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
            ScaleImage = baseline.ScaleImage || (_imageModifiedByUser && !string.IsNullOrWhiteSpace(ElementImagePath)),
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
        if (!_hasPendingCustomBorder || _schemeDocument is null || string.IsNullOrWhiteSpace(PreviewItem.Model.BorderName))
        {
            return;
        }

        _schemeService.ApplyCustomBorder(
            _schemeDocument,
            PreviewItem.Model.BorderName,
            BorderColorText,
            BorderThickness,
            BorderRounded,
            string.IsNullOrWhiteSpace(BorderImagePath) ? null : BorderImagePath);
        ClientSchemeModified = true;
    }

    partial void OnBgColorTextChanged(string value)
    {
        PreviewItem.BgColorText = value;
        PreviewItem.RefreshVisualBrushesAndFont();
        RefreshSwatches();
    }

    partial void OnFgColorTextChanged(string value)
    {
        PreviewItem.FgColorText = value;
        PreviewItem.RefreshVisualBrushesAndFont();
        RefreshSwatches();
    }

    partial void OnFontChanged(string value)
    {
        PreviewItem.Font = value;
        PreviewItem.RefreshVisualBrushesAndFont();
    }

    partial void OnActionCommandChanged(string value)
    {
        PreviewItem.Model.CommandRaw = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    partial void OnWidthValueChanged(double value)
    {
        PreviewItem.CanvasWidth = Math.Max(10.0, value);
        PreviewItem.RefreshBorderPreview();
        OnPropertyChanged(nameof(PreviewCanvasWidth));
    }

    partial void OnHeightValueChanged(double value)
    {
        PreviewItem.CanvasHeight = Math.Max(10.0, value);
        PreviewItem.RefreshBorderPreview();
        OnPropertyChanged(nameof(PreviewCanvasHeight));
    }

    partial void OnElementImagePathChanged(string value)
    {
        _imageModifiedByUser = true;
        var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        PreviewItem.Image = trimmed ?? string.Empty;
        PreviewItem.Model.Image = trimmed;
        PreviewItem.Model.ImageModifiedByUser = true;
        if (!string.IsNullOrWhiteSpace(trimmed))
        {
            PreviewItem.Model.ScaleImage = true;
        }

        PreviewItem.SyncFromModel();
        NotifyPreviewOverlayChanged();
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
        PreviewItem.Model.ScaleImage = true;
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
        PreviewItem.LabelText = value;
        OnPropertyChanged(nameof(HealthMockValue));
        OnPropertyChanged(nameof(AmmoMockPrimaryValue));
        OnPropertyChanged(nameof(MenuCardMockTitle));
    }

    partial void OnVisibleChanged(bool value)
    {
        PreviewItem.Visible = value;
    }

    partial void OnActivePreviewStateChanged(HudButtonPreviewState value)
    {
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
        if (child is null)
        {
            return;
        }

        RequestedChildToSelect = child;
        CloseRequested?.Invoke(true);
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
        PreviewItem.ZPos = value;
        PreviewItem.Model.ZPos = value;
        RebuildLayers();
    }

    partial void OnBorderColorTextChanged(string value)
    {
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

    private void BuildContainerChildPreviews()
    {
        ContainerChildItems.Clear();
        if (!_sourceItem.Model.IsParentContainer)
        {
            return;
        }

        var children = _screenItems
            .Where(item => !ReferenceEquals(item, _sourceItem) &&
                           item.IsVisibleOnCanvas &&
                           string.Equals(item.Model.ParentContainerId, _sourceItem.Model.Id, StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.ZPos);

        foreach (var child in children)
        {
            ContainerChildItems.Add(new ContainerChildPreviewItem(
                child.CanvasX - _sourceItem.CanvasX,
                child.CanvasY - _sourceItem.CanvasY,
                child));
        }
    }

    private static Brush CreateTranslucentOverlayBrush(byte r, byte g, byte b, byte a)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
