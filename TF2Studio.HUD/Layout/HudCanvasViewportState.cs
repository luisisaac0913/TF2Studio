namespace TF2Studio.HUD.Layout;

/// <summary>
/// Administra zoom (50%–300%), paneo (PanX/PanY) y el umbral de arrastre del lienzo HUD.
/// </summary>
public sealed class HudCanvasViewportState
{
    public const int MinZoomPercent = 50;
    public const int MaxZoomPercent = 300;
    public const int DefaultZoomPercent = 100;
    public const int ZoomStepPercent = 25;
    public const double PanDragThresholdPixels = 4.0;

    public int ZoomPercent { get; private set; } = DefaultZoomPercent;
    public double ZoomScale => ZoomPercent / 100.0;
    public double PanX { get; private set; }
    public double PanY { get; private set; }

    public void SetZoomPercent(int percent)
    {
        ZoomPercent = Math.Clamp(percent, MinZoomPercent, MaxZoomPercent);
    }

    public void ZoomIn() => SetZoomPercent(ZoomPercent + ZoomStepPercent);

    public void ZoomOut() => SetZoomPercent(ZoomPercent - ZoomStepPercent);

    public void ApplyWheelDelta(int delta)
    {
        if (delta > 0)
        {
            ZoomIn();
        }
        else if (delta < 0)
        {
            ZoomOut();
        }
    }

    public void ApplyPanDelta(double deltaX, double deltaY)
    {
        PanX += deltaX;
        PanY += deltaY;
    }

    public void Reset()
    {
        ZoomPercent = DefaultZoomPercent;
        PanX = 0;
        PanY = 0;
    }

    public static bool IsPanDragDistance(double deltaX, double deltaY) =>
        (deltaX * deltaX + deltaY * deltaY) > (PanDragThresholdPixels * PanDragThresholdPixels);
}

