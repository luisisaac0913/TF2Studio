namespace TF2Studio.HUD.Layout;

public enum CanvasAlignmentKind
{
    Left = 0,
    CenterHorizontal = 1,
    Right = 2,
    Top = 3,
    CenterVertical = 4,
    Bottom = 5
}

/// <summary>
/// Calcula nuevas coordenadas (X, Y) para alinear un conjunto de elementos seleccionados.
/// </summary>
public static class CanvasAlignmentCalculator
{
    public static IReadOnlyList<(double X, double Y)> ComputeAlignedPositions(
        IReadOnlyList<ResolvedRect> items,
        CanvasAlignmentKind alignment,
        double canvasWidth = VguiLayoutResolver.DefaultCanvasWidth,
        double canvasHeight = VguiLayoutResolver.DefaultCanvasHeight)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count == 0)
        {
            return [];
        }

        var minX = items.Min(i => i.X);
        var minY = items.Min(i => i.Y);
        var maxX = items.Max(i => i.X + i.Width);
        var maxY = items.Max(i => i.Y + i.Height);

        var result = new List<(double X, double Y)>(items.Count);
        foreach (var item in items)
        {
            var nextX = alignment switch
            {
                CanvasAlignmentKind.Left => minX,
                CanvasAlignmentKind.CenterHorizontal => minX + ((maxX - minX - item.Width) / 2.0),
                CanvasAlignmentKind.Right => maxX - item.Width,
                _ => item.X
            };

            var nextY = alignment switch
            {
                CanvasAlignmentKind.Top => minY,
                CanvasAlignmentKind.CenterVertical => minY + ((maxY - minY - item.Height) / 2.0),
                CanvasAlignmentKind.Bottom => maxY - item.Height,
                _ => item.Y
            };

            nextX = Math.Round(Math.Clamp(nextX, 0.0, Math.Max(0.0, canvasWidth - item.Width)), 1);
            nextY = Math.Round(Math.Clamp(nextY, 0.0, Math.Max(0.0, canvasHeight - item.Height)), 1);
            result.Add((nextX, nextY));
        }

        return result;
    }
}

