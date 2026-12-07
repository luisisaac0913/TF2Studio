using System.Globalization;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;

namespace TF2Studio.HUD.Screens;

/// <summary>
/// Coordina la sincronización de posiciones dinámicas y avisos en español para TopBar y sus controles
/// en Selector de modo (matchmakingdashboard.res).
/// </summary>
public static class MatchmakingTopBarSync
{
    private const string DefaultLockedNotice =
        "Posición controlada por TF2 (no arrastrable; puedes editar color, fuente, texto, imagen y visibilidad).";

    private const string TopBarLockedNotice =
        "Posición controlada automáticamente por TF2 (no arrastrable). Para mover Buscar partida / Jugar arriba o abajo se mueve Barra superior (TopBar), y para moverlo a izquierda o derecha se mueve Salir (QuitButton). Puedes editar color, fuente, texto, imagen y visibilidad.";

    private const string FindAGameSyncNotice =
        "Buscar partida y Salir se mueven sincronizados (y Barra superior sube o baja contigo) para que TF2 respete la posición en todo momento.";

    private const string QuitButtonSyncNotice =
        "Salir y Buscar partida se mueven sincronizados en horizontal para que TF2 respete la posición en todo momento.";

    private const string TopBarContainerSyncNotice =
        "Al mover Barra superior arriba o abajo, Buscar partida y los controles superiores te siguen automáticamente.";

    public static string GetLockedNotice(HudVisualElement? element)
    {
        if (element is not null &&
            string.Equals(element.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase))
        {
            return TopBarLockedNotice;
        }

        return DefaultLockedNotice;
    }

