namespace TF2Studio.Application.Layout;

/// <summary>
/// Administra en C# puro el estado responsivo de paneles laterales colapsables y modo compacto de cabecera.
/// </summary>
public sealed class WorkspaceResponsiveState
{
    public const double DefaultCompactHeaderThreshold = 1120.0;

    private double _viewportWidth = 1280.0;

    public WorkspaceResponsiveState(double compactHeaderThreshold = DefaultCompactHeaderThreshold)
    {
        if (compactHeaderThreshold <= 0 || double.IsNaN(compactHeaderThreshold) || double.IsInfinity(compactHeaderThreshold))
        {
            throw new ArgumentOutOfRangeException(nameof(compactHeaderThreshold));
        }

        CompactHeaderThreshold = compactHeaderThreshold;
    }

    public double CompactHeaderThreshold { get; }

    public double ViewportWidth => _viewportWidth;

    public bool IsLeftPanelCollapsed { get; private set; }

    public bool IsRightPanelCollapsed { get; private set; }

    public bool IsCompactHeader => _viewportWidth <= CompactHeaderThreshold;

    public bool ToggleLeftPanel()
    {
        IsLeftPanelCollapsed = !IsLeftPanelCollapsed;
        return IsLeftPanelCollapsed;
    }

    public bool ToggleRightPanel()
    {
        IsRightPanelCollapsed = !IsRightPanelCollapsed;
        return IsRightPanelCollapsed;
    }

    public bool SetLeftPanelCollapsed(bool collapsed)
    {
        if (IsLeftPanelCollapsed == collapsed)
        {
            return false;
        }

        IsLeftPanelCollapsed = collapsed;
        return true;
    }

    public bool SetRightPanelCollapsed(bool collapsed)
    {
        if (IsRightPanelCollapsed == collapsed)
        {
            return false;
        }

        IsRightPanelCollapsed = collapsed;
        return true;
    }

    public bool UpdateViewportWidth(double width)
    {
        if (double.IsNaN(width) || double.IsInfinity(width) || width <= 0)
        {
            return false;
        }

        var previousCompact = IsCompactHeader;
        _viewportWidth = width;
        return previousCompact != IsCompactHeader;
    }
}

