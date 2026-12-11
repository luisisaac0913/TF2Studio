using System.Globalization;
using TF2Studio.HUD.Models;

namespace TF2Studio.HUD.Screens;

public enum HudDeleteDisposition
{
    None,
    ProtectedContainer,
    RemoveAddedElement,
    RemoveAddedNestedChild,
    HideNativeElement,
    HideNativeNestedChild
}

public sealed record HudDeleteResult(
    HudDeleteDisposition Disposition,
    bool Modified,
    string StatusMessage,
    HudVisualElement? NextSelection);

/// <summary>
/// Política pura para la tecla Suprimir / acción Eliminar sobre elementos del lienzo:
/// elimina bloques añadidos por el usuario, oculta controles nativos ocultables y protege contenedores estructurales.
/// </summary>
public static class HudElementDeletePolicy
{
    public static HudDeleteDisposition DetermineDisposition(HudVisualElement? element)
    {
        if (element is null)
        {
            return HudDeleteDisposition.None;
        }

        if (element.IsRootScreenLocked ||
            element.IsHudLayoutContainer ||
            HudPreviewVisibilityPolicy.IsProtectedStructuralContainer(element))
        {
            return HudDeleteDisposition.ProtectedContainer;
        }

        if (element.IsAddedByEditor)
        {
            return element.IsNestedChild && element.ParentContainerElement is not null
                ? HudDeleteDisposition.RemoveAddedNestedChild
                : HudDeleteDisposition.RemoveAddedElement;
        }

        return element.IsNestedChild
            ? HudDeleteDisposition.HideNativeNestedChild
            : HudDeleteDisposition.HideNativeElement;
    }

    public static string BuildProtectedNotice(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (string.Equals(element.Id, "TopBar", StringComparison.OrdinalIgnoreCase))
        {
            return $"'{element.FriendlyName}' agrupa botones hijos activos; para ocultar solo el fondo, selecciona 'Fondo superior'.";
        }

        return $"'{element.FriendlyName}' es un contenedor estructural protegido de TF2 y no puede eliminarse ni ocultarse.";
    }

    public static HudDeleteResult ExecuteDeleteOrHide(HudScreenDocument document, HudVisualElement target)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(target);

        var disposition = DetermineDisposition(target);
        switch (disposition)
        {
            case HudDeleteDisposition.ProtectedContainer:
                return new HudDeleteResult(
                    disposition,
                    Modified: false,
                    BuildProtectedNotice(target),
                    target);

            case HudDeleteDisposition.RemoveAddedElement:
            {
                document.Elements.Remove(target);
                var found = document.RootBlock?.FindBlock(target.Id);
                if (found is not null)
                {
                    document.RootBlock!.Children.Remove(found);
                }

                var next = document.Elements.FirstOrDefault(e => e.Visible && !e.IsRootScreenLocked)
                    ?? document.Elements.FirstOrDefault();
                return new HudDeleteResult(
                    disposition,
                    Modified: true,
                    $"'{target.FriendlyName}' eliminado del lienzo. Usa Ctrl+Z para deshacer.",
                    next);
            }

            case HudDeleteDisposition.RemoveAddedNestedChild:
            {
                var parent = target.ParentContainerElement!;
                parent.NestedChildren.Remove(target);
                if (target.SourceBlock is not null)
                {
                    parent.SourceBlock?.Children.Remove(target.SourceBlock);
                }
                else
                {
                    var found = parent.SourceBlock?.FindBlock(target.Id);
                    if (found is not null)
                    {
                        parent.SourceBlock!.Children.Remove(found);
                    }
                }

                return new HudDeleteResult(
                    disposition,
                    Modified: true,
                    $"'{target.FriendlyName}' eliminado de '{parent.FriendlyName}'. Usa Ctrl+Z para deshacer.",
                    parent);
            }

            case HudDeleteDisposition.HideNativeElement:
            {
                MarkNativeHidden(target);
                var next = document.Elements.FirstOrDefault(e =>
                    !ReferenceEquals(e, target) && e.Visible && !e.IsRootScreenLocked)
                    ?? target;
                return new HudDeleteResult(
                    disposition,
                    Modified: true,
                    $"'{target.FriendlyName}' ocultado (visible \"0\"). Usa Ctrl+Z para restaurar.",
                    next);
            }

            case HudDeleteDisposition.HideNativeNestedChild:
            {
                MarkNativeHidden(target);
                return new HudDeleteResult(
                    disposition,
                    Modified: true,
                    $"'{target.FriendlyName}' ocultado (visible \"0\"). Usa Ctrl+Z para restaurar.",
                    target.ParentContainerElement ?? target);
            }

            default:
                return new HudDeleteResult(HudDeleteDisposition.None, false, string.Empty, target);
        }
    }

    private static void MarkNativeHidden(HudVisualElement element)
    {
        element.Visible = false;
        element.IsHiddenByUser = true;
        element.VisibleModifiedByUser = true;
        if (element.SourceBlock is { } src)
        {
            src.SetProperty("tf2studio_hidden", "1");
            src.SetProperty("visible", "0");
            src.SetProperty("alpha", element.Alpha.ToString(CultureInfo.InvariantCulture));
        }
    }
}