    public static string GetSyncNotice(HudVisualElement? element)
    {
        if (element is null || element.IsPositionLocked)
        {
            return string.Empty;
        }

        if (element.IsParentContainer &&
            string.Equals(element.Id, "TopBar", StringComparison.OrdinalIgnoreCase))
        {
            return TopBarContainerSyncNotice;
        }

        if (!string.Equals(element.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        if (string.Equals(element.Id, "FindAGameButton", StringComparison.OrdinalIgnoreCase))
        {
            return FindAGameSyncNotice;
        }

        if (string.Equals(element.Id, "QuitButton", StringComparison.OrdinalIgnoreCase))
        {
            return QuitButtonSyncNotice;
        }

        return string.Empty;
    }

    public static bool IsCustomQuitPosition(HudVisualElement quitButton) =>
        !string.Equals(quitButton.XPosRaw?.Trim(), "rs1", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Actualiza en la vista previa cómo FindAGameButton y ResumeButton siguen la posición de TopBar y QuitButton.
    /// </summary>
    public static void ApplyDynamicPreviewFollow(HudScreenDocument screenDoc)
    {
        ArgumentNullException.ThrowIfNull(screenDoc);

        var topBar = screenDoc.Elements.FirstOrDefault(e =>
            e.IsParentContainer && string.Equals(e.Id, "TopBar", StringComparison.OrdinalIgnoreCase));
        if (topBar is null)
        {
            return;
        }

        var quit = FindTopBarChild(screenDoc.Elements, "QuitButton");
        var find = FindTopBarChild(screenDoc.Elements, "FindAGameButton");
        if (quit is null || find is null)
        {
            return;
        }

        var quitHasCustomX = IsCustomQuitPosition(quit);
        if (!quitHasCustomX && !find.BoundsModifiedByUser && !topBar.BoundsModifiedByUser)
        {
            return;
        }

        if (quitHasCustomX)
        {
            find.CanvasX = Math.Round(Math.Max(topBar.CanvasX, quit.CanvasX - find.CanvasWidth), 1);
            if (string.Equals(find.YPosRaw?.Trim(), "0", StringComparison.OrdinalIgnoreCase))
            {
                find.CanvasY = topBar.CanvasY;
            }
        }

        var resume = FindTopBarChild(screenDoc.Elements, "ResumeButton");
        if (resume is not null && (quitHasCustomX || find.BoundsModifiedByUser))
        {
            resume.CanvasX = Math.Round(Math.Max(topBar.CanvasX, find.CanvasX - resume.CanvasWidth), 1);
            if (string.Equals(resume.YPosRaw?.Trim(), "0", StringComparison.OrdinalIgnoreCase))
            {
                resume.CanvasY = topBar.CanvasY;
            }
        }
    }

    /// <summary>
    /// Al mover o redimensionar FindAGameButton a (targetX, targetY, targetW, targetH), sincroniza en par automático
    /// TopBar (en Y, dejando FindAGameButton en ypos=0 local) y QuitButton (en X = targetX + targetW), expandiendo MMDashboard.
    /// </summary>
    public static bool ApplyFindAGamePairBounds(
        HudScreenDocument screenDoc,
        VguiLayoutResolver layoutResolver,
        double targetX,
        double targetY,
        double? targetW = null,
        double? targetH = null,
        bool isMinmode = false)
    {
        ArgumentNullException.ThrowIfNull(screenDoc);
        ArgumentNullException.ThrowIfNull(layoutResolver);

        var topBar = screenDoc.Elements.FirstOrDefault(e =>
            e.IsParentContainer && string.Equals(e.Id, "TopBar", StringComparison.OrdinalIgnoreCase));
        var quit = FindTopBarChild(screenDoc.Elements, "QuitButton");
        var find = FindTopBarChild(screenDoc.Elements, "FindAGameButton");
        if (topBar is null || quit is null || find is null)
        {
            return false;
        }

        var canvasW = layoutResolver.CanvasWidth;
        var canvasH = layoutResolver.CanvasHeight;

        var findW = Math.Clamp(Math.Round(targetW ?? find.CanvasWidth, 1), 10.0, canvasW);
        var findH = Math.Clamp(Math.Round(targetH ?? find.CanvasHeight, 1), 10.0, canvasH);
        var maxQuitX = Math.Max(0.0, canvasW - quit.CanvasWidth);
        var clampedX = Math.Clamp(Math.Round(targetX, 1), 0.0, Math.Max(0.0, maxQuitX - findW));
        var clampedY = Math.Clamp(Math.Round(targetY, 1), 0.0, Math.Max(0.0, canvasH - findH));

        // 1. Mover TopBar en Y para que FindAGameButton permanezca en ypos=0 local
        var deltaTopBarY = clampedY - topBar.CanvasY;
        var nextTopBarH = Math.Max(35.0, findH);
        topBar.CanvasY = clampedY;
        topBar.CanvasHeight = nextTopBarH;
        CommitModelBounds(topBar, layoutResolver, canvasW, canvasH, 0.0, 0.0, isMinmode);

        foreach (var child in screenDoc.Elements)
        {
            if (ReferenceEquals(child, topBar) ||
                !string.Equals(child.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            child.ParentOffsetX = topBar.CanvasX;
            child.ParentOffsetY = topBar.CanvasY;
            child.ParentContainerWidth = topBar.CanvasWidth;
            child.ParentContainerHeight = topBar.CanvasHeight;
            child.CanvasY = Math.Round(child.CanvasY + deltaTopBarY, 1);
        }

        // 2. Mantener FindAGameButton siempre visible, en ypos=0 local y anclado en clampedX
        find.Visible = true;
        find.IsHiddenByUser = false;
        find.CanvasX = clampedX;
        find.CanvasY = clampedY;
        find.CanvasWidth = findW;
        find.CanvasHeight = findH;
        CommitModelBounds(find, layoutResolver, topBar.CanvasWidth, topBar.CanvasHeight, topBar.CanvasX, topBar.CanvasY, isMinmode);
        if (isMinmode)
        {
            find.YPosMinmodeRaw = "0";
        }
        else
        {
            find.YPosRaw = "0";
        }

        // 3. Mover QuitButton en X = clampedX + findW manteniendo intacto su estado de visibilidad
        var nextQuitX = Math.Round(clampedX + findW, 1);
        var wasQuitHidden = quit.IsHiddenByUser;
        var wasQuitVisible = quit.Visible;
        quit.CanvasX = nextQuitX;
        CommitModelBounds(quit, layoutResolver, topBar.CanvasWidth, topBar.CanvasHeight, topBar.CanvasX, topBar.CanvasY, isMinmode);
        quit.Visible = wasQuitVisible;
        quit.IsHiddenByUser = wasQuitHidden;

        ApplyDynamicPreviewFollow(screenDoc);
        return true;
    }

    private static HudVisualElement? FindTopBarChild(IEnumerable<HudVisualElement> elements, string id) =>
        elements.FirstOrDefault(e =>
            string.Equals(e.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

    private static void CommitModelBounds(
        HudVisualElement element,
        VguiLayoutResolver layoutResolver,
        double parentW,
        double parentH,
        double parentOffsetX,
        double parentOffsetY,
        bool isMinmode)
    {
        var clamped = VguiLayoutResolver.ClampBoundsToCanvas(
            element.CanvasX,
            element.CanvasY,
            element.CanvasWidth,
            element.CanvasHeight,
            layoutResolver.CanvasWidth,
            layoutResolver.CanvasHeight);

        element.CanvasX = clamped.X;
        element.CanvasY = clamped.Y;
        element.CanvasWidth = clamped.Width;
        element.CanvasHeight = clamped.Height;

        var localX = element.CanvasX - parentOffsetX;
        var localY = element.CanvasY - parentOffsetY;

        if (isMinmode)
        {
            element.MinmodeBoundsModifiedByUser = true;
            element.XPosMinmodeRaw = layoutResolver.ToVguiCoordinate(localX, parentW, element.CanvasWidth, element.XPosMinmodeRaw ?? element.XPosRaw);
            element.YPosMinmodeRaw = layoutResolver.ToVguiCoordinate(localY, parentH, element.CanvasHeight, element.YPosMinmodeRaw ?? element.YPosRaw);
            element.WideMinmodeRaw = layoutResolver.ToVguiSize(element.CanvasWidth, parentW, element.WideMinmodeRaw ?? element.WideRaw);
            element.TallMinmodeRaw = layoutResolver.ToVguiSize(element.CanvasHeight, parentH, element.TallMinmodeRaw ?? element.TallRaw);
        }
        else
        {
            element.BoundsModifiedByUser = true;
            element.XPosRaw = layoutResolver.ToVguiCoordinate(localX, parentW, element.CanvasWidth, element.XPosRaw);
            element.YPosRaw = layoutResolver.ToVguiCoordinate(localY, parentH, element.CanvasHeight, element.YPosRaw);
            element.WideRaw = layoutResolver.ToVguiSize(element.CanvasWidth, parentW, element.WideRaw);
            element.TallRaw = layoutResolver.ToVguiSize(element.CanvasHeight, parentH, element.TallRaw);
        }
    }
}

