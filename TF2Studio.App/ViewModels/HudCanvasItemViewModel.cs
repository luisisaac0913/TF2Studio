using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using TF2Studio.App.Behaviors;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.App.ViewModels;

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
    string? CustomBorderImage);

public sealed class HudSubElementRenderItem
{
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public string LabelText { get; init; } = string.Empty;
    public string? AbsoluteImagePath { get; init; }
    public Brush BackgroundBrush { get; init; } = Brushes.Transparent;
    public Brush ForegroundBrush { get; init; } = Brushes.White;
    public bool HasImage => !string.IsNullOrWhiteSpace(AbsoluteImagePath);
    public bool HasText => !string.IsNullOrWhiteSpace(LabelText);
}

public sealed partial class HudCanvasItemViewModel : ObservableObject, IHudHitboxTarget
{
    private readonly string _projectRootDirectory;
    private readonly VguiLayoutResolver _layoutResolver;
    private readonly ClientSchemeService _schemeService;
    private VdfDocument? _schemeDocument;

    [ObservableProperty]
    private double _canvasX;

    [ObservableProperty]
    private double _canvasY;

    [ObservableProperty]
    private double _canvasWidth;

    [ObservableProperty]
    private double _canvasHeight;

    [ObservableProperty]
    private int _zPos;

    [ObservableProperty]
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
    private string _labelText = string.Empty;

    [ObservableProperty]
    private string _image = string.Empty;

    [ObservableProperty]
    private string? _absoluteImagePath;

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
    private FontFamily _previewFontFamily = new("Segoe UI");

    [ObservableProperty]
    private double _previewFontSize = 13.0;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isVisibleOnCanvas = true;

    public HudCanvasItemViewModel(
        HudVisualElement model,
        string projectRootDirectory,
        VguiLayoutResolver layoutResolver,
        ClientSchemeService schemeService,
        VdfDocument? schemeDocument)
    {
        Model = model;
        _projectRootDirectory = projectRootDirectory;
        _layoutResolver = layoutResolver;
        _schemeService = schemeService;
        _schemeDocument = schemeDocument;

        SyncFromModel();
    }

    public HudVisualElement Model { get; }
    public string DisplayName => string.IsNullOrWhiteSpace(Model.FieldName) ? Model.Id : Model.FieldName;
    public string FriendlyName => string.IsNullOrWhiteSpace(Model.FriendlyName) ? DisplayName : Model.FriendlyName;
    public string TechnicalId => Model.Id;
    public ObservableCollection<HudSubElementRenderItem> PreviewSubElements { get; } = [];
    public HudElementKind Kind => Model.Kind;

    public bool IsTextKind => Kind == HudElementKind.Text;
    public bool IsRectangleKind => Kind == HudElementKind.Rectangle;
    public bool IsCircleKind => Kind == HudElementKind.Circle;
    public bool IsImageOrGifKind => Kind is HudElementKind.Image or HudElementKind.Gif;
    public bool IsGenericControlKind => Kind == HudElementKind.Control;

    public string DisplayLabel => string.IsNullOrWhiteSpace(LabelText) ? DisplayName : LabelText;

    public void UpdateScheme(VdfDocument? schemeDocument)
    {
        _schemeDocument = schemeDocument;
        RefreshVisualBrushesAndFont();
    }

    public void UpdateCanvasVisibility(bool showHiddenElements)
    {
        IsVisibleOnCanvas = Visible || showHiddenElements;
    }

    public void PreviewBounds(double x, double y, double width, double height)
    {
        CanvasX = Math.Round(x, 1);
        CanvasY = Math.Round(y, 1);
        CanvasWidth = Math.Round(Math.Max(10.0, width), 1);
        CanvasHeight = Math.Round(Math.Max(10.0, height), 1);
    }

    public void SyncFromModel()
    {
        CanvasX = Model.CanvasX;
        CanvasY = Model.CanvasY;
        CanvasWidth = Math.Max(10.0, Model.CanvasWidth);
        CanvasHeight = Math.Max(10.0, Model.CanvasHeight);
        ZPos = Model.ZPos;
        Visible = Model.Visible;
        OpacityPercent = (int)Math.Round(Model.Alpha * 100.0 / 255.0);
        PreviewOpacity = Math.Clamp(Model.Alpha / 255.0, 0.0, 1.0);
        BgColorText = Model.BgColorRaw ?? Model.FillColorRaw ?? string.Empty;
        FgColorText = Model.FgColorRaw ?? string.Empty;
        Font = Model.Font ?? string.Empty;
        LabelText = Model.LabelText ?? string.Empty;
        Image = Model.Image ?? string.Empty;

        ResolveAbsoluteImagePath();
        RefreshVisualBrushesAndFont();
        RefreshPreviewSubElements();
        OnPropertyChanged(nameof(DisplayLabel));
        OnPropertyChanged(nameof(FriendlyName));
        OnPropertyChanged(nameof(TechnicalId));
    }

