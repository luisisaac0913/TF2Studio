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

    private const string QueueContainerSyncNotice =
        "TF2 anima la entrada vertical de QueueContainer mientras buscas partida; sus cotas y tamaño se guardan en el .res y acompañan al bloque de Barra superior.";

    private const string PartySlotSyncNotice =
        "TF2 muestra y alinea los retratos de escuadra (PartySlot) durante una sesión de grupo; puedes moverlos y redimensionarlos en el .res junto con Barra superior.";

    private const string SessionButtonSyncNotice =
        "TF2 gestiona visibilidad y encaje contextual al conectarse a una partida; puedes ajustar sus cotas en el .res y acompañan a Barra superior.";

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

        if (string.Equals(element.Id, "QueueContainer", StringComparison.OrdinalIgnoreCase))
        {
            return QueueContainerSyncNotice;
        }

        if (element.Id.StartsWith("PartySlot", StringComparison.OrdinalIgnoreCase))
        {
            return PartySlotSyncNotice;
        }

        if (string.Equals(element.Id, "DisconnectButton", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(element.Id, "ResumeButton", StringComparison.OrdinalIgnoreCase))
        {
            return SessionButtonSyncNotice;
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

        if (string.Equals(quit.YPosRaw?.Trim(), "0", StringComparison.OrdinalIgnoreCase))
        {
            quit.CanvasY = topBar.CanvasY;
        }

        var resume = FindTopBarChild(screenDoc.Elements, "ResumeButton");
        if (resume is not null && !resume.BoundsModifiedByUser && (quitHasCustomX || find.BoundsModifiedByUser))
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
    /// TopBar y MMDashboard en bloque (altura compacta sin estirar ni separar hijos) y QuitButton en X = targetX + targetW.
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
        var nextQuitX = Math.Round(clampedX + findW, 1);

        var nextTopBarH = Math.Max(35.0, findH);
        MoveTopBarAndChildrenInBlock(screenDoc, layoutResolver, topBar, clampedY, nextTopBarH, isMinmode);

        // 2. Mantener FindAGameButton siempre visible, en ypos=0 local y anclado en clampedX
        find.Visible = true;
        find.IsHiddenByUser = false;
        find.CanvasX = clampedX;
        find.CanvasY = clampedY;
        find.CanvasWidth = findW;
        find.CanvasHeight = findH;
        CommitModelBounds(find, layoutResolver, topBar.CanvasWidth, topBar.CanvasHeight, topBar.CanvasX, topBar.CanvasY, isMinmode);
        SetLocalZeroY(find, isMinmode);

        // 3. Mover QuitButton en X = clampedX + findW y Y = clampedY manteniendo su visibilidad y altura proporcional
        SyncTopBarPairedButton(quit, nextQuitX, clampedY, quit.CanvasWidth, quit.CanvasHeight, layoutResolver, topBar, isMinmode);

        ApplyDynamicPreviewFollow(screenDoc);
        return true;
    }

    /// <summary>
    /// Al mover o redimensionar QuitButton a (targetX, targetY, targetW, targetH), sincroniza en bloque
    /// TopBar y MMDashboard en Y y mantiene FindAGameButton exactamente a la izquierda (X = QuitButton.X - FindAGameButton.Width).
    /// </summary>
    public static bool ApplyQuitButtonPairBounds(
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

        var quitW = Math.Clamp(Math.Round(targetW ?? quit.CanvasWidth, 1), 10.0, canvasW);
        var quitH = Math.Clamp(Math.Round(targetH ?? quit.CanvasHeight, 1), 10.0, canvasH);
        var clampedQuitX = Math.Clamp(Math.Round(targetX, 1), Math.Min(find.CanvasWidth, Math.Max(0.0, canvasW - quitW)), Math.Max(0.0, canvasW - quitW));
        var clampedY = Math.Clamp(Math.Round(targetY, 1), 0.0, Math.Max(0.0, canvasH - quitH));
        var nextFindX = Math.Round(Math.Max(topBar.CanvasX, clampedQuitX - find.CanvasWidth), 1);

        var nextTopBarH = Math.Max(35.0, Math.Max(quitH, find.CanvasHeight));
        MoveTopBarAndChildrenInBlock(screenDoc, layoutResolver, topBar, clampedY, nextTopBarH, isMinmode);

        SyncTopBarPairedButton(quit, clampedQuitX, clampedY, quitW, quitH, layoutResolver, topBar, isMinmode);

        var wasFindVisible = find.Visible;
        var wasFindHidden = find.IsHiddenByUser;
        find.CanvasX = nextFindX;
        find.CanvasY = clampedY;
        CommitModelBounds(find, layoutResolver, topBar.CanvasWidth, topBar.CanvasHeight, topBar.CanvasX, topBar.CanvasY, isMinmode);
        SetLocalZeroY(find, isMinmode);
        find.Visible = wasFindVisible;
        find.IsHiddenByUser = wasFindHidden;

        ApplyDynamicPreviewFollow(screenDoc);
        return true;
    }

    private static void MoveTopBarAndChildrenInBlock(
        HudScreenDocument screenDoc,
        VguiLayoutResolver layoutResolver,
        HudVisualElement topBar,
        double targetY,
        double nextTopBarH,
        bool isMinmode)
    {
        var canvasW = layoutResolver.CanvasWidth;
        var canvasH = layoutResolver.CanvasHeight;

        topBar.CanvasY = targetY;
        topBar.CanvasHeight = nextTopBarH;
        CommitModelBounds(topBar, layoutResolver, canvasW, canvasH, 0.0, 0.0, isMinmode);

        var mmDashboard = screenDoc.Elements.FirstOrDefault(e =>
            !ReferenceEquals(e, topBar) &&
            string.Equals(e.Id, "MMDashboard", StringComparison.OrdinalIgnoreCase));
        if (mmDashboard is not null)
        {
            mmDashboard.CanvasHeight = nextTopBarH;
            mmDashboard.TallRaw = ((int)Math.Ceiling(nextTopBarH)).ToString(CultureInfo.InvariantCulture);
            if (targetY > 0)
            {
                mmDashboard.CanvasY = targetY;
                mmDashboard.YPosRaw = ((int)Math.Round(targetY)).ToString(CultureInfo.InvariantCulture);
            }
            else if (mmDashboard.CanvasY > 0)
            {
                mmDashboard.CanvasY = 0;
                mmDashboard.YPosRaw = "0";
            }
        }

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

            // Recalcular posición/tamaño local desde VDF en lugar de acumular deltas sobre CanvasY,
            // evitando desfase vertical (p. ej. BGPanel / PartySlot0..5 / QuitButton separados abajo).
            var localRect = layoutResolver.ResolveElement(
                child.XPosRaw,
                child.YPosRaw,
                child.WideRaw,
                child.TallRaw,
                child.XPosMinmodeRaw,
                child.YPosMinmodeRaw,
                child.WideMinmodeRaw,
                child.TallMinmodeRaw,
                isMinmode,
                topBar.CanvasWidth,
                nextTopBarH);

            child.CanvasX = Math.Round(topBar.CanvasX + localRect.X, 1);
            child.CanvasY = Math.Round(topBar.CanvasY + localRect.Y, 1);
            child.CanvasWidth = Math.Round(localRect.Width, 1);
            child.CanvasHeight = Math.Round(localRect.Height, 1);
        }
    }

    private static void SyncTopBarPairedButton(
        HudVisualElement button,
        double targetX,
        double targetY,
        double targetW,
        double targetH,
        VguiLayoutResolver layoutResolver,
        HudVisualElement topBar,
        bool isMinmode)
    {
        var wasHidden = button.IsHiddenByUser;
        var wasVisible = button.Visible;
        var prevTallRaw = button.TallRaw;
        var prevTallMinmodeRaw = button.TallMinmodeRaw;
        var keepProportionalTall = prevTallRaw is not null &&
                                   (prevTallRaw.Trim().StartsWith("f", StringComparison.OrdinalIgnoreCase) ||
                                    prevTallRaw.Trim().StartsWith("p", StringComparison.OrdinalIgnoreCase)) &&
                                   Math.Abs(targetH - button.CanvasHeight) < 0.5;

        button.CanvasX = targetX;
        button.CanvasY = targetY;
        button.CanvasWidth = targetW;
        button.CanvasHeight = targetH;
        CommitModelBounds(button, layoutResolver, topBar.CanvasWidth, topBar.CanvasHeight, topBar.CanvasX, topBar.CanvasY, isMinmode);
        SetLocalZeroY(button, isMinmode);

        if (keepProportionalTall)
        {
            if (isMinmode && !string.IsNullOrWhiteSpace(prevTallMinmodeRaw))
            {
                button.TallMinmodeRaw = prevTallMinmodeRaw;
            }
            else if (!string.IsNullOrWhiteSpace(prevTallRaw))
            {
                button.TallRaw = prevTallRaw;
            }
        }

        button.Visible = wasVisible;
        button.IsHiddenByUser = wasHidden;
    }

    private static void SetLocalZeroY(HudVisualElement element, bool isMinmode)
    {
        if (isMinmode)
        {
            element.YPosMinmodeRaw = "0";
        }
        else
        {
            element.YPosRaw = "0";
        }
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