    public void CommitBoundsToModel()
    {
        Model.CanvasX = CanvasX;
        Model.CanvasY = CanvasY;
        Model.CanvasWidth = CanvasWidth;
        Model.CanvasHeight = CanvasHeight;

        Model.XPosRaw = _layoutResolver.ToVguiCoordinate(
            CanvasX,
            VguiLayoutResolver.DefaultCanvasWidth,
            CanvasWidth,
            Model.XPosRaw);
        Model.YPosRaw = _layoutResolver.ToVguiCoordinate(
            CanvasY,
            VguiLayoutResolver.DefaultCanvasHeight,
            CanvasHeight,
            Model.YPosRaw);
        Model.WideRaw = _layoutResolver.ToVguiSize(
            CanvasWidth,
            VguiLayoutResolver.DefaultCanvasWidth,
            Model.WideRaw);
        Model.TallRaw = _layoutResolver.ToVguiSize(
            CanvasHeight,
            VguiLayoutResolver.DefaultCanvasHeight,
            Model.TallRaw);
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
        Model.CustomBorderImage);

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
        Model.Visible = snapshot.Visible;
        Model.Alpha = snapshot.Alpha;
        Model.BgColorRaw = snapshot.BgColorRaw;
        Model.FgColorRaw = snapshot.FgColorRaw;
        Model.FillColorRaw = snapshot.FillColorRaw;
        Model.Font = snapshot.Font;
        Model.LabelText = snapshot.LabelText;
        Model.Image = snapshot.Image;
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

        SyncFromModel();
    }

    public void RefreshVisualBrushesAndFont()
    {
        var fg = _schemeService.ResolveColor(_schemeDocument, FgColorText)
            ?? _schemeService.ResolveColor(_schemeDocument, "TanLight")
            ?? new HudColor(235, 226, 202, 255);

        PreviewForegroundBrush = CreateFrozenBrush(fg);

        var bg = _schemeService.ResolveColor(_schemeDocument, BgColorText);
        if (bg is not null)
        {
            PreviewBackgroundBrush = CreateFrozenBrush(bg.Value);
        }
        else if (Kind is HudElementKind.Rectangle or HudElementKind.Circle)
        {
            PreviewBackgroundBrush = CreateFrozenBrush(new HudColor(59, 130, 246, 175));
        }
        else
        {
            PreviewBackgroundBrush = CreateFrozenBrush(new HudColor(45, 52, 68, 95));
        }

        var fontMeta = _schemeService.ResolveFontMetadata(_schemeDocument, Font);
        PreviewFontFamily = new FontFamily(fontMeta.FamilyName);
        PreviewFontSize = fontMeta.ApproximatePixelSize;

        RefreshBorderPreview();
    }

    public void RefreshBorderPreview()
    {
        if (Model.PaintBorder == false ||
            string.Equals(Model.BorderName, "NoBorder", StringComparison.OrdinalIgnoreCase))
        {
            PreviewBorderBrush = Brushes.Transparent;
            PreviewBorderThickness = new Thickness(0);
            PreviewCornerRadius = new CornerRadius(0);
            PreviewBorderImagePath = null;
            return;
        }

        if (Model.BorderModifiedByUser && !string.IsNullOrWhiteSpace(Model.CustomBorderColorRaw))
        {
            var customColor = _schemeService.ResolveColor(_schemeDocument, Model.CustomBorderColorRaw);
            var thickness = Math.Clamp(Model.CustomBorderThickness, 0, 8);
            PreviewBorderBrush = customColor is not null ? CreateFrozenBrush(customColor.Value) : Brushes.Transparent;
            PreviewBorderThickness = new Thickness(thickness);
            PreviewCornerRadius = new CornerRadius(Model.CustomBorderRounded ? Math.Max(4, thickness * 2) : 0);
            PreviewBorderImagePath = ResolveMediaFilePath(Model.CustomBorderImage);
            return;
        }

        var borderKey = Model.BorderName ?? Model.BorderDefaultName ?? Model.BorderArmedName;
        var resolved = _schemeService.ResolveBorderPreview(_schemeDocument, borderKey);
        if (!resolved.HasBorder)
        {
            PreviewBorderBrush = Brushes.Transparent;
            PreviewBorderThickness = new Thickness(0);
            PreviewCornerRadius = new CornerRadius(0);
            PreviewBorderImagePath = null;
            return;
        }

        PreviewBorderBrush = CreateFrozenBrush(resolved.BorderColor);
        PreviewBorderThickness = new Thickness(Math.Clamp(resolved.Thickness, 1, 8));
        PreviewCornerRadius = new CornerRadius(resolved.IsRounded ? 6 : 0);
        PreviewBorderImagePath = ResolveMediaFilePath(resolved.ImageName);
    }

    private void RefreshPreviewSubElements()
    {
        PreviewSubElements.Clear();
        foreach (var sub in Model.SubElements)
        {
            var bg = _schemeService.ResolveColor(_schemeDocument, sub.BgColorRaw);
            var fg = _schemeService.ResolveColor(_schemeDocument, sub.FgColorRaw)
                ?? _schemeService.ResolveColor(_schemeDocument, FgColorText)
                ?? new HudColor(235, 226, 202, 255);

            PreviewSubElements.Add(new HudSubElementRenderItem
            {
                X = sub.X,
                Y = sub.Y,
                Width = Math.Max(4, sub.Width),
                Height = Math.Max(4, sub.Height),
                LabelText = sub.LabelText ?? string.Empty,
                AbsoluteImagePath = ResolveMediaFilePath(sub.Image),
                BackgroundBrush = bg is not null ? CreateFrozenBrush(bg.Value) : Brushes.Transparent,
                ForegroundBrush = CreateFrozenBrush(fg)
            });
        }
    }

    private void ResolveAbsoluteImagePath()
    {
        AbsoluteImagePath = ResolveMediaFilePath(Image);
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

