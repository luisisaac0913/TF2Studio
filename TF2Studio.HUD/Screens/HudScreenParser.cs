using System.Globalization;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Screens;

/// <summary>
/// Convierte un archivo .res de TF2 (incluyendo herencia #base en lectura) en HudScreenDocument
/// y aplica modificaciones de vuelta al AST VDF sin perder propiedades ni comentarios.
/// </summary>
public sealed class HudScreenParser
{
    private const int MaxBaseDepth = 32;

    private sealed record MergedBlockEntry(
        VdfBlockNode EffectiveBlock,
        VdfBlockNode? ChildSourceBlock,
        VdfBlockNode? BaseMergedBlock,
        bool Inherited);

    private static readonly HashSet<string> NonVisualBlockNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "if_mvm",
        "if_comp",
        "if_readymode",
        "if_halloween",
        "if_competitive",
        "if_casual",
        "if_large",
        "if_small",
        "if_specialday",
        "if_match"
    };

    private static readonly HashSet<string> SiblingParentContainerNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "HudPlayerHealth",
        "HudPlayerClass",
        "scores",
        "LoadingDialog",
        "HudChat",
        "ObjectiveStatusEscort"
    };

    private static readonly HashSet<string> PromotedParentContainerNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "TopBar",
        "FreezePanelBase"
    };

    private static readonly HashSet<string> AutoExpandableParentContainerNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "HudPlayerHealth",
        "HudWeaponAmmo",
        "HudMedicCharge",
        "HudItemEffectMeter",
        "CMainTargetID",
        "TopBar",
        "HudMenuEngyBuild",
        "HudMenuEngyDestroy",
        "HudMenuSpyDisguise",
        "HudKothTimeStatus",
        "ObjectiveStatusEscort"
    };

    private static readonly HashSet<string> RootLockedContainerNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "MainMenuOverride",
        "class",
        "team",
        "TFStatsSummary",
        "store_panel",
        "backpack_panel",
        "class_loadout_panel",
        "CharInfoLoadoutSubPanel",
        "MMDashboard",
        "ClientScoreBoard",
        "HudPlayerStatus",
        "HudPlayerClass",
        "FreezePanel",
        "Spectator"
    };

    // Controles de TopBar desbloqueados para edición manual en .res (mantienen aviso informativo en MatchmakingTopBarSync)
    private static readonly HashSet<string> PositionLockedTopBarChildNames = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> HudLayoutContainersByFileName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["hudammoweapons.res"] = "HudWeaponAmmo",
        ["hudmediccharge.res"] = "HudMedicCharge",
        ["huditemeffectmeter.res"] = "HudItemEffectMeter",
        ["targetid.res"] = "CMainTargetID",
        ["hudmenuengybuild.res"] = "HudMenuEngyBuild",
        ["hudmenuengydestroy.res"] = "HudMenuEngyDestroy",
        ["hudmenuspydisguise.res"] = "HudMenuSpyDisguise",
        ["hudobjectivekothtimepanel.res"] = "HudKothTimeStatus",
        ["hudmannvsmachinestatus.res"] = "HudMannVsMachineStatus"
    };

    private static readonly Dictionary<string, (string XPos, string YPos, string Wide, string Tall)> DefaultContainerBounds =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["HudPlayerHealth"] = ("0", "r120", "250", "120"),
            ["HudPlayerClass"] = ("0", "0", "f0", "480"),
            ["HudWeaponAmmo"] = ("r95", "r55", "94", "45"),
            ["HudMedicCharge"] = ("r138", "r69", "200", "100"),
            ["HudItemEffectMeter"] = ("r162", "r52", "100", "50"),
            ["CMainTargetID"] = ("c-126", "285", "252", "35"),
            ["TopBar"] = ("0", "0", "f0", "35"),
            ["scores"] = ("c-300", "17", "600", "426"),
            ["LoadingDialog"] = ("322", "249", "380", "220"),
            ["HudChat"] = ("10", "275", "280", "120"),
            ["HudMenuEngyBuild"] = ("c-225", "c-55", "450", "195"),
            ["HudMenuEngyDestroy"] = ("c-225", "c-59", "450", "200"),
            ["HudMenuSpyDisguise"] = ("c-235", "c-52", "470", "200"),
            ["HudKothTimeStatus"] = ("c-100", "0", "200", "160"),
            ["ObjectiveStatusEscort"] = ("c-200", "r150", "400", "150"),
            ["HudMannVsMachineStatus"] = ("0", "0", "f0", "480")
        };

    private const double CorruptedContainerMaxWidth = 2000.0;
    private const double CorruptedContainerMinX = -2000.0;

    private readonly VdfParser _parser;
    private readonly VguiLayoutResolver _layoutResolver;

    public HudScreenParser(VdfParser parser, VguiLayoutResolver layoutResolver)
    {
        _parser = parser;
        _layoutResolver = layoutResolver;
    }

    public static bool RequiresHudLayoutFile(string? screenPath) =>
        !string.IsNullOrWhiteSpace(screenPath) &&
        HudLayoutContainersByFileName.ContainsKey(Path.GetFileName(screenPath));

    public HudScreenDocument ParseFile(HudScreenDefinition definition, string filePath, string? hudRootDirectory = null)
    {
        var fullPath = Path.GetFullPath(filePath);
        var resolvedHudRoot = ResolveHudRootDirectory(fullPath, definition.RelativePath, hudRootDirectory);
        var rawText = File.ReadAllText(fullPath);
        var document = _parser.Parse(rawText);
        var parseWarnings = new List<string>();

        CollectNonStandardDirectiveWarnings(document, fullPath, parseWarnings);

        var mergedBlocks = new Dictionary<string, MergedBlockEntry>(StringComparer.OrdinalIgnoreCase);
        var baseWrapperKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var activeStack = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { fullPath };

        // Resolver #base en modo solo lectura (con detección de ciclos y precedencia último #base > primero)
        if (string.IsNullOrWhiteSpace(definition.TargetBlockName))
        {
            CollectBaseBlocks(
                document,
                fullPath,
                Path.GetDirectoryName(fullPath),
                resolvedHudRoot,
                mergedBlocks,
                baseWrapperKeys,
                activeStack,
                parseWarnings,
                depth: 0);
        }

        var rootBlock = ResolveElementsRootBlock(document.FirstRootBlock, baseWrapperKeys);

        var screenDoc = new HudScreenDocument
        {
            ScreenId = definition.Id,
            DisplayName = definition.DisplayName,
            RelativePath = definition.RelativePath,
            FilePath = fullPath,
            HudRootDirectory = resolvedHudRoot,
            VdfDocument = document,
            RootBlock = rootBlock,
            TargetBlockName = definition.TargetBlockName
        };
        screenDoc.Warnings.AddRange(parseWarnings);

        if (!string.IsNullOrWhiteSpace(definition.TargetBlockName))
        {
            var targetBlock = rootBlock?.FindBlock(definition.TargetBlockName);
            if (targetBlock is not null)
            {
                var targetElement = BuildElement(targetBlock, inherited: false, screenHasHiddenUserBlock: false);
                var rect = _layoutResolver.ResolveElement(
                    targetElement.XPosRaw,
                    targetElement.YPosRaw,
                    targetElement.WideRaw,
                    targetElement.TallRaw);
                targetElement.CanvasX = rect.X;
                targetElement.CanvasY = rect.Y;
                targetElement.CanvasWidth = rect.Width;
                targetElement.CanvasHeight = rect.Height;
                targetElement.ZPos = 1;
                screenDoc.Elements.Add(targetElement);
                PopulateSubElements(_layoutResolver, targetElement, targetBlock);
            }

            return screenDoc;
        }

        if (rootBlock is not null)
        {
            foreach (var child in rootBlock.Blocks)
            {
                if (IsX360OnlyCondition(child.Condition))
                {
                    continue;
                }

                var hasBase = mergedBlocks.TryGetValue(child.Key, out var baseEntry);
                if (IsVisualElementBlock(child) || hasBase)
                {
                    if (hasBase && baseEntry is not null)
                    {
                        var effective = MergeVdfBlockForPreview(baseEntry.EffectiveBlock, child);
                        mergedBlocks[child.Key] = new MergedBlockEntry(
                            EffectiveBlock: effective,
                            ChildSourceBlock: child,
                            BaseMergedBlock: baseEntry.EffectiveBlock,
                            Inherited: false);
                    }
                    else
                    {
                        mergedBlocks[child.Key] = new MergedBlockEntry(
                            EffectiveBlock: child,
                            ChildSourceBlock: child,
                            BaseMergedBlock: null,
                            Inherited: false);
                    }
                }
            }
        }

        // Resolver contenedor padre si el archivo define un panel raíz hermano (HudPlayerHealth, scores)
        // o si su posición proviene de scripts/hudlayout.res (HudWeaponAmmo, HudMedicCharge)
        var hasHiddenUserBlock = mergedBlocks.Values.Any(e => BlockOrChildrenHaveUserHiddenFlag(e.EffectiveBlock));
        string? inlineParentKey = null;
        string? hudLayoutParentKey = null;
        ResolvedRect? containerRect = null;
        ResolvedRect? corruptedDiskContainerRect = null;

        foreach (var candidateName in SiblingParentContainerNames)
        {
            if (mergedBlocks.TryGetValue(candidateName, out var parentEntry))
            {
                inlineParentKey = candidateName;
                var parentElement = BuildElement(parentEntry.EffectiveBlock, parentEntry.Inherited, hasHiddenUserBlock);
                var rawParentRect = _layoutResolver.ResolveElement(
                    parentEntry.EffectiveBlock.GetPropertyValue("xpos") ?? "0",
                    parentEntry.EffectiveBlock.GetPropertyValue("ypos") ?? "0",
                    parentEntry.EffectiveBlock.GetPropertyValue("wide") ?? "80",
                    parentEntry.EffectiveBlock.GetPropertyValue("tall") ?? "32");
                var pRect = _layoutResolver.ResolveElement(
                    parentElement.XPosRaw,
                    parentElement.YPosRaw,
                    parentElement.WideRaw,
                    parentElement.TallRaw);
                if (hasHiddenUserBlock && IsCorruptedContainerRect(rawParentRect))
                {
                    corruptedDiskContainerRect = rawParentRect;
                }
                else if (IsOffscreenOrZeroSizedContainerRect(pRect, parentElement.WideRaw, parentElement.TallRaw))
                {
                    pRect = ResolvePreviewContainerFallbackRect(candidateName);
                    parentElement.IsPreviewingOffscreenContainer = true;
                    AddUniqueWarning(
                        screenDoc.Warnings,
                        $"El contenedor '{candidateName}' está oculto o fuera de pantalla ({parentElement.XPosRaw}, {parentElement.YPosRaw}, {parentElement.WideRaw}×{parentElement.TallRaw}); se previsualiza centrado sin modificar el archivo.");
                }

                containerRect = pRect;
                break;
            }
        }

        if (containerRect is null &&
            HudLayoutContainersByFileName.TryGetValue(Path.GetFileName(fullPath), out var layoutBlockName))
        {
            var resolvedLayout = ResolveHudLayoutContainer(fullPath, layoutBlockName, resolvedHudRoot);
            if (resolvedLayout is { } layoutInfo)
            {
                hudLayoutParentKey = layoutBlockName;
                screenDoc.HudLayoutDocument = layoutInfo.LayoutDocument;
                screenDoc.HudLayoutFilePath = layoutInfo.LayoutPath;

                var layoutContainer = BuildElement(layoutInfo.ContainerBlock, inherited: false, hasHiddenUserBlock);
                var cleanLayoutRect = _layoutResolver.ResolveElement(
                    layoutContainer.XPosRaw,
                    layoutContainer.YPosRaw,
                    layoutContainer.WideRaw,
                    layoutContainer.TallRaw);
                if (hasHiddenUserBlock && IsCorruptedContainerRect(layoutInfo.Rect))
                {
                    corruptedDiskContainerRect = layoutInfo.Rect;
                    layoutContainer.BoundsModifiedByUser = true;
                }
                else if (IsOffscreenOrZeroSizedContainerRect(cleanLayoutRect, layoutContainer.WideRaw, layoutContainer.TallRaw))
                {
                    cleanLayoutRect = ResolvePreviewContainerFallbackRect(layoutBlockName);
                    layoutContainer.IsPreviewingOffscreenContainer = true;
                    AddUniqueWarning(
                        screenDoc.Warnings,
                        $"El contenedor '{layoutBlockName}' está oculto o fuera de pantalla en scripts/hudlayout.res ({layoutContainer.XPosRaw}, {layoutContainer.YPosRaw}, {layoutContainer.WideRaw}×{layoutContainer.TallRaw}); se previsualiza centrado para mostrar sus controles.");
                }

                containerRect = cleanLayoutRect;
                layoutContainer.IsParentContainer = true;
                layoutContainer.IsHudLayoutContainer = true;
                layoutContainer.ParentContainerId = null;
                layoutContainer.ZPos = -1;
                layoutContainer.CanvasX = cleanLayoutRect.X;
                layoutContainer.CanvasY = cleanLayoutRect.Y;
                layoutContainer.CanvasWidth = cleanLayoutRect.Width;
                layoutContainer.CanvasHeight = cleanLayoutRect.Height;
                screenDoc.HudLayoutContainer = layoutContainer;
            }
        }

        var effectiveParentId = inlineParentKey ?? hudLayoutParentKey;

        // Primera pasada: resolver posiciones directas (aplicando offset del contenedor padre a hijos)
        var elementsByKey = new Dictionary<string, HudVisualElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, entry) in mergedBlocks)
        {
            // Evitar duplicar el contenedor si el .res también lo declara además de scripts/hudlayout.res (p. ej. huditemeffectmeter.res)
            if (hudLayoutParentKey is not null &&
                string.Equals(key, hudLayoutParentKey, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var element = BuildElement(entry.EffectiveBlock, entry.Inherited, hasHiddenUserBlock);
            if (entry.ChildSourceBlock is not null)
            {
                element.SourceBlock = entry.ChildSourceBlock;
            }

            element.BaseMergedBlock = entry.BaseMergedBlock;
            if (!ReferenceEquals(entry.EffectiveBlock, entry.ChildSourceBlock) &&
                entry.BaseMergedBlock is not null &&
                entry.EffectiveBlock.Blocks.Any(IsVisualElementBlock))
            {
                element.PreviewTemplateBlock = entry.EffectiveBlock;
            }

            var isContainerItself = inlineParentKey is not null &&
                                    string.Equals(key, inlineParentKey, StringComparison.OrdinalIgnoreCase);
            var isPromotedContainer = PromotedParentContainerNames.Contains(key) &&
                                      entry.EffectiveBlock.Blocks.Any(IsVisualElementBlock);

            if (isContainerItself || isPromotedContainer)
            {
                element.IsParentContainer = true;
                if (isContainerItself && corruptedDiskContainerRect is not null)
                {
                    element.BoundsModifiedByUser = true;
                }

                var rect = (isContainerItself ? containerRect : null) ?? _layoutResolver.ResolveElement(
                    element.XPosRaw,
                    element.YPosRaw,
                    element.WideRaw,
                    element.TallRaw);
                if (isContainerItself &&
                    IsOffscreenOrZeroSizedContainerRect(
                        _layoutResolver.ResolveElement(element.XPosRaw, element.YPosRaw, element.WideRaw, element.TallRaw),
                        element.WideRaw,
                        element.TallRaw) &&
                    !element.BoundsModifiedByUser)
                {
                    element.IsPreviewingOffscreenContainer = true;
                }
                element.CanvasX = rect.X;
                element.CanvasY = rect.Y;
                element.CanvasWidth = rect.Width;
                element.CanvasHeight = rect.Height;

                if (isPromotedContainer &&
                    string.Equals(element.Id, "TopBar", StringComparison.OrdinalIgnoreCase) &&
                    elementsByKey.TryGetValue("MMDashboard", out var mmDashboard) &&
                    mmDashboard.CanvasY > 0)
                {
                    // En TF2, TopBar vive dentro de MMDashboard; si MMDashboard se movió abajo (p. ej. estilo jullxhud),
                    // TopBar hereda su offset vertical en el lienzo manteniendo ypos="0" local.
                    element.CanvasY = Math.Round(mmDashboard.CanvasY + rect.Y, 1);
                }
            }
            else if (containerRect is { } parentRect &&
                     !(string.Equals(effectiveParentId, "HudChat", StringComparison.OrdinalIgnoreCase) &&
                       string.Equals(element.Id, "ChatInputLine", StringComparison.OrdinalIgnoreCase) &&
                       _layoutResolver.ResolveCoordinate(element.YPosRaw, parentRect.Height, 2) >= parentRect.Height))
            {
                var localRect = _layoutResolver.ResolveElement(
                    element.XPosRaw,
                    element.YPosRaw,
                    element.WideRaw,
                    element.TallRaw,
                    parentRect.Width,
                    parentRect.Height);

                var resolvedCanvasX = parentRect.X + localRect.X;
                var resolvedCanvasY = parentRect.Y + localRect.Y;
                if (corruptedDiskContainerRect is { } diskRect && !element.IsHiddenByUser)
                {
                    var maxVisibleX = _layoutResolver.CanvasWidth + 64;
                    var onScreenWithClean = resolvedCanvasX >= -64 && resolvedCanvasX <= maxVisibleX;
                    if (!onScreenWithClean)
                    {
                        var diskLocal = _layoutResolver.ResolveElement(
                            element.XPosRaw,
                            element.YPosRaw,
                            element.WideRaw,
                            element.TallRaw,
                            diskRect.Width,
                            diskRect.Height);
                        var diskCanvasX = diskRect.X + diskLocal.X;
                        if (diskCanvasX >= -64 && diskCanvasX <= maxVisibleX)
                        {
                            resolvedCanvasX = diskCanvasX;
                            element.XPosRaw = _layoutResolver.ToVguiCoordinate(
                                resolvedCanvasX - parentRect.X,
                                parentRect.Width,
                                localRect.Width,
                                element.XPosRaw);
                        }
                    }
                }

                element.ParentContainerId = effectiveParentId;
                element.ParentOffsetX = parentRect.X;
                element.ParentOffsetY = parentRect.Y;
                element.ParentContainerWidth = parentRect.Width;
                element.ParentContainerHeight = parentRect.Height;
                element.CanvasX = resolvedCanvasX;
                element.CanvasY = resolvedCanvasY;
                element.CanvasWidth = localRect.Width;
                element.CanvasHeight = localRect.Height;
            }
            else
            {
                var rect = _layoutResolver.ResolveElement(
                    element.XPosRaw,
                    element.YPosRaw,
                    element.WideRaw,
                    element.TallRaw);

                element.CanvasX = rect.X;
                element.CanvasY = rect.Y;
                element.CanvasWidth = rect.Width;
                element.CanvasHeight = rect.Height;

                if (isPromotedContainer &&
                    string.Equals(element.Id, "TopBar", StringComparison.OrdinalIgnoreCase) &&
                    elementsByKey.TryGetValue("MMDashboard", out var mmDashboard) &&
                    mmDashboard.CanvasY > 0)
                {
                    // En TF2, TopBar vive dentro de MMDashboard; si MMDashboard se movió abajo (p. ej. estilo jullxhud),
                    // TopBar hereda su offset vertical en el lienzo manteniendo ypos="0" local.
                    element.CanvasY = Math.Round(mmDashboard.CanvasY + rect.Y, 1);
                }
            }

            if (!element.IsParentContainer && ShouldLockAsRootScreenContainer(element, rootBlock?.Key))
            {
                element.IsRootScreenLocked = true;
            }

            screenDoc.Elements.Add(element);
            elementsByKey[element.Id] = element;
            if (!string.IsNullOrWhiteSpace(element.FieldName))
            {
                elementsByKey[element.FieldName] = element;
            }

            // Promover subbloques directos de TopBar como elementos independientes editables en el lienzo
            if (isPromotedContainer)
            {
                var isTopBar = string.Equals(element.Id, "TopBar", StringComparison.OrdinalIgnoreCase);
                foreach (var subBlock in entry.EffectiveBlock.Blocks)
                {
                    if (!IsVisualElementBlock(subBlock))
                    {
                        continue;
                    }

                    var childRealSource = entry.ChildSourceBlock?.FindBlock(subBlock.Key);
                    var childBaseSource = entry.BaseMergedBlock?.FindBlock(subBlock.Key);
                    var childInherited = entry.Inherited || childRealSource is null;
                    var promotedChild = BuildElement(subBlock, childInherited, hasHiddenUserBlock);
                    if (childRealSource is not null)
                    {
                        promotedChild.SourceBlock = childRealSource;
                    }

                    promotedChild.BaseMergedBlock = childBaseSource;
                    if (!ReferenceEquals(subBlock, childRealSource) &&
                        childBaseSource is not null &&
                        subBlock.Blocks.Any(IsVisualElementBlock))
                    {
                        promotedChild.PreviewTemplateBlock = subBlock;
                    }
                    var childLocal = _layoutResolver.ResolveElement(
                        promotedChild.XPosRaw,
                        promotedChild.YPosRaw,
                        promotedChild.WideRaw,
                        promotedChild.TallRaw,
                        element.CanvasWidth,
                        element.CanvasHeight);

                    promotedChild.ParentContainerId = element.Id;
                    promotedChild.ParentOffsetX = element.CanvasX;
                    promotedChild.ParentOffsetY = element.CanvasY;
                    promotedChild.ParentContainerWidth = element.CanvasWidth;
                    promotedChild.ParentContainerHeight = element.CanvasHeight;
                    promotedChild.CanvasX = element.CanvasX + childLocal.X;
                    promotedChild.CanvasY = element.CanvasY + childLocal.Y;
                    promotedChild.CanvasWidth = childLocal.Width;
                    promotedChild.CanvasHeight = childLocal.Height;
                    if (isTopBar && IsDynamicPositionLockedTopBarChild(promotedChild))
                    {
                        promotedChild.IsPositionLocked = true;
                    }

                    screenDoc.Elements.Add(promotedChild);
                    elementsByKey[promotedChild.Id] = promotedChild;
                    if (!string.IsNullOrWhiteSpace(promotedChild.FieldName))
                    {
                        elementsByKey[promotedChild.FieldName] = promotedChild;
                    }
                }
            }
        }

        // Segunda pasada: resolver cadenas pin_to_sibling en orden topológico (C -> B -> A)
        ResolvePinnedChainsTopologically(screenDoc.Elements, elementsByKey, useMinmode: false);
        MatchmakingTopBarSync.ApplyDynamicPreviewFollow(screenDoc);

        // Resolver subelementos y jerarquía editable de hijos respecto al tamaño final del elemento padre
        var cardTemplateCache = new Dictionary<string, VdfBlockNode>(StringComparer.OrdinalIgnoreCase);
        foreach (var element in screenDoc.Elements)
        {
            var effectiveSource = element.PreviewTemplateBlock ?? element.SourceBlock;
            if (effectiveSource is not null)
            {
                var hasChildrenBlocks = effectiveSource.Blocks.Any(IsVisualElementBlock);
                if (!PromotedParentContainerNames.Contains(element.Id))
                {
                    var isExternalCardTemplate = false;
                    if (!hasChildrenBlocks)
                    {
                        var cardTemplate = TryResolveClassMenuCardTemplateBlock(
                            fullPath,
                            element.Id,
                            cardTemplateCache);
                        if (cardTemplate is not null)
                        {
                            element.PreviewTemplateBlock = cardTemplate;
                            effectiveSource = cardTemplate;
                            isExternalCardTemplate = true;
                        }
                    }

                    PopulateSubElements(_layoutResolver, element, effectiveSource);
                    PopulateNestedChildren(
                        _layoutResolver,
                        element,
                        effectiveSource,
                        isTemplateOnly: isExternalCardTemplate,
                        useMinmode: false,
                        depth: 0);
                }
                else if (hasChildrenBlocks)
                {
                    PopulateNestedChildren(
                        _layoutResolver,
                        element,
                        effectiveSource,
                        isTemplateOnly: false,
                        useMinmode: false,
                        depth: 0);
                }
            }
        }

        // Tercera pasada (Menú principal comunitario): sintetizar botones de resource/gamemenu.res + Button_KV si no existen como bloques sueltos
        if ((string.Equals(definition.Id, "main_menu", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(Path.GetFileName(fullPath), "mainmenuoverride.res", StringComparison.OrdinalIgnoreCase)) &&
            !string.IsNullOrWhiteSpace(resolvedHudRoot))
        {
            TryPopulateGameMenuPreviewButtons(screenDoc, document, rootBlock, resolvedHudRoot, elementsByKey);
            TryPopulateMainMenuPvpRankSimulation(screenDoc, fullPath, resolvedHudRoot, elementsByKey);
        }

        if (string.Equals(definition.Id, "class_select", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Path.GetFileName(fullPath), "classselection.res", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var element in screenDoc.Elements)
            {
                if (string.Equals(element.Id, "MenuBG", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(element.Id, "ClassMenuBG", StringComparison.OrdinalIgnoreCase))
                {
                    element.FriendlyName = "Fondo de selección de clase";
                }
                else if (string.Equals(element.Id, "TFPlayerModel", StringComparison.OrdinalIgnoreCase))
                {
                    element.FriendlyName = "Modelo 3D";
                }
            }
        }

        return screenDoc;
    }

    public void ResolveLayoutForMode(HudScreenDocument screenDoc, bool useMinmode)
    {
        ArgumentNullException.ThrowIfNull(screenDoc);
        screenDoc.IsMinmodeLayoutActive = useMinmode;

        var elementsByKey = new Dictionary<string, HudVisualElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var el in screenDoc.Elements)
        {
            elementsByKey[el.Id] = el;
            if (!string.IsNullOrWhiteSpace(el.FieldName))
            {
                elementsByKey[el.FieldName] = el;
            }
        }

        // 1. Resolver contenedor padre principal si existe
        HudVisualElement? primaryContainer = screenDoc.HudLayoutContainer
            ?? screenDoc.Elements.FirstOrDefault(e => e.IsParentContainer && !PromotedParentContainerNames.Contains(e.Id));

        if (primaryContainer is not null)
        {
            var effContainerWide = useMinmode && !string.IsNullOrWhiteSpace(primaryContainer.WideMinmodeRaw)
                ? primaryContainer.WideMinmodeRaw
                : primaryContainer.WideRaw;
            var effContainerTall = useMinmode && !string.IsNullOrWhiteSpace(primaryContainer.TallMinmodeRaw)
                ? primaryContainer.TallMinmodeRaw
                : primaryContainer.TallRaw;

            var cRect = _layoutResolver.ResolveElement(
                primaryContainer.XPosRaw,
                primaryContainer.YPosRaw,
                primaryContainer.WideRaw,
                primaryContainer.TallRaw,
                primaryContainer.XPosMinmodeRaw,
                primaryContainer.YPosMinmodeRaw,
                primaryContainer.WideMinmodeRaw,
                primaryContainer.TallMinmodeRaw,
                useMinmode);

            if ((primaryContainer.IsPreviewingOffscreenContainer && !primaryContainer.BoundsModifiedByUser) ||
                IsOffscreenOrZeroSizedContainerRect(cRect, effContainerWide, effContainerTall))
            {
                cRect = ResolvePreviewContainerFallbackRect(primaryContainer.Id);
            }

            primaryContainer.CanvasX = cRect.X;
            primaryContainer.CanvasY = cRect.Y;
            primaryContainer.CanvasWidth = cRect.Width;
            primaryContainer.CanvasHeight = cRect.Height;

            if (screenDoc.HudLayoutContainer is null || ReferenceEquals(primaryContainer, screenDoc.HudLayoutContainer))
            {
                var matchingSibling = screenDoc.Elements.FirstOrDefault(e =>
                    e.IsParentContainer && string.Equals(e.Id, primaryContainer.Id, StringComparison.OrdinalIgnoreCase));
                if (matchingSibling is not null && !ReferenceEquals(matchingSibling, primaryContainer))
                {
                    matchingSibling.CanvasX = cRect.X;
                    matchingSibling.CanvasY = cRect.Y;
                    matchingSibling.CanvasWidth = cRect.Width;
                    matchingSibling.CanvasHeight = cRect.Height;
                }
            }
        }

        // 2. Resolver contenedores promovidos (p. ej. TopBar)
        var mmDashboardOffsetY = 0.0;
        if (elementsByKey.TryGetValue("MMDashboard", out var mmDashboardForMode))
        {
            var mmRect = _layoutResolver.ResolveElement(
                mmDashboardForMode.XPosRaw,
                mmDashboardForMode.YPosRaw,
                mmDashboardForMode.WideRaw,
                mmDashboardForMode.TallRaw,
                mmDashboardForMode.XPosMinmodeRaw,
                mmDashboardForMode.YPosMinmodeRaw,
                mmDashboardForMode.WideMinmodeRaw,
                mmDashboardForMode.TallMinmodeRaw,
                useMinmode);
            if (mmRect.Y > 0)
            {
                mmDashboardOffsetY = mmRect.Y;
            }
        }

        foreach (var el in screenDoc.Elements.Where(e => e.IsParentContainer && PromotedParentContainerNames.Contains(e.Id)))
        {
            var rect = _layoutResolver.ResolveElement(
                el.XPosRaw,
                el.YPosRaw,
                el.WideRaw,
                el.TallRaw,
                el.XPosMinmodeRaw,
                el.YPosMinmodeRaw,
                el.WideMinmodeRaw,
                el.TallMinmodeRaw,
                useMinmode);
            el.CanvasX = rect.X;
            el.CanvasY = string.Equals(el.Id, "TopBar", StringComparison.OrdinalIgnoreCase) && mmDashboardOffsetY > 0
                ? Math.Round(mmDashboardOffsetY + rect.Y, 1)
                : rect.Y;
            el.CanvasWidth = rect.Width;
            el.CanvasHeight = rect.Height;
        }

        // 3. Resolver hijos y elementos independientes usando modo normal o *_minmode
        foreach (var el in screenDoc.Elements)
        {
            if (el.IsParentContainer)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(el.ParentContainerId) &&
                (elementsByKey.TryGetValue(el.ParentContainerId, out var parentEl) ||
                 (screenDoc.HudLayoutContainer is { } hlc && string.Equals(hlc.Id, el.ParentContainerId, StringComparison.OrdinalIgnoreCase) && (parentEl = hlc) is not null)))
            {
                var localRect = _layoutResolver.ResolveElement(
                    el.XPosRaw,
                    el.YPosRaw,
                    el.WideRaw,
                    el.TallRaw,
                    el.XPosMinmodeRaw,
                    el.YPosMinmodeRaw,
                    el.WideMinmodeRaw,
                    el.TallMinmodeRaw,
                    useMinmode,
                    parentEl.CanvasWidth,
                    parentEl.CanvasHeight);

                el.ParentOffsetX = parentEl.CanvasX;
                el.ParentOffsetY = parentEl.CanvasY;
                el.ParentContainerWidth = parentEl.CanvasWidth;
                el.ParentContainerHeight = parentEl.CanvasHeight;
                el.CanvasX = parentEl.CanvasX + localRect.X;
                el.CanvasY = parentEl.CanvasY + localRect.Y;
                el.CanvasWidth = localRect.Width;
                el.CanvasHeight = localRect.Height;
            }
            else
            {
                var rect = _layoutResolver.ResolveElement(
                    el.XPosRaw,
                    el.YPosRaw,
                    el.WideRaw,
                    el.TallRaw,
                    el.XPosMinmodeRaw,
                    el.YPosMinmodeRaw,
                    el.WideMinmodeRaw,
                    el.TallMinmodeRaw,
                    useMinmode);

                el.CanvasX = rect.X;
                el.CanvasY = rect.Y;
                el.CanvasWidth = rect.Width;
                el.CanvasHeight = rect.Height;
            }
        }

        // 4. Resolver dependencias pin_to_sibling en orden topológico
        ResolvePinnedChainsTopologically(screenDoc.Elements, elementsByKey, useMinmode);
        MatchmakingTopBarSync.ApplyDynamicPreviewFollow(screenDoc);

        // 5. Actualizar subelementos e hijos anidados con el tamaño actual y el estado normal / *_minmode
        foreach (var el in screenDoc.Elements)
        {
            var effectiveBlock = el.PreviewTemplateBlock ?? el.SourceBlock;
            if (effectiveBlock is not null && !PromotedParentContainerNames.Contains(el.Id))
            {
                PopulateSubElements(_layoutResolver, el, effectiveBlock, useMinmode: useMinmode);
            }
            else if (el.IsKillfeedPanel || el.IsDamageAccountPanel)
            {
                PopulateSpecialPreviewSubElements(el);
            }

            if (el.NestedChildren.Count > 0)
            {
                RefreshNestedChildrenLayout(_layoutResolver, el, useMinmode);
            }
        }
    }

    private void ResolvePinnedChainsTopologically(
        IReadOnlyList<HudVisualElement> elements,
        IReadOnlyDictionary<string, HudVisualElement> elementsByKey,
        bool useMinmode)
    {
        var visited = new HashSet<HudVisualElement>();
        var visiting = new HashSet<HudVisualElement>();

        foreach (var element in elements)
        {
            ResolveElementPinRecursive(element);
        }

        void ResolveElementPinRecursive(HudVisualElement element)
        {
            if (visited.Contains(element))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(element.PinToSibling))
            {
                visited.Add(element);
                return;
            }

            if (!elementsByKey.TryGetValue(element.PinToSibling.Trim(), out var sibling) ||
                ReferenceEquals(sibling, element))
            {
                visited.Add(element);
                return;
            }

            if (!visiting.Add(element))
            {
                // Ciclo detectado: detener recursión de forma segura
                return;
            }

            try
            {
                ResolveElementPinRecursive(sibling);

                var siblingRect = new ResolvedRect(
                    sibling.CanvasX,
                    sibling.CanvasY,
                    sibling.CanvasWidth,
                    sibling.CanvasHeight);

                var effX = useMinmode && !string.IsNullOrWhiteSpace(element.XPosMinmodeRaw)
                    ? element.XPosMinmodeRaw
                    : element.XPosRaw;
                var effY = useMinmode && !string.IsNullOrWhiteSpace(element.YPosMinmodeRaw)
                    ? element.YPosMinmodeRaw
                    : element.YPosRaw;
                var effW = useMinmode && !string.IsNullOrWhiteSpace(element.WideMinmodeRaw)
                    ? element.WideMinmodeRaw
                    : element.WideRaw;
                var effH = useMinmode && !string.IsNullOrWhiteSpace(element.TallMinmodeRaw)
                    ? element.TallMinmodeRaw
                    : element.TallRaw;

                var pinned = _layoutResolver.ResolvePinnedElement(
                    effX,
                    effY,
                    effW,
                    effH,
                    siblingRect,
                    element.PinToSiblingCorner,
                    element.PinCornerToSibling,
                    element.ParentContainerWidth,
                    element.ParentContainerHeight);

                element.CanvasX = pinned.X;
                element.CanvasY = pinned.Y;
                element.CanvasWidth = pinned.Width;
                element.CanvasHeight = pinned.Height;
                visited.Add(element);
            }
            finally
            {
                visiting.Remove(element);
            }
        }
    }

    public HudVisualElement? EnsureElementMaterialized(HudScreenDocument screenDocument, HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(screenDocument);
        ArgumentNullException.ThrowIfNull(element);

        if (element.IsNestedChild && element.ParentContainerElement is { } parentModel)
        {
            EnsureElementMaterialized(screenDocument, parentModel);
            var parentBlock = parentModel.SourceBlock;
            if (parentBlock is null)
            {
                return element;
            }

            var existingInParent = parentBlock.FindBlock(element.Id);
            if (existingInParent is not null)
            {
                element.SourceBlock = existingInParent;
                element.IsInheritedFromBase = false;
                RebindNestedChildrenSourceBlocks(element, existingInParent);
                return element;
            }

            var cloneSource = element.PreviewTemplateBlock ?? element.BaseMergedBlock ?? element.SourceBlock;
            var clonedChild = cloneSource?.DeepClone() ?? new VdfBlockNode(element.Id);
            parentBlock.AddBlock(clonedChild);
            element.SourceBlock = clonedChild;
            element.BaseMergedBlock = null;
            element.IsInheritedFromBase = false;
            RebindNestedChildrenSourceBlocks(element, clonedChild);
            return element;
        }

        if (!element.IsInheritedFromBase && element.SourceBlock is not null)
        {
            return element;
        }

        var root = screenDocument.RootBlock;
        if (root is null)
        {
            return element;
        }

        var existingRootChild = root.FindBlock(element.Id);
        if (existingRootChild is not null)
        {
            element.SourceBlock = existingRootChild;
            element.IsInheritedFromBase = false;
            RebindNestedChildrenSourceBlocks(element, existingRootChild);
            return element;
        }

        var rootCloneSource = element.PreviewTemplateBlock ?? element.BaseMergedBlock ?? element.SourceBlock;
        var clonedRootChild = rootCloneSource?.DeepClone() ?? new VdfBlockNode(element.Id);
        if (clonedRootChild.FindProperty("ControlName") is null && !string.IsNullOrWhiteSpace(element.ControlName))
        {
            clonedRootChild.SetProperty("ControlName", element.ControlName);
        }

        if (clonedRootChild.FindProperty("fieldName") is null)
        {
            clonedRootChild.SetProperty("fieldName", string.IsNullOrWhiteSpace(element.FieldName) ? element.Id : element.FieldName);
        }

        root.AddBlock(clonedRootChild);
        element.SourceBlock = clonedRootChild;
        element.BaseMergedBlock = null;
        element.IsInheritedFromBase = false;
        RebindNestedChildrenSourceBlocks(element, clonedRootChild);
        return element;
    }

    public HudVisualElement? MaterializeChildSubBlock(
        HudScreenDocument screenDocument,
        HudVisualElement parent,
        string childKey,
        string controlName,
        Action<VdfBlockNode>? configureDefaults = null)
    {
        ArgumentNullException.ThrowIfNull(screenDocument);
        ArgumentNullException.ThrowIfNull(parent);

        EnsureElementMaterialized(screenDocument, parent);
        if (parent.SourceBlock is null)
        {
            return null;
        }

        var existingModel = parent.NestedChildren.FirstOrDefault(c =>
            string.Equals(c.Id, childKey, StringComparison.OrdinalIgnoreCase));
        var subBlock = parent.SourceBlock.FindBlock(childKey);
        if (subBlock is not null && existingModel is not null)
        {
            return existingModel;
        }

        foreach (var modifiedChild in parent.NestedChildren)
        {
            if (modifiedChild.HasAnyUserEdits)
            {
                SyncElementToVdf(screenDocument, modifiedChild);
            }
        }

        var isSubImage = string.Equals(childKey, "SubImage", StringComparison.OrdinalIgnoreCase);
        var isButtonChild = string.Equals(childKey, "SubButton", StringComparison.OrdinalIgnoreCase) ||
                            controlName.Contains("Button", StringComparison.OrdinalIgnoreCase);
        var isImageChild = isSubImage || controlName.Contains("Image", StringComparison.OrdinalIgnoreCase);

        if (subBlock is null)
        {
            var templateCandidate = parent.PreviewTemplateBlock?.FindBlock(childKey);
            if (templateCandidate is not null)
            {
                subBlock = templateCandidate.DeepClone();
            }
            else
            {
                var defaultWide = isButtonChild || isSubImage
                    ? (IsPositiveDimensionRaw(parent.WideRaw) ? parent.WideRaw : (isButtonChild ? "120" : "50"))
                    : "16";
                var defaultTall = isButtonChild || isSubImage
                    ? (IsPositiveDimensionRaw(parent.TallRaw) ? parent.TallRaw : (isButtonChild ? "26" : "50"))
                    : "16";

                subBlock = new VdfBlockNode(childKey);
                subBlock.SetProperty("ControlName", controlName);
                subBlock.SetProperty("fieldName", childKey);
                subBlock.SetProperty("xpos", "0");
                subBlock.SetProperty("ypos", "0");
                subBlock.SetProperty("zpos", "1");
                subBlock.SetProperty("wide", defaultWide);
                subBlock.SetProperty("tall", defaultTall);
                subBlock.SetProperty("visible", "1");
                subBlock.SetProperty("enabled", "1");
                if (isImageChild)
                {
                    subBlock.SetProperty("scaleImage", "1");
                }

                if (isButtonChild)
                {
                    subBlock.SetProperty("paintbackground", "0");
                    subBlock.SetProperty("paintborder", "0");
                }

                configureDefaults?.Invoke(subBlock);

                if (isButtonChild)
                {
                    EnsureCompleteButtonSubBlockProperties(subBlock, parent);
                }
            }

            parent.SourceBlock.AddBlock(subBlock);
        }

        PopulateNestedChildren(
            _layoutResolver,
            parent,
            parent.SourceBlock,
            isTemplateOnly: false,
            useMinmode: screenDocument.IsMinmodeLayoutActive,
            depth: 0);
        PopulateSubElements(
            _layoutResolver,
            parent,
            parent.SourceBlock,
            useMinmode: screenDocument.IsMinmodeLayoutActive);

        var materialized = parent.NestedChildren.FirstOrDefault(c =>
            string.Equals(c.Id, childKey, StringComparison.OrdinalIgnoreCase));
        if (materialized is not null && isSubImage && subBlock.FindProperty("image") is null)
        {
            materialized.IsMaterializedByEditor = true;
        }

        return materialized;
    }

    public void SyncElementToVdf(HudScreenDocument screenDocument, HudVisualElement element)
    {
        if (element.IsGameMenuPreviewButton || (element.IsInheritedFromBase && !element.HasAnyUserEdits))
        {
            return;
        }

        VdfBlockNode? targetBlock;
        var wasCreatedOnSync = false;
        VdfBlockNode? parentBlockForChild = null;
        if (element.IsNestedChild && element.ParentContainerElement is { } parentContainer)
        {
            if (string.Equals(parentContainer.Id, "RankPanel", StringComparison.OrdinalIgnoreCase))
            {
                SyncRankPanelChildToVdf(screenDocument, parentContainer, element);
                return;
            }

            EnsureElementMaterialized(screenDocument, parentContainer);
            var parentBlock = parentContainer.SourceBlock;
            if (parentBlock is null)
            {
                return;
            }

            parentBlockForChild = parentBlock;
            if (string.Equals(parentContainer.Id, "EventPromo", StringComparison.OrdinalIgnoreCase) &&
                parentBlock.FindBlock("Background") is { } promoBgBlock &&
                promoBgBlock.FindBlock(element.Id) is { } promoInnerBlock)
            {
                parentBlockForChild = promoBgBlock;
                targetBlock = promoInnerBlock;
            }
            else
            {
                targetBlock = parentBlock.FindBlock(element.Id);
            }

            if (targetBlock is null)
            {
                wasCreatedOnSync = true;
                targetBlock = element.SourceBlock is not null
                    ? element.SourceBlock.DeepClone()
                    : new VdfBlockNode(element.Id);
                if (targetBlock.FindProperty("ControlName") is null)
                {
                    targetBlock.SetProperty("ControlName", string.IsNullOrWhiteSpace(element.ControlName) ? "EditablePanel" : element.ControlName);
                }

                if (targetBlock.FindProperty("fieldName") is null)
                {
                    targetBlock.SetProperty("fieldName", string.IsNullOrWhiteSpace(element.FieldName) ? element.Id : element.FieldName);
                }

                parentBlock.AddBlock(targetBlock);
            }

            element.SourceBlock = targetBlock;
            element.IsInheritedFromBase = false;
        }
        else
        {
            targetBlock = element.SourceBlock;
            if (targetBlock is null || element.IsInheritedFromBase)
            {
                var root = screenDocument.RootBlock;
                if (root is null)
                {
                    return;
                }

                targetBlock = root.FindBlock(element.Id);
                if (targetBlock is null)
                {
                    wasCreatedOnSync = true;
                    var cloneSource = element.PreviewTemplateBlock ?? element.BaseMergedBlock ?? element.SourceBlock;
                    targetBlock = cloneSource is not null
                        ? cloneSource.DeepClone()
                        : new VdfBlockNode(element.Id);
                    root.AddBlock(targetBlock);
                    if (targetBlock.FindProperty("ControlName") is null)
                    {
                        targetBlock.SetProperty("ControlName", string.IsNullOrWhiteSpace(element.ControlName) ? "EditablePanel" : element.ControlName);
                    }

                    if (targetBlock.FindProperty("fieldName") is null)
                    {
                        targetBlock.SetProperty("fieldName", string.IsNullOrWhiteSpace(element.FieldName) ? element.Id : element.FieldName);
                    }
                }

                element.SourceBlock = targetBlock;
                element.BaseMergedBlock = null;
                element.IsInheritedFromBase = false;
            }
            else if (element.IsAddedByEditor &&
                     !element.IsHudLayoutContainer &&
                     screenDocument.RootBlock is { } activeRoot &&
                     !ReferenceEquals(activeRoot, targetBlock) &&
                     !activeRoot.Blocks.Contains(targetBlock) &&
                     activeRoot.FindBlock(element.Id) is null)
            {
                activeRoot.AddBlock(targetBlock);
            }
        }

        var baseForDiff = !element.IsAddedByEditor && !wasCreatedOnSync
            ? element.BaseMergedBlock
            : null;

        if (!string.IsNullOrWhiteSpace(element.ControlName) &&
            targetBlock.FindProperty("ControlName") is null &&
            ShouldWriteOverrideProperty(targetBlock, baseForDiff, "ControlName", element.ControlName, "EditablePanel"))
        {
            targetBlock.SetProperty("ControlName", element.ControlName);
        }

        if (!string.IsNullOrWhiteSpace(element.FieldName) &&
            targetBlock.FindProperty("fieldName") is null &&
            ShouldWriteOverrideProperty(targetBlock, baseForDiff, "fieldName", element.FieldName, element.Id))
        {
            targetBlock.SetProperty("fieldName", element.FieldName);
        }

        targetBlock.DeduplicateUnconditionalProperty("fieldName");

        // Si es un control nativo ocultado/eliminado por el usuario, neutralizar reactivaciones C++ en TF2
        if (!element.IsNestedChild && !element.Visible && element.IsHiddenByUser && !element.IsAddedByEditor)
        {
            if (HudPreviewVisibilityPolicy.IsProtectedStructuralContainer(element))
            {
                // Nunca ocultar contenedores estructurales (como TopBar) que dejarían invisibles a botones hijos como FindAGameButton
                element.Visible = true;
                element.Enabled = true;
                element.IsHiddenByUser = false;
                targetBlock.RemoveProperty("tf2studio_hidden");
                targetBlock.RemoveProperty("tf2studio_restore_bounds");
            }
            else if (HudPreviewVisibilityPolicy.IsProtectedBackground(element))
            {
                if (targetBlock.FindProperty("tf2studio_restore_bounds") is null)
                {
                    var restoreBgBounds = string.Join(
                        "|",
                        element.XPosRaw,
                        element.YPosRaw,
                        element.WideRaw,
                        element.TallRaw,
                        element.Enabled ? "1" : "0",
                        Math.Clamp(element.Alpha, 0, 255).ToString(CultureInfo.InvariantCulture));
                    targetBlock.SetProperty("tf2studio_restore_bounds", restoreBgBounds);
                }

                // Ocultar únicamente la superficie de fondo sin colapsar xpos/wide/tall ni ocultar botones superpuestos
                targetBlock.SetProperty("tf2studio_hidden", "1");
                targetBlock.SetProperty("visible", "0");
                targetBlock.SetProperty("enabled", "0");
                targetBlock.SetProperty("alpha", "0");
                targetBlock.SetProperty("paintbackground", "0");
                return;
            }
            else
            {
                var isTopBarQuitButton =
                    string.Equals(element.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(element.Id, "QuitButton", StringComparison.OrdinalIgnoreCase);

                if (targetBlock.FindProperty("tf2studio_restore_bounds") is null || isTopBarQuitButton)
                {
                    var restoreBounds = string.Join(
                        "|",
                        element.XPosRaw,
                        element.YPosRaw,
                        element.WideRaw,
                        element.TallRaw,
                        element.Enabled ? "1" : "0",
                        Math.Clamp(element.Alpha, 0, 255).ToString(CultureInfo.InvariantCulture));
                    targetBlock.SetProperty("tf2studio_restore_bounds", restoreBounds);
                }

                var isModelPanel = element.ControlName.Contains("ModelPanel", StringComparison.OrdinalIgnoreCase);
                targetBlock.SetProperty("tf2studio_hidden", "1");
                // En TopBar, TF2 lee QuitButton.xpos para posicionar FindAGameButton incluso si QuitButton está oculto.
                targetBlock.SetProperty("xpos", isTopBarQuitButton ? element.XPosRaw : "9999");
                if (isTopBarQuitButton)
                {
                    targetBlock.SetProperty("ypos", element.YPosRaw);
                }
                else if (isModelPanel)
                {
                    targetBlock.SetProperty("ypos", "9999");
                }

                targetBlock.SetProperty("wide", isModelPanel ? "1" : "0");
                targetBlock.SetProperty("tall", isModelPanel ? "1" : "0");
                targetBlock.SetProperty("visible", "0");
                targetBlock.SetProperty("enabled", "0");
                targetBlock.SetProperty("alpha", "0");
                return;
            }
        }

        var wasHiddenMarker = targetBlock.FindProperty("tf2studio_hidden") is not null;
        targetBlock.RemoveProperty("tf2studio_hidden");
        targetBlock.RemoveProperty("tf2studio_restore_bounds");
        if (wasHiddenMarker && element.Visible && element.Alpha == 0 && !element.OpacityModifiedByUser)
        {
            element.Alpha = 255;
        }

        if (element.IsDamageAccountPanel)
        {
            SyncDamageAccountToVdf(targetBlock, element);
            return;
        }

        if (element.IsKillfeedPanel)
        {
            SyncKillfeedToVdf(targetBlock, element);
            return;
        }

        var prevXRaw = targetBlock.GetPropertyValue("xpos");
        var prevYRaw = targetBlock.GetPropertyValue("ypos");
        if (!string.Equals(prevXRaw, element.XPosRaw, StringComparison.Ordinal) ||
            !string.Equals(prevYRaw, element.YPosRaw, StringComparison.Ordinal))
        {
            var coordParentW = element.IsParentContainer || element.IsHudLayoutContainer
                ? _layoutResolver.CanvasWidth
                : element.ParentContainerWidth ?? _layoutResolver.CanvasWidth;
            var coordParentH = element.IsParentContainer || element.IsHudLayoutContainer
                ? _layoutResolver.CanvasHeight
                : element.ParentContainerHeight ?? _layoutResolver.CanvasHeight;

            var prevW = _layoutResolver.ResolveSize(targetBlock.GetPropertyValue("wide"), coordParentW, element.CanvasWidth);
            var prevH = _layoutResolver.ResolveSize(targetBlock.GetPropertyValue("tall"), coordParentH, element.CanvasHeight);
            var prevX = _layoutResolver.ResolveCoordinate(prevXRaw, coordParentW, prevW);
            var prevY = _layoutResolver.ResolveCoordinate(prevYRaw, coordParentH, prevH);
            if (string.Equals(element.Id, "TopBar", StringComparison.OrdinalIgnoreCase) &&
                screenDocument.RootBlock?.FindBlock("MMDashboard") is { } mmSyncBlock)
            {
                var mmOffsetY = _layoutResolver.ResolveCoordinate(
                    mmSyncBlock.GetPropertyValue("ypos"),
                    _layoutResolver.CanvasHeight,
                    element.CanvasHeight);
                if (mmOffsetY > 0)
                {
                    prevY += mmOffsetY;
                }
            }

            var nextX = _layoutResolver.ResolveCoordinate(element.XPosRaw, coordParentW, element.CanvasWidth);
            var nextY = _layoutResolver.ResolveCoordinate(element.YPosRaw, coordParentH, element.CanvasHeight);

            var allowMinmodeRelative = HudAnchorCalculator.CanChildUseRelativeAnchors(
                element,
                _layoutResolver.CanvasWidth,
                _layoutResolver.CanvasHeight);

            ShiftExistingMinmodeCoordinates(
                targetBlock,
                nextX - prevX,
                nextY - prevY,
                coordParentW,
                coordParentH,
                element.CanvasWidth,
                element.CanvasHeight,
                allowRelativeTokens: allowMinmodeRelative);
        }

        ClearAnchoringOnManualMove(targetBlock, element, prevXRaw, prevYRaw);

        var allowRelative = HudAnchorCalculator.CanChildUseRelativeAnchors(
            element,
            _layoutResolver.CanvasWidth,
            _layoutResolver.CanvasHeight);
        if (!allowRelative && !element.IsHiddenByUser)
        {
            var coordParentW = element.ParentContainerWidth ?? _layoutResolver.CanvasWidth;
            var coordParentH = element.ParentContainerHeight ?? _layoutResolver.CanvasHeight;

            if (HudAnchorCalculator.UsesRelativeVguiToken(element.XPosRaw))
            {
                element.XPosRaw = _layoutResolver.ToVguiCoordinate(
                    element.CanvasX - element.ParentOffsetX,
                    coordParentW,
                    element.CanvasWidth,
                    element.XPosRaw,
                    autoAnchorByZone: false,
                    isHorizontal: true,
                    allowRelativeTokens: false);
            }

            if (HudAnchorCalculator.UsesRelativeVguiToken(element.YPosRaw))
            {
                element.YPosRaw = _layoutResolver.ToVguiCoordinate(
                    element.CanvasY - element.ParentOffsetY,
                    coordParentH,
                    element.CanvasHeight,
                    element.YPosRaw,
                    autoAnchorByZone: false,
                    isHorizontal: false,
                    allowRelativeTokens: false);
            }

            if (HudAnchorCalculator.UsesRelativeVguiToken(element.WideRaw))
            {
                element.WideRaw = _layoutResolver.ToVguiSize(element.CanvasWidth, coordParentW, previousRaw: null);
            }

            if (HudAnchorCalculator.UsesRelativeVguiToken(element.TallRaw))
            {
                element.TallRaw = _layoutResolver.ToVguiSize(element.CanvasHeight, coordParentH, previousRaw: null);
            }

            if (element.MinmodeBoundsModifiedByUser)
            {
                if (HudAnchorCalculator.UsesRelativeVguiToken(element.XPosMinmodeRaw))
                {
                    var minX = _layoutResolver.ResolveCoordinate(element.XPosMinmodeRaw, coordParentW, element.CanvasWidth);
                    element.XPosMinmodeRaw = _layoutResolver.ToVguiCoordinate(
                        minX, coordParentW, element.CanvasWidth, element.XPosMinmodeRaw,
                        autoAnchorByZone: false, isHorizontal: true, allowRelativeTokens: false);
                }

                if (HudAnchorCalculator.UsesRelativeVguiToken(element.YPosMinmodeRaw))
                {
                    var minY = _layoutResolver.ResolveCoordinate(element.YPosMinmodeRaw, coordParentH, element.CanvasHeight);
                    element.YPosMinmodeRaw = _layoutResolver.ToVguiCoordinate(
                        minY, coordParentH, element.CanvasHeight, element.YPosMinmodeRaw,
                        autoAnchorByZone: false, isHorizontal: false, allowRelativeTokens: false);
                }

                if (HudAnchorCalculator.UsesRelativeVguiToken(element.WideMinmodeRaw))
                {
                    var minW = _layoutResolver.ResolveSize(element.WideMinmodeRaw, coordParentW, element.CanvasWidth);
                    element.WideMinmodeRaw = _layoutResolver.ToVguiSize(minW, coordParentW, previousRaw: null);
                }

                if (HudAnchorCalculator.UsesRelativeVguiToken(element.TallMinmodeRaw))
                {
                    var minH = _layoutResolver.ResolveSize(element.TallMinmodeRaw, coordParentH, element.CanvasHeight);
                    element.TallMinmodeRaw = _layoutResolver.ToVguiSize(minH, coordParentH, previousRaw: null);
                }
            }
        }

        if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "xpos", element.XPosRaw, "0"))
        {
            targetBlock.SetProperty("xpos", element.XPosRaw);
        }

        if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "ypos", element.YPosRaw, "0"))
        {
            targetBlock.SetProperty("ypos", element.YPosRaw);
        }

        if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "wide", element.WideRaw, "80"))
        {
            targetBlock.SetProperty("wide", element.WideRaw);
            if (element.BoundsModifiedByUser && !element.IsHiddenByUser)
            {
                SyncWindowsConditionalBoundsOverride(targetBlock, "wide", element.WideRaw);
            }
        }

        if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "tall", element.TallRaw, "32"))
        {
            targetBlock.SetProperty("tall", element.TallRaw);
            if (element.BoundsModifiedByUser && !element.IsHiddenByUser)
            {
                SyncWindowsConditionalBoundsOverride(targetBlock, "tall", element.TallRaw);
            }
        }

        if (element.PinToSiblingModifiedByUser)
        {
            if (!string.IsNullOrWhiteSpace(element.PinToSibling))
            {
                targetBlock.SetProperty("pin_to_sibling", element.PinToSibling.Trim());
                if (!string.IsNullOrWhiteSpace(element.PinToSiblingCorner))
                {
                    targetBlock.SetProperty("pin_to_sibling_corner", element.PinToSiblingCorner.Trim());
                }
                else
                {
                    targetBlock.RemoveProperty("pin_to_sibling_corner");
                }

                if (!string.IsNullOrWhiteSpace(element.PinCornerToSibling))
                {
                    targetBlock.SetProperty("pin_corner_to_sibling", element.PinCornerToSibling.Trim());
                }
                else
                {
                    targetBlock.RemoveProperty("pin_corner_to_sibling");
                }
            }
            else
            {
                targetBlock.RemoveProperty("pin_to_sibling");
                targetBlock.RemoveProperty("pin_to_sibling_corner");
                targetBlock.RemoveProperty("pin_corner_to_sibling");
                targetBlock.RemoveProperty("pin_corner");
            }
        }
        if (element.MinmodeBoundsModifiedByUser)
        {
            if (!string.IsNullOrWhiteSpace(element.XPosMinmodeRaw))
            {
                targetBlock.SetProperty("xpos_minmode", element.XPosMinmodeRaw);
            }

            if (!string.IsNullOrWhiteSpace(element.YPosMinmodeRaw))
            {
                targetBlock.SetProperty("ypos_minmode", element.YPosMinmodeRaw);
            }

            if (!string.IsNullOrWhiteSpace(element.WideMinmodeRaw))
            {
                targetBlock.SetProperty("wide_minmode", element.WideMinmodeRaw);
            }

            if (!string.IsNullOrWhiteSpace(element.TallMinmodeRaw))
            {
                targetBlock.SetProperty("tall_minmode", element.TallMinmodeRaw);
            }
        }

        var isButtonControl = element.ControlName.Contains("Button", StringComparison.OrdinalIgnoreCase);
        var isSubButton = element.IsNestedChild &&
                          (string.Equals(element.Id, "SubButton", StringComparison.OrdinalIgnoreCase) || isButtonControl);

        if (isSubButton && element.Visible)
        {
            if (!IsPositiveDimensionRaw(targetBlock.GetPropertyValue("wide")))
            {
                var parentWide = element.ParentContainerElement?.WideRaw;
                var safeWide = IsPositiveDimensionRaw(parentWide) ? parentWide! : "120";
                targetBlock.SetProperty("wide", safeWide);
                element.WideRaw = safeWide;
            }

            if (!IsPositiveDimensionRaw(targetBlock.GetPropertyValue("tall")))
            {
                var parentTall = element.ParentContainerElement?.TallRaw;
                var safeTall = IsPositiveDimensionRaw(parentTall) ? parentTall! : "26";
                targetBlock.SetProperty("tall", safeTall);
                element.TallRaw = safeTall;
            }
        }

        if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "visible", element.Visible ? "1" : "0", "1"))
        {
            targetBlock.SetProperty("visible", element.Visible ? "1" : "0");
        }

        if (isSubButton || element.IsAddedByEditor || targetBlock.FindProperty("enabled") is not null || !element.Enabled)
        {
            if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "enabled", element.Enabled ? "1" : "0", "1"))
            {
                targetBlock.SetProperty("enabled", element.Enabled ? "1" : "0");
            }
        }

        if (element.IsAddedByEditor || targetBlock.FindProperty("zpos") is not null || element.ZPos != 0)
        {
            var zposStr = element.ZPos.ToString(CultureInfo.InvariantCulture);
            if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "zpos", zposStr, "0"))
            {
                targetBlock.SetProperty("zpos", zposStr);
            }
        }

        var normalizedFg = NormalizeVdfColorValue(element.FgColorRaw);
        if (normalizedFg is not null && !element.ButtonStatesModifiedByUser &&
            ShouldWriteOverrideProperty(targetBlock, baseForDiff, "fgcolor_override", normalizedFg, null, "fgcolor", "defaultFgColor_override"))
        {
            var hasExistingFg = targetBlock.FindProperty("fgcolor") is not null;
            var hasExistingFgOverride = targetBlock.FindProperty("fgcolor_override") is not null;
            if (hasExistingFg)
            {
                targetBlock.SetProperty("fgcolor", normalizedFg);
            }

            // En controles nativos con "fgcolor" (como PlayerStatusHealthValue o AmmoInClip),
            // evitar inyectar un "fgcolor_override" nuevo que bloquee Animate ... FgColor en Source VGUI2.
            if (hasExistingFgOverride || !hasExistingFg || element.Kind == HudElementKind.ActionButton)
            {
                targetBlock.SetProperty("fgcolor_override", normalizedFg);
            }

            if (targetBlock.FindProperty("defaultFgColor_override") is not null ||
                element.Kind == HudElementKind.ActionButton)
            {
                targetBlock.SetProperty("defaultFgColor_override", normalizedFg);
            }

            if (element.Kind == HudElementKind.ActionButton)
            {
                targetBlock.SetProperty("armedFgColor_override", normalizedFg);
                targetBlock.SetProperty("depressedFgColor_override", normalizedFg);
            }
        }

        if (element.Kind == HudElementKind.ActionButton)
        {
            var defaultBg = NormalizeVdfColorValue(element.DefaultBgColorRaw ?? element.BgColorRaw) ?? "46 43 42 230";
            var armedBg = NormalizeVdfColorValue(element.ArmedBgColorRaw) ?? defaultBg;
            var depressedBg = NormalizeVdfColorValue(element.DepressedBgColorRaw) ?? defaultBg;
            var defaultFg = NormalizeVdfColorValue(element.DefaultFgColorRaw ?? element.FgColorRaw);
            var armedFg = NormalizeVdfColorValue(element.ArmedFgColorRaw) ?? defaultFg;
            var depressedFg = NormalizeVdfColorValue(element.DepressedFgColorRaw) ?? defaultFg;

            var hasActionSubImage = element.NestedChildren.Any(c =>
                string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(c.Image));
            var hasActionImage = hasActionSubImage || !string.IsNullOrWhiteSpace(element.Image);
            var effectiveActionControl = hasActionImage ? "CExImageButton" : "CExButton";
            element.ControlName = effectiveActionControl;
            targetBlock.SetProperty("ControlName", effectiveActionControl);
            targetBlock.SetProperty("paintbackground", element.PaintBackground == false ? "0" : "1");
            targetBlock.SetProperty("bgcolor_override", defaultBg);
            targetBlock.SetProperty("defaultBgColor_override", defaultBg);
            targetBlock.SetProperty("armedBgColor_override", armedBg);
            targetBlock.SetProperty("depressedBgColor_override", depressedBg);
            SetOrClearOptionalProperty(targetBlock, "defaultFgColor_override", defaultFg);
            SetOrClearOptionalProperty(targetBlock, "armedFgColor_override", armedFg);
            SetOrClearOptionalProperty(targetBlock, "depressedFgColor_override", depressedFg);
            var effectivePaintType = string.IsNullOrWhiteSpace(element.PaintBackgroundTypeRaw) && element.PaintBackground != false
                ? "0"
                : element.PaintBackgroundTypeRaw;
            SetOrClearOptionalProperty(targetBlock, "PaintBackgroundType", effectivePaintType);
            if (targetBlock.FindProperty("textAlignment") is null)
            {
                targetBlock.SetProperty("textAlignment", "center");
            }

            if (targetBlock.FindProperty("sound_depressed") is null)
            {
                targetBlock.SetProperty("sound_depressed", "UI/buttonclick.wav");
            }

            if (targetBlock.FindProperty("sound_released") is null)
            {
                targetBlock.SetProperty("sound_released", "UI/buttonclickrelease.wav");
            }

            targetBlock.SetProperty("tf2studio_shape", "action_button");
        }
        else if (element.Kind == HudElementKind.Rectangle)
        {
            var bgValue = NormalizeVdfColorValue(element.BgColorRaw ?? element.FillColorRaw) ?? "59 130 246 255";
            targetBlock.SetProperty("ControlName", "Panel");
            targetBlock.SetProperty("PaintBackgroundType", string.IsNullOrWhiteSpace(element.PaintBackgroundTypeRaw) ? "0" : element.PaintBackgroundTypeRaw);
            targetBlock.SetProperty("paintbackground", "1");
            targetBlock.SetProperty("bgcolor_override", bgValue);
            targetBlock.RemoveProperty("fillcolor");
            targetBlock.SetProperty("tf2studio_shape", "rectangle");
        }
        else if (element.Kind == HudElementKind.Circle)
        {
            var fillValue = NormalizeVdfColorValue(element.FillColorRaw ?? element.BgColorRaw) ?? "220 38 38 255";
            targetBlock.SetProperty("PaintBackgroundType", "2");
            targetBlock.SetProperty("paintbackground", "1");
            targetBlock.SetProperty("fillcolor", fillValue);
            targetBlock.SetProperty("bgcolor_override", NormalizeVdfColorValue(element.BgColorRaw) ?? fillValue);
        }
        else
        {
            var normalizedBg = NormalizeVdfColorValue(element.BgColorRaw);
            var normalizedDefaultBg = NormalizeVdfColorValue(element.DefaultBgColorRaw);
            var normalizedArmedBg = NormalizeVdfColorValue(element.ArmedBgColorRaw);
            var normalizedDepressedBg = NormalizeVdfColorValue(element.DepressedBgColorRaw);
            var normalizedDefaultFg = NormalizeVdfColorValue(element.DefaultFgColorRaw);
            var normalizedArmedFg = NormalizeVdfColorValue(element.ArmedFgColorRaw);
            var normalizedDepressedFg = NormalizeVdfColorValue(element.DepressedFgColorRaw);
            var normalizedFill = NormalizeVdfColorValue(element.FillColorRaw);

            var hasExistingBg = targetBlock.FindProperty("bgcolor_override") is not null ||
                                targetBlock.FindProperty("bgcolor") is not null ||
                                targetBlock.FindProperty("defaultBgColor_override") is not null;
            var hasExistingFill = targetBlock.FindProperty("fillcolor") is not null;
            var isImagePanelFillOnly = string.Equals(element.ControlName, "ImagePanel", StringComparison.OrdinalIgnoreCase) &&
                                       hasExistingFill &&
                                       !hasExistingBg;

            if (!element.ButtonStatesModifiedByUser &&
                normalizedBg is not null &&
                (element.BgColorModifiedByUser || hasExistingBg || element.IsAddedByEditor))
            {
                if (isImagePanelFillOnly)
                {
                    var effectiveFill = normalizedFill ?? normalizedBg;
                    targetBlock.SetProperty("fillcolor", effectiveFill);
                    element.FillColorRaw = effectiveFill;
                }
                else
                {
                    targetBlock.SetProperty("bgcolor_override", normalizedBg);

                    if (targetBlock.FindProperty("defaultBgColor_override") is not null ||
                        (isButtonControl && element.BgColorModifiedByUser))
                    {
                        targetBlock.SetProperty("defaultBgColor_override", normalizedDefaultBg ?? normalizedBg);
                        if (isButtonControl && normalizedDefaultBg is null)
                        {
                            element.DefaultBgColorRaw = normalizedBg;
                            normalizedDefaultBg = normalizedBg;
                        }
                    }

                    if (targetBlock.FindProperty("infocus_bgcolor_override") is not null)
                    {
                        targetBlock.SetProperty("infocus_bgcolor_override", normalizedBg);
                    }

                    if (targetBlock.FindProperty("outoffocus_bgcolor_override") is not null)
                    {
                        targetBlock.SetProperty("outoffocus_bgcolor_override", normalizedBg);
                    }

                    if (hasExistingFill && (normalizedFill is null || element.BgColorModifiedByUser))
                    {
                        var effectiveFill = normalizedFill ?? normalizedBg;
                        targetBlock.SetProperty("fillcolor", effectiveFill);
                        element.FillColorRaw = effectiveFill;
                    }

                    if (element.BgColorModifiedByUser && HasNonTransparentColorValue(normalizedBg))
                    {
                        element.PaintBackground = true;
                        targetBlock.SetProperty("paintbackground", "1");
                    }
                }
            }

            if (isButtonControl && (element.ButtonStatesModifiedByUser || element.BgColorModifiedByUser))
            {
                var bgStateChangedByUser =
                    !string.Equals(targetBlock.GetPropertyValue("defaultBgColor_override"), normalizedDefaultBg, StringComparison.Ordinal) ||
                    !string.Equals(targetBlock.GetPropertyValue("armedBgColor_override"), normalizedArmedBg, StringComparison.Ordinal) ||
                    !string.Equals(targetBlock.GetPropertyValue("depressedBgColor_override"), normalizedDepressedBg, StringComparison.Ordinal);

                if (element.ButtonStatesModifiedByUser)
                {
                    SetOrClearOptionalProperty(targetBlock, "defaultBgColor_override", normalizedDefaultBg);
                    SetOrClearOptionalProperty(targetBlock, "armedBgColor_override", normalizedArmedBg);
                    SetOrClearOptionalProperty(targetBlock, "depressedBgColor_override", normalizedDepressedBg);
                    SetOrClearOptionalProperty(targetBlock, "defaultFgColor_override", normalizedDefaultFg);
                    SetOrClearOptionalProperty(targetBlock, "armedFgColor_override", normalizedArmedFg);
                    SetOrClearOptionalProperty(targetBlock, "depressedFgColor_override", normalizedDepressedFg);

                    if (normalizedDefaultFg is not null && targetBlock.FindProperty("fgcolor_override") is not null)
                    {
                        targetBlock.SetProperty("fgcolor_override", normalizedDefaultFg);
                    }

                    if (normalizedDefaultBg is not null &&
                        (targetBlock.FindProperty("bgcolor_override") is not null || HasNonTransparentColorValue(normalizedDefaultBg)))
                    {
                        targetBlock.SetProperty("bgcolor_override", normalizedDefaultBg);
                    }
                }

                var hasVisibleButtonBg =
                    HasNonTransparentColorValue(normalizedDefaultBg) ||
                    HasNonTransparentColorValue(normalizedArmedBg) ||
                    HasNonTransparentColorValue(normalizedDepressedBg) ||
                    (element.BgColorModifiedByUser && HasNonTransparentColorValue(normalizedBg));

                if (((bgStateChangedByUser || element.BgColorModifiedByUser) && hasVisibleButtonBg) ||
                    element.PaintBackground == true)
                {
                    element.PaintBackground = true;
                    targetBlock.SetProperty("paintbackground", "1");

                    if (string.IsNullOrWhiteSpace(element.PaintBackgroundTypeRaw))
                    {
                        element.PaintBackgroundTypeRaw = "0";
                    }

                    if (HasNonTransparentColorValue(normalizedDefaultBg ?? (element.BgColorModifiedByUser ? normalizedBg : null)) &&
                        !element.BorderModifiedByUser)
                    {
                        var existingDefaultBorder = element.BorderDefaultName ?? targetBlock.GetPropertyValue("border_default");
                        if (IsCoveringButtonBorder(existingDefaultBorder))
                        {
                            element.BorderDefaultName = "NoBorder";
                            targetBlock.SetProperty("border_default", "NoBorder");
                        }

                        var existingArmedBorder = element.BorderArmedName ?? targetBlock.GetPropertyValue("border_armed");
                        if (HasNonTransparentColorValue(normalizedArmedBg) && IsCoveringButtonBorder(existingArmedBorder))
                        {
                            element.BorderArmedName = "NoBorder";
                            targetBlock.SetProperty("border_armed", "NoBorder");
                        }

                        var existingBorder = element.BorderName ?? targetBlock.GetPropertyValue("border");
                        if (targetBlock.FindProperty("border") is not null && IsCoveringButtonBorder(existingBorder))
                        {
                            element.BorderName = "NoBorder";
                            targetBlock.SetProperty("border", "NoBorder");
                        }

                        var finalDefaultBorder = element.BorderDefaultName ?? targetBlock.GetPropertyValue("border_default");
                        var finalArmedBorder = element.BorderArmedName ?? targetBlock.GetPropertyValue("border_armed");
                        if ((string.IsNullOrWhiteSpace(finalDefaultBorder) || string.Equals(finalDefaultBorder, "NoBorder", StringComparison.OrdinalIgnoreCase)) &&
                            (string.IsNullOrWhiteSpace(finalArmedBorder) || string.Equals(finalArmedBorder, "NoBorder", StringComparison.OrdinalIgnoreCase)))
                        {
                            element.PaintBorder = false;
                            targetBlock.SetProperty("paintborder", "0");
                        }
                    }
                }
                else if (element.PaintBackground == false)
                {
                    targetBlock.SetProperty("paintbackground", "0");
                }
            }

            if (element.ButtonStatesModifiedByUser ||
                element.BgColorModifiedByUser ||
                targetBlock.FindProperty("PaintBackgroundType") is not null)
            {
                SetOrClearOptionalProperty(targetBlock, "PaintBackgroundType", element.PaintBackgroundTypeRaw);
            }

        if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "fillcolor", normalizedFill))
        {
            SetOrClearOptionalProperty(targetBlock, "fillcolor", normalizedFill);
        }
        }

        if (string.Equals(element.Id, "EventPromo", StringComparison.OrdinalIgnoreCase) &&
            targetBlock.FindBlock("Background") is { } eventPromoBg)
        {
            if (element.BorderModifiedByUser && !string.IsNullOrWhiteSpace(element.BorderName))
            {
                eventPromoBg.SetProperty("border", element.BorderName);
            }

            if (element.PaintBorder.HasValue)
            {
                eventPromoBg.SetProperty("paintborder", element.PaintBorder.Value ? "1" : "0");
            }

            if (element.BgColorModifiedByUser && NormalizeVdfColorValue(element.BgColorRaw) is { } promoBgColor)
            {
                eventPromoBg.SetProperty("bgcolor_override", promoBgColor);
            }
        }

        if (element.BorderModifiedByUser || element.ButtonStatesModifiedByUser)
        {
            var isButton = element.ControlName.Contains("Button", StringComparison.OrdinalIgnoreCase);
            if (element.PaintBorder == false)
            {
                targetBlock.SetProperty("paintborder", "0");
                targetBlock.SetProperty("border", "NoBorder");
                if (isButton || targetBlock.FindProperty("border_default") is not null)
                {
                    targetBlock.SetProperty("border_default", "NoBorder");
                }

                if (isButton || targetBlock.FindProperty("border_armed") is not null)
                {
                    targetBlock.SetProperty("border_armed", "NoBorder");
                }
            }
            else if (isButton && (element.BorderDefaultName is not null || element.BorderArmedName is not null))
            {
                if (!string.IsNullOrWhiteSpace(element.BorderDefaultName) || !string.IsNullOrWhiteSpace(element.BorderArmedName))
                {
                    targetBlock.SetProperty("paintborder", "1");
                }

                SetOrClearOptionalProperty(targetBlock, "border", element.BorderName ?? element.BorderDefaultName);
                SetOrClearOptionalProperty(targetBlock, "border_default", element.BorderDefaultName);
                SetOrClearOptionalProperty(targetBlock, "border_armed", element.BorderArmedName);
            }
            else if (!string.IsNullOrWhiteSpace(element.BorderName))
            {
                targetBlock.SetProperty("paintborder", "1");
                targetBlock.SetProperty("border", element.BorderName);
                if (isButton || targetBlock.FindProperty("border_default") is not null)
                {
                    targetBlock.SetProperty("border_default", element.BorderName);
                }

                if (isButton || targetBlock.FindProperty("border_armed") is not null)
                {
                    targetBlock.SetProperty("border_armed", element.BorderName);
                }
            }
        }

        if (isSubButton)
        {
            if (targetBlock.FindProperty("paintbackground") is null)
            {
                targetBlock.SetProperty("paintbackground", element.PaintBackground == true ? "1" : "0");
            }

            if (targetBlock.FindProperty("paintborder") is null)
            {
                var hasActiveBorder = element.PaintBorder == true ||
                    (!string.IsNullOrWhiteSpace(element.BorderDefaultName) &&
                     !string.Equals(element.BorderDefaultName, "NoBorder", StringComparison.OrdinalIgnoreCase));
                targetBlock.SetProperty("paintborder", hasActiveBorder ? "1" : "0");
            }
        }

        if (element.ButtonStatesModifiedByUser || element.ImageModifiedByUser)
        {
            var isButton = element.Kind == HudElementKind.ActionButton ||
                           element.ControlName.Contains("Button", StringComparison.OrdinalIgnoreCase);
            var drawColorKey = targetBlock.FindProperty("drawColor") is not null
                ? "drawColor"
                : isButton
                    ? "image_drawcolor"
                    : "drawColor";
            SetOrClearOptionalProperty(targetBlock, drawColorKey, NormalizeVdfColorValue(element.ImageDrawColorRaw));

            if (isButton || targetBlock.FindProperty("image_armedcolor") is not null)
            {
                SetOrClearOptionalProperty(targetBlock, "image_armedcolor", NormalizeVdfColorValue(element.ImageArmedColorRaw));
            }
        }

        if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "font", element.Font))
        {
            SetOrClearOptionalProperty(targetBlock, "font", element.Font);
        }

        if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "labelText", element.LabelText))
        {
            SetOrClearOptionalProperty(targetBlock, "labelText", element.LabelText);
        }

        if (element.Kind == HudElementKind.ActionButton)
        {
            element.CommandRaw = Tf2MenuActionCatalog.NormalizeCommand(element.CommandRaw);
        }

        if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "Command", element.CommandRaw))
        {
            SetOrClearOptionalProperty(targetBlock, "Command", element.CommandRaw);
        }

        if (element.Kind == HudElementKind.Text &&
            targetBlock.FindProperty("textAlignment") is null &&
            baseForDiff?.GetPropertyValue("textAlignment") is null)
        {
            targetBlock.SetProperty("textAlignment", "center");
        }

        if (element.IsNestedChild &&
            string.Equals(element.Id, "SubImage", StringComparison.OrdinalIgnoreCase))
        {
            var effectiveSubImage = element.ImageModifiedByUser
                ? element.Image
                : (element.Image ?? targetBlock.GetPropertyValue("image"));
            if (string.IsNullOrWhiteSpace(effectiveSubImage) &&
                (wasCreatedOnSync || element.IsMaterializedByEditor || element.IsAddedByEditor || element.ImageModifiedByUser))
            {
                parentBlockForChild?.Children.Remove(targetBlock);
                return;
            }
        }

        if (element.ImageModifiedByUser && element.Image is null)
        {
            targetBlock.RemoveProperty("image");
        }
        else if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "image", element.Image))
        {
            SetOrClearOptionalProperty(targetBlock, "image", element.Image);
            if (element.ImageModifiedByUser && !string.IsNullOrWhiteSpace(element.Image))
            {
                SyncImageButtonStateKeys(targetBlock, element.Image);
            }
        }
        else if (element.ImageModifiedByUser && !string.IsNullOrWhiteSpace(element.Image))
        {
            SyncImageButtonStateKeys(targetBlock, element.Image);
        }

        if (string.Equals(element.Id, "Background", StringComparison.OrdinalIgnoreCase) &&
            element.Visible &&
            !string.IsNullOrWhiteSpace(element.Image))
        {
            targetBlock.SetProperty("visible", "1");
            targetBlock.SetProperty("enabled", "1");
            foreach (var seasonalBlock in targetBlock.Blocks)
            {
                if (seasonalBlock.Key.StartsWith("if_halloween", StringComparison.OrdinalIgnoreCase) ||
                    seasonalBlock.Key.StartsWith("if_christmas", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(seasonalBlock.Key, "if_fullmoon", StringComparison.OrdinalIgnoreCase))
                {
                    seasonalBlock.SetProperty("image", element.Image);
                }
            }
        }

        if (element.IsNestedChild &&
            string.Equals(element.Id, "SubImage", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(element.Image))
        {
            targetBlock.SetProperty("visible", element.Visible ? "1" : "0");
            targetBlock.SetProperty("enabled", element.Enabled ? "1" : "0");
            if (element.ParentContainerElement?.SourceBlock is { } parentButtonBlock &&
                (element.ImageModifiedByUser ||
                 element.Image.Contains("replay/thumbnails/", StringComparison.OrdinalIgnoreCase)))
            {
                SyncImageButtonStateProperties(parentButtonBlock, element.Image, element.ScaleImage, element.ScaleImageModifiedByUser);
            }
        }

        if (element.ScaleImageModifiedByUser ||
            element.ScaleImage ||
            element.Kind is HudElementKind.Image or HudElementKind.Gif)
        {
            var scaleValue = element.ScaleImage ? "1" : "0";
            if (ShouldWriteOverrideProperty(targetBlock, baseForDiff, "scaleImage", scaleValue, "0") ||
                element.ScaleImageModifiedByUser)
            {
                targetBlock.SetProperty("scaleImage", scaleValue);
            }
        }

        var isImagePanelControl =
            string.Equals(element.ControlName, "ImagePanel", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(element.ControlName, "CTFImagePanel", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(element.ControlName, "ScalableImagePanel", StringComparison.OrdinalIgnoreCase) ||
            element.Kind is HudElementKind.Image or HudElementKind.Gif ||
            (element.IsNestedChild && string.Equals(element.Id, "SubImage", StringComparison.OrdinalIgnoreCase));

        // En Source VGUI2, ImagePanel dibuja su textura (m_pImage) dentro de PaintBackground().
        // Fijar "paintbackground" "0" en un ImagePanel/SubImage oculta por completo la imagen en TF2;
        // la transparencia se logra desde el VMT ($translucent/$vertexalpha) omitiendo o dejando transparente fillcolor/bgcolor_override.
        if (isImagePanelControl && !string.IsNullOrWhiteSpace(element.Image))
        {
            if (string.Equals(targetBlock.GetPropertyValue("paintbackground"), "0", StringComparison.OrdinalIgnoreCase) &&
                !element.BgColorModifiedByUser &&
                element.PaintBackground != true)
            {
                targetBlock.RemoveProperty("paintbackground");
            }

            if (element.PaintBackground == false && !element.BgColorModifiedByUser)
            {
                element.PaintBackground = null;
            }
        }

        var clampedAlpha = Math.Clamp(element.Alpha, 0, 255);
        if (clampedAlpha == 0 &&
            element.Visible &&
            !element.OpacityModifiedByUser &&
            (element.IsAddedByEditor || targetBlock.FindProperty("alpha") is null))
        {
            clampedAlpha = 255;
            element.Alpha = 255;
        }

        if (clampedAlpha < 255 ||
            targetBlock.FindProperty("alpha") is not null ||
            element.Kind is HudElementKind.Rectangle or HudElementKind.Circle)
        {
            targetBlock.SetProperty("alpha", clampedAlpha.ToString(CultureInfo.InvariantCulture));
        }

        if (element.Kind == HudElementKind.Circle)
        {
            targetBlock.SetProperty("tf2studio_shape", "circle");
        }
        else if (element.Kind == HudElementKind.Gif)
        {
            targetBlock.SetProperty("tf2studio_shape", "gif");
        }

        if ((string.Equals(element.Id, "TopBar", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(element.Id, "MMDashboard", StringComparison.OrdinalIgnoreCase)) &&
            screenDocument.Elements.FirstOrDefault(e =>
                e.IsParentContainer && string.Equals(e.Id, "TopBar", StringComparison.OrdinalIgnoreCase)) is { } syncedTopBar &&
            (syncedTopBar.SourceBlock ?? screenDocument.RootBlock?.FindBlock("TopBar")) is { } syncedTopBarBlock)
        {
            SyncMatchmakingDashboardBounds(screenDocument, syncedTopBar, syncedTopBarBlock);
        }

        if (string.Equals(element.Id, "RankPanel", StringComparison.OrdinalIgnoreCase))
        {
            SyncPvpRankContainerStateToVdf(screenDocument, element);
        }

        foreach (var child in element.NestedChildren)
        {
            if (child.IsMaterializedByEditor &&
                string.Equals(child.Id, "SubImage", StringComparison.OrdinalIgnoreCase) &&
                string.IsNullOrWhiteSpace(child.Image))
            {
                if (targetBlock.FindBlock("SubImage") is { } emptySubImageBlock &&
                    string.IsNullOrWhiteSpace(emptySubImageBlock.GetPropertyValue("image")))
                {
                    targetBlock.Children.Remove(emptySubImageBlock);
                }

                continue;
            }

            if (child.HasAnyUserEdits)
            {
                SyncElementToVdf(screenDocument, child);
            }
        }

        if (HudImageFitCalculator.IsImageCapableButton(element))
        {
            var subImage = element.NestedChildren.FirstOrDefault(c =>
                string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase));
            var buttonImage = subImage is { ImageModifiedByUser: true } && !string.IsNullOrWhiteSpace(subImage.Image)
                ? subImage.Image
                : (element.ImageModifiedByUser && !string.IsNullOrWhiteSpace(element.Image)
                    ? element.Image
                    : (!string.IsNullOrWhiteSpace(subImage?.Image)
                        ? subImage.Image
                        : (!string.IsNullOrWhiteSpace(element.Image) ? element.Image : null)));

            if (subImage is null &&
                element.Kind == HudElementKind.ActionButton &&
                !string.IsNullOrWhiteSpace(buttonImage))
            {
                var subBlock = targetBlock.FindBlock("SubImage");
                if (subBlock is null)
                {
                    subBlock = new VdfBlockNode("SubImage");
                    targetBlock.AddBlock(subBlock);
                }

                var fillW = IsPositiveDimensionRaw(element.WideRaw)
                    ? element.WideRaw!
                    : Math.Max(10, (int)Math.Round(element.CanvasWidth)).ToString(CultureInfo.InvariantCulture);
                var fillH = IsPositiveDimensionRaw(element.TallRaw)
                    ? element.TallRaw!
                    : Math.Max(10, (int)Math.Round(element.CanvasHeight)).ToString(CultureInfo.InvariantCulture);
                var autoScale = element.ScaleImageModifiedByUser ? (element.ScaleImage ? "1" : "0") : "1";

                subBlock.SetProperty("ControlName", "ImagePanel");
                subBlock.SetProperty("fieldName", "SubImage");
                subBlock.SetProperty("xpos", "0");
                subBlock.SetProperty("ypos", "0");
                subBlock.SetProperty("zpos", "1");
                subBlock.SetProperty("wide", fillW);
                subBlock.SetProperty("tall", fillH);
                subBlock.SetProperty("visible", "1");
                subBlock.SetProperty("enabled", "1");
                subBlock.SetProperty("scaleImage", autoScale);
                subBlock.SetProperty("image", buttonImage);
                subBlock.RemoveProperty("paintbackground");
            }
            else if (targetBlock.FindBlock("SubImage") is { } existingSubBlock &&
                     !string.IsNullOrWhiteSpace(buttonImage))
            {
                if (element.ImageModifiedByUser && !(subImage?.ImageModifiedByUser ?? false))
                {
                    existingSubBlock.SetProperty("image", buttonImage);
                    if (subImage is not null)
                    {
                        subImage.Image = buttonImage;
                    }
                }

                if (element.ScaleImageModifiedByUser && !(subImage?.ScaleImageModifiedByUser ?? false))
                {
                    existingSubBlock.SetProperty("scaleImage", element.ScaleImage ? "1" : "0");
                    if (subImage is not null)
                    {
                        subImage.ScaleImage = element.ScaleImage;
                    }
                }

                existingSubBlock.SetProperty("visible", subImage?.Visible != false ? "1" : "0");
                existingSubBlock.SetProperty("enabled", subImage?.Enabled != false ? "1" : "0");
                if (string.Equals(existingSubBlock.GetPropertyValue("paintbackground"), "0", StringComparison.OrdinalIgnoreCase) &&
                    subImage?.BgColorModifiedByUser != true)
                {
                    existingSubBlock.RemoveProperty("paintbackground");
                }
            }

            if ((subImage?.ImageModifiedByUser ?? false) ||
                element.ImageModifiedByUser ||
                (!string.IsNullOrWhiteSpace(buttonImage) && buttonImage.Contains("replay/thumbnails/", StringComparison.OrdinalIgnoreCase)))
            {
                SyncImageButtonStateProperties(
                    targetBlock,
                    buttonImage,
                    subImage?.ScaleImage ?? (element.ScaleImageModifiedByUser ? element.ScaleImage : !string.IsNullOrWhiteSpace(buttonImage)),
                    (subImage?.ScaleImageModifiedByUser ?? false) || element.ScaleImageModifiedByUser || !string.IsNullOrWhiteSpace(buttonImage));
            }
        }
    }

    private void CollectBaseBlocks(
        VdfDocument document,
        string sourceFilePath,
        string? directory,
        string? hudRootDirectory,
        Dictionary<string, MergedBlockEntry> mergedBlocks,
        HashSet<string> baseWrapperKeys,
        HashSet<string> activeStack,
        List<string> warnings,
        int depth)
    {
        if (depth >= MaxBaseDepth)
        {
            var depthWarning = $"Se alcanzó el límite máximo de profundidad #base ({MaxBaseDepth}) desde '{Path.GetFileName(sourceFilePath)}'.";
            if (!warnings.Contains(depthWarning, StringComparer.Ordinal))
            {
                warnings.Add(depthWarning);
            }

            return;
        }

        if (string.IsNullOrEmpty(directory))
        {
            return;
        }

        var directives = EnumerateBaseDirectives(document).ToList();
        foreach (var directive in directives)
        {
            var (baseRelative, isPlatformExcluded) = ExtractBaseDirective(directive.RawDirective);
            if (isPlatformExcluded || string.IsNullOrWhiteSpace(baseRelative))
            {
                continue;
            }

            var candidatePath = ResolveBaseFilePath(directory, hudRootDirectory, baseRelative);
            if (candidatePath is null || !File.Exists(candidatePath))
            {
                var missingWarning = $"No se encontró el archivo #base '{baseRelative}' referenciado desde '{Path.GetFileName(sourceFilePath)}'.";
                if (!warnings.Contains(missingWarning, StringComparer.Ordinal))
                {
                    warnings.Add(missingWarning);
                }

                continue;
            }

            var canonicalCandidate = Path.GetFullPath(candidatePath);
            if (!activeStack.Add(canonicalCandidate))
            {
                var cycleWarning = $"Ciclo #base detectado: '{Path.GetFileName(sourceFilePath)}' → '{baseRelative}'. Se omitió la referencia circular.";
                if (!warnings.Contains(cycleWarning, StringComparer.Ordinal))
                {
                    warnings.Add(cycleWarning);
                }

                continue;
            }

            try
            {
                var baseDoc = _parser.Parse(File.ReadAllText(canonicalCandidate));
                CollectNonStandardDirectiveWarnings(baseDoc, canonicalCandidate, warnings);
                CollectBaseBlocks(
                    baseDoc,
                    canonicalCandidate,
                    Path.GetDirectoryName(canonicalCandidate),
                    hudRootDirectory,
                    mergedBlocks,
                    baseWrapperKeys,
                    activeStack,
                    warnings,
                    depth + 1);

                if (baseDoc.FirstRootBlock is not null)
                {
                    var baseRoot = ResolveElementsRootBlock(baseDoc.FirstRootBlock, baseWrapperKeys);
                    if (baseRoot is not null)
                    {
                        if (!ReferenceEquals(baseRoot, baseDoc.FirstRootBlock) && !string.IsNullOrWhiteSpace(baseRoot.Key))
                        {
                            baseWrapperKeys.Add(baseRoot.Key);
                        }

                        foreach (var child in baseRoot.Blocks)
                        {
                            if (IsX360OnlyCondition(child.Condition))
                            {
                                continue;
                            }

                            var hasExisting = mergedBlocks.TryGetValue(child.Key, out var existingEntry);
                            if (!IsVisualElementBlock(child) && !hasExisting)
                            {
                                continue;
                            }

                            var merged = hasExisting && existingEntry is not null
                                ? MergeVdfBlockForPreview(existingEntry.EffectiveBlock, child)
                                : child;

                            mergedBlocks[child.Key] = new MergedBlockEntry(
                                EffectiveBlock: merged,
                                ChildSourceBlock: null,
                                BaseMergedBlock: merged,
                                Inherited: true);
                        }
                    }
                }
            }
            finally
            {
                activeStack.Remove(canonicalCandidate);
            }
        }
    }

    private static IEnumerable<VdfDirectiveNode> EnumerateBaseDirectives(VdfDocument document)
    {
        foreach (var directive in document.Children.OfType<VdfDirectiveNode>())
        {
            yield return directive;
        }

        if (document.FirstRootBlock is { } rootBlock)
        {
            foreach (var directive in rootBlock.Children.OfType<VdfDirectiveNode>())
            {
                yield return directive;
            }
        }
    }

    private static void CollectNonStandardDirectiveWarnings(VdfDocument document, string sourceFilePath, List<string> warnings)
    {
        foreach (var directive in EnumerateBaseDirectives(document))
        {
            var trimmed = directive.RawDirective.TrimStart();
            if (trimmed.StartsWith("#base", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (trimmed.StartsWith("#", StringComparison.Ordinal))
            {
                var token = trimmed.Split([' ', '\t', '"'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? trimmed;
                var msg = $"Directiva no estándar '{token}' en '{Path.GetFileName(sourceFilePath)}'; se conservará intacta al guardar.";
                if (!warnings.Contains(msg, StringComparer.Ordinal))
                {
                    warnings.Add(msg);
                }
            }
        }
    }

    private static string? ResolveHudRootDirectory(string filePath, string? relativePath, string? explicitHudRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitHudRoot) && Directory.Exists(explicitHudRoot))
        {
            return Path.GetFullPath(explicitHudRoot);
        }

        var dir = new DirectoryInfo(Path.GetDirectoryName(filePath)!);
        for (var i = 0; i < 8 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "info.vdf")) ||
                Directory.EnumerateFiles(dir.FullName, "*.tf2studio.json", SearchOption.TopDirectoryOnly).Any())
            {
                return dir.FullName;
            }

            if (Directory.Exists(Path.Combine(dir.FullName, "resource", "ui")) &&
                (Directory.Exists(Path.Combine(dir.FullName, "scripts")) ||
                 File.Exists(Path.Combine(dir.FullName, "resource", "clientscheme.res"))))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        if (!string.IsNullOrWhiteSpace(relativePath))
        {
            var segments = relativePath.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length > 1)
            {
                var probe = new DirectoryInfo(Path.GetDirectoryName(filePath)!);
                for (var i = 0; i < segments.Length - 1 && probe is not null; i++)
                {
                    probe = probe.Parent;
                }

                if (probe is not null && probe.Exists)
                {
                    return probe.FullName;
                }
            }
        }

        return null;
    }

    private static string? ResolveBaseFilePath(string currentDirectory, string? hudRootDirectory, string baseRelative)
    {
        var normalizedRel = baseRelative
            .Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar)
            .Trim();

        if (string.IsNullOrWhiteSpace(normalizedRel))
        {
            return null;
        }

        try
        {
            var directCandidate = Path.GetFullPath(Path.Combine(currentDirectory, normalizedRel));
            if (File.Exists(directCandidate))
            {
                return directCandidate;
            }

            if (!string.IsNullOrWhiteSpace(hudRootDirectory))
            {
                var fromRoot = Path.GetFullPath(Path.Combine(hudRootDirectory, normalizedRel));
                if (File.Exists(fromRoot))
                {
                    return fromRoot;
                }

                var strippedRel = StripLeadingParentTraversal(normalizedRel);
                if (!string.Equals(strippedRel, normalizedRel, StringComparison.Ordinal))
                {
                    var fromRootStripped = Path.GetFullPath(Path.Combine(hudRootDirectory, strippedRel));
                    if (File.Exists(fromRootStripped))
                    {
                        return fromRootStripped;
                    }
                }

                var resourceUiCandidate = Path.GetFullPath(Path.Combine(hudRootDirectory, "resource", "ui", strippedRel));
                if (File.Exists(resourceUiCandidate))
                {
                    return resourceUiCandidate;
                }
            }

            // Respaldo final en plantilla oficial TF2 si el HUD comunitario hereda de un archivo stock sin copiarlo
            var templateRoot = ResolveBundledTemplateDirectory();
            if (templateRoot is not null)
            {
                var strippedRel = StripLeadingParentTraversal(normalizedRel);
                var templateDirect = Path.GetFullPath(Path.Combine(templateRoot, strippedRel));
                if (File.Exists(templateDirect))
                {
                    return templateDirect;
                }

                var templateUi = Path.GetFullPath(Path.Combine(templateRoot, "resource", "ui", strippedRel));
                if (File.Exists(templateUi))
                {
                    return templateUi;
                }
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private static string StripLeadingParentTraversal(string relativePath)
    {
        var current = relativePath;
        while (current.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            current = current[3..];
        }

        return current;
    }

    private static string? ResolveBundledTemplateDirectory()
    {
        string[] roots = [AppContext.BaseDirectory, Directory.GetCurrentDirectory()];
        foreach (var startDir in roots)
        {
            var current = new DirectoryInfo(startDir);
            for (var depth = 0; current is not null && depth <= 10; depth++)
            {
                var candidate = Path.Combine(current.FullName, "Templates", "DefaultTF2");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }

                current = current.Parent;
            }
        }

        return null;
    }

    private static bool IsX360OnlyCondition(string? condition) =>
        !string.IsNullOrWhiteSpace(condition) &&
        condition.Contains("$X360", StringComparison.OrdinalIgnoreCase) &&
        !condition.Contains("$WIN32", StringComparison.OrdinalIgnoreCase);

    private static VdfBlockNode MergeVdfBlockForPreview(VdfBlockNode baseBlock, VdfBlockNode overrideBlock)
    {
        var merged = baseBlock.DeepClone();

        foreach (var prop in overrideBlock.Properties)
        {
            if (IsX360OnlyCondition(prop.Condition))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(prop.Condition))
            {
                merged.Children.RemoveAll(c =>
                    c is VdfPropertyNode existing &&
                    string.Equals(existing.Key, prop.Key, StringComparison.OrdinalIgnoreCase) &&
                    !IsX360OnlyCondition(existing.Condition));
                merged.Children.Add(new VdfPropertyNode(prop.Key, prop.Value, prop.Condition)
                {
                    KeyQuoted = prop.KeyQuoted,
                    ValueQuoted = prop.ValueQuoted
                });
            }
            else if (prop.Condition.Contains("$WIN32", StringComparison.OrdinalIgnoreCase) &&
                     !prop.Condition.Contains("!$", StringComparison.OrdinalIgnoreCase))
            {
                merged.Children.RemoveAll(c =>
                    c is VdfPropertyNode existing &&
                    string.Equals(existing.Key, prop.Key, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(existing.Condition, prop.Condition, StringComparison.OrdinalIgnoreCase));
                merged.Children.Add(new VdfPropertyNode(prop.Key, prop.Value, prop.Condition)
                {
                    KeyQuoted = prop.KeyQuoted,
                    ValueQuoted = prop.ValueQuoted
                });
            }
        }

        foreach (var subBlock in overrideBlock.Blocks)
        {
            if (IsX360OnlyCondition(subBlock.Condition))
            {
                continue;
            }

            var existingSub = merged.FindBlock(subBlock.Key);
            if (existingSub is not null && !subBlock.Key.StartsWith("if_", StringComparison.OrdinalIgnoreCase))
            {
                var mergedSub = MergeVdfBlockForPreview(existingSub, subBlock);
                var idx = merged.Children.IndexOf(existingSub);
                if (idx >= 0)
                {
                    merged.Children[idx] = mergedSub;
                }
            }
            else
            {
                merged.Children.Add(subBlock.DeepClone());
            }
        }

        return merged;
    }

    private static bool ShouldWriteOverrideProperty(
        VdfBlockNode targetBlock,
        VdfBlockNode? baseBlock,
        string key,
        string? candidateValue,
        string? implicitDefault = null,
        params string[] fallbackBaseKeys)
    {
        if (baseBlock is null || targetBlock.FindProperty(key) is not null)
        {
            return true;
        }

        var baseVal = baseBlock.GetPropertyValue(key);
        if (baseVal is null)
        {
            foreach (var fallback in fallbackBaseKeys)
            {
                baseVal = baseBlock.GetPropertyValue(fallback);
                if (baseVal is not null)
                {
                    break;
                }
            }
        }

        if (baseVal is null)
        {
            return implicitDefault is null ||
                   !string.Equals(implicitDefault, candidateValue, StringComparison.Ordinal);
        }

        var normalizedBase = NormalizeVdfColorValue(baseVal) ?? baseVal;
        return !string.Equals(normalizedBase, candidateValue, StringComparison.Ordinal) &&
               !string.Equals(baseVal, candidateValue, StringComparison.Ordinal);
    }

    /// <summary>
    /// En pantallas de menú (backpackpanel.res, storepanel.res, mainmenuoverride.res, etc.),
    /// el archivo tiene un único bloque contenedor ("backpack_panel", "MainMenuOverride", etc.)
    /// que envuelve a los controles reales. Si ocurre eso, descender a ese contenedor.
    /// </summary>
    private static VdfBlockNode? ResolveElementsRootBlock(VdfBlockNode? rootBlock, IReadOnlySet<string>? baseWrapperKeys = null)
    {
        if (rootBlock is null)
        {
            return null;
        }

        if (baseWrapperKeys is not null && baseWrapperKeys.Count > 0)
        {
            foreach (var block in rootBlock.Blocks)
            {
                if (baseWrapperKeys.Contains(block.Key))
                {
                    return block;
                }
            }
        }

        var directVisualBlocks = rootBlock.Blocks.Where(IsVisualElementBlock).ToList();
        if (directVisualBlocks.Count == 1 &&
            directVisualBlocks[0].Blocks.Any(IsVisualElementBlock))
        {
            var onlyControl = directVisualBlocks[0].GetPropertyValue("ControlName") ?? string.Empty;
            if (!onlyControl.Contains("Button", StringComparison.OrdinalIgnoreCase))
            {
                return directVisualBlocks[0];
            }
        }

        var allBlocks = rootBlock.Blocks.Where(b => !IsX360OnlyCondition(b.Condition)).ToList();
        if (allBlocks.Count == 1 &&
            RootLockedContainerNames.Contains(allBlocks[0].Key) &&
            allBlocks[0].Blocks.Any())
        {
            return allBlocks[0];
        }

        return rootBlock;
    }

    public bool SyncHudLayoutContainer(HudScreenDocument screenDocument)
    {
        var container = screenDocument.HudLayoutContainer
            ?? screenDocument.Elements.FirstOrDefault(e => e.IsParentContainer);
        if (container is null)
        {
            return false;
        }

        var containerBlock = container.IsHudLayoutContainer
            ? screenDocument.HudLayoutDocument?.FirstRootBlock?.FindBlock(container.Id)
            : container.SourceBlock ?? screenDocument.RootBlock?.FindBlock(container.Id);
        if (containerBlock is null)
        {
            return false;
        }

        var children = screenDocument.Elements
            .Where(e => !ReferenceEquals(e, container) &&
                        string.Equals(e.ParentContainerId, container.Id, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (screenDocument.IsMinmodeLayoutActive)
        {
            var anyMinmodeChange = container.MinmodeBoundsModifiedByUser ||
                                   children.Any(c => c.MinmodeBoundsModifiedByUser);
            if (!anyMinmodeChange)
            {
                return false;
            }

            foreach (var child in children)
            {
                if (child.MinmodeBoundsModifiedByUser)
                {
                    SyncElementToVdf(screenDocument, child);
                }
            }

            if (container.MinmodeBoundsModifiedByUser)
            {
                if (!string.IsNullOrWhiteSpace(container.XPosMinmodeRaw))
                {
                    containerBlock.SetProperty("xpos_minmode", container.XPosMinmodeRaw);
                }

                if (!string.IsNullOrWhiteSpace(container.YPosMinmodeRaw))
                {
                    containerBlock.SetProperty("ypos_minmode", container.YPosMinmodeRaw);
                }

                if (!string.IsNullOrWhiteSpace(container.WideMinmodeRaw))
                {
                    containerBlock.SetProperty("wide_minmode", container.WideMinmodeRaw);
                }

                if (!string.IsNullOrWhiteSpace(container.TallMinmodeRaw))
                {
                    containerBlock.SetProperty("tall_minmode", container.TallMinmodeRaw);
                }
            }

            SyncExistingContainerMinmodeSize(containerBlock, container, children);
            if (!container.IsHudLayoutContainer)
            {
                SyncElementToVdf(screenDocument, container);
            }
            else if (screenDocument.RootBlock?.FindBlock(container.Id) is { } localMirroredMinmodeBlock)
            {
                CopyMinmodeContainerProperties(container, localMirroredMinmodeBlock);
            }

            return container.IsHudLayoutContainer;
        }

        var isTopBar = string.Equals(container.Id, "TopBar", StringComparison.OrdinalIgnoreCase);
        var containerDiffersFromVdf = ChildDiffersFromSourceBlock(container) ||
            (isTopBar && DoesMatchmakingDashboardDifferFromContainer(screenDocument, container));
        var anyChildNeedsSync = children.Any(c =>
            c.BoundsModifiedByUser ||
            c.IsAddedByEditor ||
            ChildDiffersFromSourceBlock(c));
        if (!container.BoundsModifiedByUser && !containerDiffersFromVdf && !anyChildNeedsSync)
        {
            return false;
        }

        // Fase 1: sincronizar en VDF cualquier hijo editado (actualizando *_minmode existentes por el mismo delta)
        foreach (var child in children)
        {
            if (child.BoundsModifiedByUser || child.IsAddedByEditor || ChildDiffersFromSourceBlock(child))
            {
                if (!ShouldIgnoreChildForContainerLayout(child, container))
                {
                    EnsureChildRawMatchesCanvas(child, container);
                }

                SyncElementToVdf(screenDocument, child);
            }
        }

        if (container.IsPreviewingOffscreenContainer && !container.BoundsModifiedByUser)
        {
            foreach (var child in children)
            {
                if (child.BoundsModifiedByUser || child.IsAddedByEditor || ChildDiffersFromSourceBlock(child))
                {
                    if (!ShouldIgnoreChildForContainerLayout(child, container))
                    {
                        EnsureChildRawMatchesCanvas(child, container);
                    }

                    SyncElementToVdf(screenDocument, child);
                }
            }

            return false;
        }

        var prevVdfRect = _layoutResolver.ResolveElement(
            containerBlock.GetPropertyValue("xpos") ?? "0",
            containerBlock.GetPropertyValue("ypos") ?? "0",
            containerBlock.GetPropertyValue("wide") ?? "100",
            containerBlock.GetPropertyValue("tall") ?? "48");
        if (isTopBar && screenDocument.RootBlock?.FindBlock("MMDashboard") is { } prevMmBlock)
        {
            var prevMmY = _layoutResolver.ResolveCoordinate(
                prevMmBlock.GetPropertyValue("ypos"),
                _layoutResolver.CanvasHeight,
                prevVdfRect.Height);
            if (prevMmY > 0)
            {
                prevVdfRect = prevVdfRect with { Y = prevMmY + prevVdfRect.Y };
            }
        }

        // Fase 2: calcular envolvente considerando también *_minmode existentes de los hijos activos
        var enclosed = AutoExpandableParentContainerNames.Contains(container.Id)
            ? ComputeEnclosingContainerRect(screenDocument, container, children)
            : new ResolvedRect(container.CanvasX, container.CanvasY, container.CanvasWidth, container.CanvasHeight);
        var originShiftX = enclosed.X - container.CanvasX;
        var originShiftY = enclosed.Y - container.CanvasY;

        if (Math.Abs(originShiftX) > 0.01 ||
            Math.Abs(originShiftY) > 0.01 ||
            Math.Abs(enclosed.Width - container.CanvasWidth) > 0.01 ||
            Math.Abs(enclosed.Height - container.CanvasHeight) > 0.01)
        {
            if (isTopBar)
            {
                FreezeTopBarProportionalChildrenHeights(container, children, enclosed.Height);
            }

            container.CanvasX = Math.Round(enclosed.X, 1);
            container.CanvasY = Math.Round(enclosed.Y, 1);
            container.CanvasWidth = Math.Round(enclosed.Width, 1);
            container.CanvasHeight = Math.Round(enclosed.Height, 1);
            container.XPosRaw = _layoutResolver.ToVguiCoordinate(
                container.CanvasX, _layoutResolver.CanvasWidth, container.CanvasWidth, container.XPosRaw);
            container.YPosRaw = _layoutResolver.ToVguiCoordinate(
                container.CanvasY, _layoutResolver.CanvasHeight, container.CanvasHeight, container.YPosRaw);
            container.WideRaw = _layoutResolver.ToVguiSize(
                container.CanvasWidth, _layoutResolver.CanvasWidth, container.WideRaw);
            container.TallRaw = _layoutResolver.ToVguiSize(
                container.CanvasHeight, _layoutResolver.CanvasHeight, container.TallRaw);

            if (!isTopBar || Math.Abs(originShiftX) > 0.01 || Math.Abs(originShiftY) > 0.01 || Math.Abs(enclosed.Width - prevVdfRect.Width) > 0.01)
            {
                // Fase 3: rebasar hijos al nuevo marco del contenedor
                RebaseChildrenToContainer(screenDocument, container, children, originShiftX, originShiftY);
            }
            else
            {
                // Si TopBar solo cambió de altura, refrescar las referencias verticales sin tocar anclajes X (cs-0.5 / rs1)
                foreach (var child in children)
                {
                    if (!ShouldIgnoreChildForContainerLayout(child, container))
                    {
                        child.ParentContainerHeight = container.CanvasHeight;
                        SyncElementToVdf(screenDocument, child);
                    }
                }
            }
        }

        var vdfDeltaX = container.CanvasX - prevVdfRect.X;
        var vdfDeltaY = container.CanvasY - prevVdfRect.Y;

        ShiftExistingMinmodeCoordinates(
            containerBlock,
            vdfDeltaX,
            vdfDeltaY,
            _layoutResolver.CanvasWidth,
            _layoutResolver.CanvasHeight,
            container.CanvasWidth,
            container.CanvasHeight);

        SyncExistingContainerMinmodeSize(containerBlock, container, children);

        // Asegurar dimensiones positivas válidas en contenedores de hudlayout.res
        if (!container.IsHiddenByUser && (container.CanvasWidth < 1.0 || IsZeroDimensionToken(container.WideRaw)))
        {
            var fallback = ResolvePreviewContainerFallbackRect(container.Id);
            container.CanvasWidth = fallback.Width;
            container.WideRaw = _layoutResolver.ToVguiSize(container.CanvasWidth, _layoutResolver.CanvasWidth, container.WideRaw);
        }

        if (!container.IsHiddenByUser && (container.CanvasHeight < 1.0 || IsZeroDimensionToken(container.TallRaw)))
        {
            var fallback = ResolvePreviewContainerFallbackRect(container.Id);
            container.CanvasHeight = fallback.Height;
            container.TallRaw = _layoutResolver.ToVguiSize(container.CanvasHeight, _layoutResolver.CanvasHeight, container.TallRaw);
        }

        containerBlock.SetProperty("xpos", container.XPosRaw);
        containerBlock.SetProperty("ypos", container.YPosRaw);
        containerBlock.SetProperty("wide", container.WideRaw);
        containerBlock.SetProperty("tall", container.TallRaw);

        if (container.IsHudLayoutContainer)
        {
            // Mantener CMainTargetID (y contenedores de hudlayout.res no ocultados por el usuario) habilitados para TF2
            if (!container.IsHiddenByUser)
            {
                if (containerBlock.FindProperty("visible") is null)
                {
                    containerBlock.SetProperty("visible", container.Visible ? "1" : "0");
                }

                containerBlock.SetProperty("enabled", "1");

                if (string.Equals(container.Id, "CMainTargetID", StringComparison.OrdinalIgnoreCase))
                {
                    var effectiveAlpha = container.Alpha > 0 && container.OpacityModifiedByUser
                        ? Math.Clamp(container.Alpha, 1, 255)
                        : 255;
                    containerBlock.SetProperty("alpha", effectiveAlpha.ToString(CultureInfo.InvariantCulture));
                }
            }
        }
        else
        {
            SyncElementToVdf(screenDocument, container);
        }

        if (container.IsHudLayoutContainer &&
            screenDocument.RootBlock?.FindBlock(container.Id) is { } localMirroredBlock)
        {
            localMirroredBlock.SetProperty("xpos", container.XPosRaw);
            localMirroredBlock.SetProperty("ypos", container.YPosRaw);
            localMirroredBlock.SetProperty("wide", container.WideRaw);
            localMirroredBlock.SetProperty("tall", container.TallRaw);
        }

        if (isTopBar)
        {
            SyncMatchmakingDashboardBounds(screenDocument, container, containerBlock);
        }

        return container.IsHudLayoutContainer;
    }

    private static bool ChildDiffersFromSourceBlock(HudVisualElement child)
    {
        if (child.SourceBlock is not { } block)
        {
            return false;
        }

        if (!child.Visible && child.IsHiddenByUser && !child.IsAddedByEditor)
        {
            var isTopBarQuitButton =
                string.Equals(child.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(child.Id, "QuitButton", StringComparison.OrdinalIgnoreCase);
            var expectedHiddenX = isTopBarQuitButton ? child.XPosRaw : "9999";

            var alreadySyncedHidden =
                ParseBoolFlag(block.GetPropertyValue("tf2studio_hidden"), defaultValue: false) &&
                string.Equals(block.GetPropertyValue("visible"), "0", StringComparison.Ordinal) &&
                string.Equals(block.GetPropertyValue("enabled"), "0", StringComparison.Ordinal) &&
                string.Equals(block.GetPropertyValue("alpha"), "0", StringComparison.Ordinal) &&
                string.Equals(block.GetPropertyValue("wide"), "0", StringComparison.Ordinal) &&
                string.Equals(block.GetPropertyValue("tall"), "0", StringComparison.Ordinal) &&
                string.Equals(block.GetPropertyValue("xpos"), expectedHiddenX, StringComparison.Ordinal);
            return !alreadySyncedHidden;
        }

        return !string.Equals(block.GetPropertyValue("xpos"), child.XPosRaw, StringComparison.Ordinal) ||
               !string.Equals(block.GetPropertyValue("ypos"), child.YPosRaw, StringComparison.Ordinal);
    }

    private bool ShouldIgnoreChildForContainerLayout(HudVisualElement child, HudVisualElement container)
    {
        if (child.IsHiddenByUser)
        {
            return true;
        }

        if (child.SourceBlock is { } block &&
            ParseBoolFlag(block.GetPropertyValue("tf2studio_hidden"), defaultValue: false))
        {
            return true;
        }

        var containerW = child.ParentContainerWidth ?? container.CanvasWidth;
        var containerH = child.ParentContainerHeight ?? container.CanvasHeight;
        var localX = _layoutResolver.ResolveCoordinate(child.XPosRaw, containerW, child.CanvasWidth);
        var sourceXRaw = child.SourceBlock?.GetPropertyValue("xpos");
        var sourceX = sourceXRaw is not null
            ? _layoutResolver.ResolveCoordinate(sourceXRaw, containerW, child.CanvasWidth)
            : localX;

        if (child.CanvasX >= 9000 || (!child.Visible && (localX >= 9000 || sourceX >= 9000)))
        {
            return true;
        }

        var resolvedW = _layoutResolver.ResolveSize(child.WideRaw, containerW, child.CanvasWidth);
        var resolvedH = _layoutResolver.ResolveSize(child.TallRaw, containerH, child.CanvasHeight);
        var isZeroSized = (child.CanvasWidth <= 0 && child.CanvasHeight <= 0) ||
                          (Math.Abs(resolvedW) < 0.01 && Math.Abs(resolvedH) < 0.01);

        return !child.Visible && isZeroSized;
    }

    private static bool IsCorruptedContainerRect(ResolvedRect rect) =>
        rect.Width > CorruptedContainerMaxWidth || rect.X < CorruptedContainerMinX;

    private static bool IsOffscreenOrZeroSizedContainerRect(ResolvedRect rect, string? rawWide, string? rawTall) =>
        rect.Width > CorruptedContainerMaxWidth ||
        rect.X < CorruptedContainerMinX ||
        rect.X >= CorruptedContainerMaxWidth ||
        rect.Y < CorruptedContainerMinX ||
        rect.Y >= CorruptedContainerMaxWidth ||
        IsZeroDimensionToken(rawWide) ||
        IsZeroDimensionToken(rawTall);

    private static bool IsZeroDimensionToken(string? raw) =>
        !string.IsNullOrWhiteSpace(raw) &&
        double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
        value <= 0.01;

    private ResolvedRect ResolvePreviewContainerFallbackRect(string containerId)
    {
        if (DefaultContainerBounds.TryGetValue(containerId, out var defaults))
        {
            return _layoutResolver.ResolveElement(defaults.XPos, defaults.YPos, defaults.Wide, defaults.Tall);
        }

        return _layoutResolver.ResolveElement("c-200", "c-100", "400", "200");
    }

    private static void AddUniqueWarning(List<string> warnings, string message)
    {
        if (!warnings.Contains(message, StringComparer.Ordinal))
        {
            warnings.Add(message);
        }
    }

    private void TryPopulateGameMenuPreviewButtons(
        HudScreenDocument screenDoc,
        VdfDocument mainMenuDocument,
        VdfBlockNode? elementsRoot,
        string hudRootDirectory,
        Dictionary<string, HudVisualElement> elementsByKey)
    {
        var gameMenuPath = Path.Combine(hudRootDirectory, "resource", "gamemenu.res");
        if (!File.Exists(gameMenuPath))
        {
            return;
        }

        var mainMenuBlock = mainMenuDocument.FirstRootBlock?.FindBlock("MainMenuOverride")
            ?? (string.Equals(elementsRoot?.Key, "MainMenuOverride", StringComparison.OrdinalIgnoreCase)
                ? elementsRoot
                : null);
        if (mainMenuBlock is null)
        {
            return;
        }

        var buttonKv = mainMenuBlock.FindBlock("Button_KV") ?? mainMenuBlock.FindBlock("button_kv");
        if (buttonKv is null &&
            mainMenuBlock.FindProperty("button_x_offset") is null &&
            mainMenuBlock.FindProperty("button_y") is null)
        {
            return;
        }

        VdfDocument gameMenuDoc;
        try
        {
            gameMenuDoc = _parser.Parse(File.ReadAllText(gameMenuPath));
        }
        catch
        {
            return;
        }

        var gameMenuRoot = gameMenuDoc.FirstRootBlock;
        if (gameMenuRoot is null)
        {
            return;
        }

        var subButtonBlock = buttonKv?.FindBlock("SubButton");
        var rawXOffset = mainMenuBlock.GetPropertyValue("button_x_offset") ?? "-285";
        var xOffsetValue = double.TryParse(rawXOffset.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedXOff)
            ? parsedXOff
            : -285.0;
        var xposRaw = xOffsetValue < 0
            ? $"c{((int)Math.Round(xOffsetValue)).ToString(CultureInfo.InvariantCulture)}"
            : $"c+{((int)Math.Round(xOffsetValue)).ToString(CultureInfo.InvariantCulture)}";

        var currentY = double.TryParse(mainMenuBlock.GetPropertyValue("button_y"), NumberStyles.Float, CultureInfo.InvariantCulture, out var startY)
            ? startY
            : 120.0;
        var yDelta = double.TryParse(mainMenuBlock.GetPropertyValue("button_y_delta"), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedDelta)
            ? parsedDelta
            : 5.0;

        var wideRaw = buttonKv?.GetPropertyValue("wide") ?? subButtonBlock?.GetPropertyValue("wide") ?? "150";
        if (HudAnchorCalculator.IsFullFillSize(wideRaw))
        {
            wideRaw = subButtonBlock?.GetPropertyValue("wide") is { } subWide && !HudAnchorCalculator.IsFullFillSize(subWide)
                ? subWide
                : "150";
        }

        var tallRaw = buttonKv?.GetPropertyValue("tall") ?? subButtonBlock?.GetPropertyValue("tall") ?? "20";
        if (HudAnchorCalculator.IsFullFillSize(tallRaw))
        {
            tallRaw = "20";
        }

        var buttonWide = _layoutResolver.ResolveSize(wideRaw, _layoutResolver.CanvasWidth, 150.0);
        var buttonTall = _layoutResolver.ResolveSize(tallRaw, _layoutResolver.CanvasHeight, 20.0);

        var styleBlock = subButtonBlock ?? buttonKv;
        var font = styleBlock?.GetPropertyValue("font") ?? "HudFontSmallBold";
        var textAlign = styleBlock?.GetPropertyValue("textAlignment") ?? "center";
        var fgColor = styleBlock?.GetPropertyValue("defaultFgColor_override")
            ?? styleBlock?.GetPropertyValue("fgcolor_override")
            ?? styleBlock?.GetPropertyValue("fgcolor")
            ?? "235 226 202 255";
        var bgColor = styleBlock?.GetPropertyValue("defaultBgColor_override")
            ?? styleBlock?.GetPropertyValue("bgcolor_override")
            ?? styleBlock?.GetPropertyValue("bgcolor");
        var armedBg = styleBlock?.GetPropertyValue("armedBgColor_override");
        var depressedBg = styleBlock?.GetPropertyValue("depressedBgColor_override");
        var armedFg = styleBlock?.GetPropertyValue("armedFgColor_override");
        var depressedFg = styleBlock?.GetPropertyValue("depressedFgColor_override");
        var paintBgProp = styleBlock?.GetPropertyValue("paintbackground");
        var paintBg = paintBgProp is null ? (bool?)null : ParseBoolFlag(paintBgProp, defaultValue: true);
        var borderDefault = styleBlock?.GetPropertyValue("border_default") ?? styleBlock?.GetPropertyValue("border");
        var allCaps = ParseBoolFlag(styleBlock?.GetPropertyValue("AllCaps"), defaultValue: false);

        var addedCount = 0;
        foreach (var entry in gameMenuRoot.Blocks)
        {
            if (IsX360OnlyCondition(entry.Condition) ||
                ParseBoolFlag(entry.GetPropertyValue("OnlyWhenVREnabled"), defaultValue: false))
            {
                continue;
            }

            if (elementsByKey.ContainsKey(entry.Key))
            {
                continue;
            }

            var onlyInGame = ParseBoolFlag(entry.GetPropertyValue("OnlyInGame"), defaultValue: false);
            var label = entry.GetPropertyValue("label") ?? entry.Key;
            if (allCaps && !label.StartsWith("#", StringComparison.Ordinal))
            {
                label = label.ToUpperInvariant();
            }

            var command = entry.GetPropertyValue("command");
            var yposRaw = ((int)Math.Round(currentY)).ToString(CultureInfo.InvariantCulture);
            var rect = _layoutResolver.ResolveElement(xposRaw, yposRaw, wideRaw, tallRaw);

            var previewBtn = new HudVisualElement
            {
                Id = entry.Key,
                ControlName = styleBlock?.GetPropertyValue("ControlName") ?? "CExButton",
                FieldName = entry.Key,
                FriendlyName = $"Menú · {(string.IsNullOrWhiteSpace(label) ? entry.Key : label)}",
                Kind = HudElementKind.ActionButton,
                XPosRaw = xposRaw,
                YPosRaw = yposRaw,
                WideRaw = wideRaw,
                TallRaw = tallRaw,
                CanvasX = rect.X,
                CanvasY = rect.Y,
                CanvasWidth = buttonWide,
                CanvasHeight = buttonTall,
                ZPos = 5,
                Visible = !onlyInGame,
                Enabled = true,
                Font = font,
                LabelText = label,
                CommandRaw = command,
                TextAlignmentRaw = textAlign,
                FgColorRaw = fgColor,
                DefaultFgColorRaw = fgColor,
                ArmedFgColorRaw = armedFg,
                DepressedFgColorRaw = depressedFg,
                BgColorRaw = bgColor,
                DefaultBgColorRaw = bgColor,
                ArmedBgColorRaw = armedBg,
                DepressedBgColorRaw = depressedBg,
                PaintBackground = paintBg,
                BorderName = borderDefault,
                BorderDefaultName = borderDefault,
                IsInheritedFromBase = true,
                IsPositionLocked = true,
                IsGameMenuPreviewButton = true
            };

            screenDoc.Elements.Add(previewBtn);
            elementsByKey[previewBtn.Id] = previewBtn;
            addedCount++;

            if (!onlyInGame)
            {
                currentY += buttonTall + yDelta;
            }
        }

        if (addedCount > 0)
        {
            AddUniqueWarning(
                screenDoc.Warnings,
                $"Se previsualizan {addedCount} botón(es) principales desde 'resource/gamemenu.res' con el estilo 'Button_KV' de MainMenuOverride (solo lectura).");
        }
    }

    private static bool BlockOrChildrenHaveUserHiddenFlag(VdfBlockNode block) =>
        ParseBoolFlag(block.GetPropertyValue("tf2studio_hidden"), defaultValue: false) ||
        block.Blocks.Any(sub => ParseBoolFlag(sub.GetPropertyValue("tf2studio_hidden"), defaultValue: false));

    private void EnsureChildRawMatchesCanvas(HudVisualElement child, HudVisualElement container)
    {
        var containerW = child.ParentContainerWidth ?? container.CanvasWidth;
        var containerH = child.ParentContainerHeight ?? container.CanvasHeight;
        var expectedX = child.CanvasX - child.ParentOffsetX;
        var expectedY = child.CanvasY - child.ParentOffsetY;
        var currentLocalX = _layoutResolver.ResolveCoordinate(child.XPosRaw, containerW, child.CanvasWidth);
        var currentLocalY = _layoutResolver.ResolveCoordinate(child.YPosRaw, containerH, child.CanvasHeight);

        var allowRelative = HudAnchorCalculator.CanChildUseRelativeAnchors(
            child,
            _layoutResolver.CanvasWidth,
            _layoutResolver.CanvasHeight);

        if (Math.Abs(expectedX - currentLocalX) > 0.01 ||
            (!allowRelative && !child.IsHiddenByUser && HudAnchorCalculator.UsesRelativeVguiToken(child.XPosRaw)))
        {
            child.XPosRaw = _layoutResolver.ToVguiCoordinate(
                expectedX,
                containerW,
                child.CanvasWidth,
                child.XPosRaw,
                autoAnchorByZone: false,
                isHorizontal: true,
                allowRelativeTokens: allowRelative);
        }

        if (Math.Abs(expectedY - currentLocalY) > 0.01 ||
            (!allowRelative && !child.IsHiddenByUser && HudAnchorCalculator.UsesRelativeVguiToken(child.YPosRaw)))
        {
            child.YPosRaw = _layoutResolver.ToVguiCoordinate(
                expectedY,
                containerH,
                child.CanvasHeight,
                child.YPosRaw,
                autoAnchorByZone: false,
                isHorizontal: false,
                allowRelativeTokens: allowRelative);
        }
    }

    private ResolvedRect ComputeEnclosingContainerRect(
        HudScreenDocument screenDocument,
        HudVisualElement container,
        IReadOnlyList<HudVisualElement> children)
    {
        if (string.Equals(container.Id, "TopBar", StringComparison.OrdinalIgnoreCase))
        {
            return ComputeTopBarEnclosingRect(container, children);
        }

        var isTargetIdContainer = string.Equals(container.Id, "CMainTargetID", StringComparison.OrdinalIgnoreCase);

        var seedFromContainer = !isTargetIdContainer &&
                                container.CanvasWidth <= CorruptedContainerMaxWidth &&
                                container.CanvasX >= CorruptedContainerMinX;
        var minX = seedFromContainer ? container.CanvasX : double.PositiveInfinity;
        var minY = seedFromContainer ? container.CanvasY : double.PositiveInfinity;
        var maxX = seedFromContainer ? container.CanvasX + container.CanvasWidth : double.NegativeInfinity;
        var maxY = seedFromContainer ? container.CanvasY + container.CanvasHeight : double.NegativeInfinity;

        var targetIdContentWidth = 252.0;
        if (isTargetIdContainer)
        {
            foreach (var candidate in children)
            {
                if (ShouldIgnoreChildForContainerLayout(candidate, container) ||
                    candidate.IsHiddenByUser ||
                    HudPreviewVisibilityPolicy.IsContextualOverlay(candidate) ||
                    string.Equals(candidate.Id, "AmmoIcon", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (candidate.ControlName.Contains("Label", StringComparison.OrdinalIgnoreCase) &&
                    candidate.CanvasWidth >= 480)
                {
                    continue;
                }

                if (candidate.CanvasWidth is > 0 and <= 360)
                {
                    targetIdContentWidth = Math.Max(targetIdContentWidth, candidate.CanvasWidth);
                }
            }
        }

        foreach (var child in children)
        {
            if (ShouldIgnoreChildForContainerLayout(child, container))
            {
                continue;
            }

            if (isTargetIdContainer &&
                !child.Visible &&
                !child.BoundsModifiedByUser &&
                !child.IsAddedByEditor &&
                (HudPreviewVisibilityPolicy.IsContextualOverlay(child) ||
                 string.Equals(child.Id, "AmmoIcon", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var isDynamicTargetIdChild = isTargetIdContainer &&
                                         !child.IsHiddenByUser &&
                                         child.CanvasWidth > 0 &&
                                         child.CanvasHeight > 0 &&
                                         child.CanvasX >= -128 &&
                                         child.CanvasY >= -128 &&
                                         child.CanvasX <= _layoutResolver.CanvasWidth + 128 &&
                                         child.CanvasY <= _layoutResolver.CanvasHeight + 128;

            var shouldInclude = child.BoundsModifiedByUser ||
                                child.IsAddedByEditor ||
                                isDynamicTargetIdChild ||
                                ((child.Visible || HudPreviewVisibilityPolicy.ShouldAutoPreview(screenDocument.Elements, child)) &&
                                 child.CanvasX >= -64 &&
                                 child.CanvasY >= -64 &&
                                 child.CanvasX + child.CanvasWidth <= _layoutResolver.CanvasWidth + 64 &&
                                 child.CanvasY + child.CanvasHeight <= _layoutResolver.CanvasHeight + 64);

            if (!shouldInclude)
            {
                continue;
            }

            double ClampTargetIdLabelBuffer(double rawWidth) =>
                isTargetIdContainer &&
                rawWidth >= 480 &&
                child.ControlName.Contains("Label", StringComparison.OrdinalIgnoreCase)
                    ? Math.Min(rawWidth, targetIdContentWidth)
                    : rawWidth;

            // Los Labels de TargetID (p. ej. TargetNameLabel) usan buffers anchos (640 px) para no truncar texto;
            // evitar inflar CMainTargetID a 700+ px mientras conservamos su origen y ancho útil dentro del contenedor.
            var effectiveChildWidth = ClampTargetIdLabelBuffer(child.CanvasWidth);

            minX = Math.Min(minX, child.CanvasX);
            minY = Math.Min(minY, child.CanvasY);
            maxX = Math.Max(maxX, child.CanvasX + effectiveChildWidth);
            maxY = Math.Max(maxY, child.CanvasY + child.CanvasHeight);

            if (child.SourceBlock is { } block &&
                (block.FindProperty("xpos_minmode") is not null ||
                 block.FindProperty("ypos_minmode") is not null ||
                 block.FindProperty("wide_minmode") is not null ||
                 block.FindProperty("tall_minmode") is not null))
            {
                var minRect = ResolveChildMinmodeLocalRect(child, block, container);
                var minCanvasX = container.CanvasX + minRect.X;
                var minCanvasY = container.CanvasY + minRect.Y;
                if (minCanvasX >= CorruptedContainerMinX &&
                    minCanvasX < 9000 &&
                    minRect.Width <= CorruptedContainerMaxWidth)
                {
                    // No expandir hacia arriba/izquierda por desplazamientos negativos nativos de *_minmode (p. ej. KOTH -14)
                    // salvo cuando el usuario haya movido explícitamente el hijo.
                    if (child.BoundsModifiedByUser || minRect.X >= 0)
                    {
                        minX = Math.Min(minX, minCanvasX);
                    }

                    if (child.BoundsModifiedByUser || minRect.Y >= 0)
                    {
                        minY = Math.Min(minY, minCanvasY);
                    }

                    maxX = Math.Max(maxX, minCanvasX + ClampTargetIdLabelBuffer(minRect.Width));
                    maxY = Math.Max(maxY, minCanvasY + minRect.Height);
                }
            }
        }

        if (double.IsInfinity(minX) || double.IsInfinity(maxX) || double.IsInfinity(minY) || double.IsInfinity(maxY))
        {
            return new ResolvedRect(
                seedFromContainer || isTargetIdContainer ? container.CanvasX : 0,
                seedFromContainer || isTargetIdContainer ? container.CanvasY : 0,
                isTargetIdContainer ? 252 : (seedFromContainer ? container.CanvasWidth : 250),
                isTargetIdContainer ? 35 : (seedFromContainer ? container.CanvasHeight : 120));
        }

        var minWidth = isTargetIdContainer ? 252 : (seedFromContainer ? container.CanvasWidth : 0);
        var minHeight = isTargetIdContainer ? 35 : (seedFromContainer ? container.CanvasHeight : 0);
        return new ResolvedRect(
            minX,
            minY,
            Math.Max(minWidth, maxX - minX),
            Math.Max(minHeight, maxY - minY));
    }

    private ResolvedRect ComputeTopBarEnclosingRect(
        HudVisualElement container,
        IReadOnlyList<HudVisualElement> children)
    {
        const double BaseTopBarHeight = 35.0;
        var minX = container.CanvasX;
        var minY = container.CanvasY;
        var maxX = container.CanvasX + container.CanvasWidth;
        var maxY = container.CanvasY + BaseTopBarHeight;

        foreach (var child in children)
        {
            if (ShouldIgnoreChildForContainerLayout(child, container))
            {
                continue;
            }

            // Ignorar contenedores deslizantes ocultos arriba de pantalla (QueueContainer/JoinPartyLobbyContainer en ypos -50)
            // y paneles decorativos laterales si no fueron modificados por el usuario.
            if (!child.BoundsModifiedByUser && !child.IsAddedByEditor && child.CanvasY < container.CanvasY)
            {
                continue;
            }

            if (child.Visible || child.BoundsModifiedByUser || child.IsAddedByEditor)
            {
                if (child.CanvasY + child.CanvasHeight <= _layoutResolver.CanvasHeight + 64)
                {
                    maxY = Math.Max(maxY, child.CanvasY + child.CanvasHeight);
                }
            }
        }

        return new ResolvedRect(
            minX,
            minY,
            maxX - minX,
            Math.Max(BaseTopBarHeight, maxY - minY));
    }

    private static void FreezeTopBarProportionalChildrenHeights(
        HudVisualElement container,
        IReadOnlyList<HudVisualElement> children,
        double nextContainerHeight)
    {
        foreach (var child in children)
        {
            if (child.IsHiddenByUser)
            {
                continue;
            }

            // Fijar en píxeles alturas dependientes del padre (f5, f6, f0, p1) antes de expandir TopBar
            // para que BGPanel, Gradient, OuterShadow y los botones no se estiren verticalmente.
            var tallTrim = child.TallRaw?.Trim() ?? string.Empty;
            if (tallTrim.StartsWith("f", StringComparison.OrdinalIgnoreCase) ||
                tallTrim.StartsWith("p", StringComparison.OrdinalIgnoreCase))
            {
                var fixedHeight = ((int)Math.Round(Math.Max(1.0, child.CanvasHeight))).ToString(CultureInfo.InvariantCulture);
                child.TallRaw = fixedHeight;
                child.SourceBlock?.SetProperty("tall", fixedHeight);
            }

            // Fijar posiciones verticales relativas a TopBar (cs-0.5, rs1-6, r*, p*) para que no bajen al crecer TopBar.
            var yTrim = child.YPosRaw?.Trim() ?? string.Empty;
            if (!child.BoundsModifiedByUser &&
                (yTrim.StartsWith("c", StringComparison.OrdinalIgnoreCase) ||
                 yTrim.StartsWith("r", StringComparison.OrdinalIgnoreCase) ||
                 yTrim.StartsWith("p", StringComparison.OrdinalIgnoreCase)))
            {
                var localY = child.CanvasY - container.CanvasY;
                var fixedY = ((int)Math.Round(localY)).ToString(CultureInfo.InvariantCulture);
                child.YPosRaw = fixedY;
                child.SourceBlock?.SetProperty("ypos", fixedY);
            }

            child.ParentContainerHeight = Math.Round(nextContainerHeight, 1);
        }
    }

    private bool DoesMatchmakingDashboardDifferFromContainer(HudScreenDocument screenDocument, HudVisualElement topBar)
    {
        var mmBlock = screenDocument.RootBlock?.FindBlock("MMDashboard");
        if (mmBlock is null)
        {
            return false;
        }

        var currentMmY = _layoutResolver.ResolveCoordinate(
            mmBlock.GetPropertyValue("ypos"),
            _layoutResolver.CanvasHeight,
            topBar.CanvasHeight);
        var expectedTopBarY = (int)Math.Round(topBar.CanvasY);
        if (expectedTopBarY > 0)
        {
            return Math.Abs(currentMmY - expectedTopBarY) > 0.5;
        }

        return currentMmY > 0;
    }

    private void SyncMatchmakingDashboardBounds(
        HudScreenDocument screenDocument,
        HudVisualElement topBarContainer,
        VdfBlockNode topBarBlock)
    {
        const int BaseTopBarHeight = 35;
        var mmBlock = screenDocument.RootBlock?.FindBlock("MMDashboard");
        var mmElement = screenDocument.Elements
            .FirstOrDefault(e => string.Equals(e.Id, "MMDashboard", StringComparison.OrdinalIgnoreCase));

        var rawTopBarTall = _layoutResolver.ResolveSize(
            topBarBlock.GetPropertyValue("tall"),
            _layoutResolver.CanvasHeight,
            topBarContainer.CanvasHeight);
        var minCompactTopBarHeight = rawTopBarTall is >= 20 and < BaseTopBarHeight
            ? (int)Math.Ceiling(rawTopBarTall)
            : BaseTopBarHeight;

        var topBarY = Math.Max(0, (int)Math.Round(topBarContainer.CanvasY));
        var topBarHeight = Math.Max(minCompactTopBarHeight, (int)Math.Ceiling(topBarContainer.CanvasHeight));
        var hasMovedTopBarVertically = topBarY > 0;
        var expandedHeight = hasMovedTopBarVertically
            ? topBarHeight
            : Math.Max(minCompactTopBarHeight, (int)Math.Ceiling(topBarContainer.CanvasY + topBarContainer.CanvasHeight));
        var heightText = expandedHeight.ToString(CultureInfo.InvariantCulture);
        var hasUserEditedTopBarChild = screenDocument.Elements.Any(e =>
            string.Equals(e.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase) &&
            e.BoundsModifiedByUser);

        var topBarModified = expandedHeight > minCompactTopBarHeight ||
                             hasMovedTopBarVertically ||
                             hasUserEditedTopBarChild ||
                             topBarContainer.BoundsModifiedByUser;
        if (topBarModified)
        {
            // Conservar pinCorner "2" (PIN_BOTTOMLEFT) y autoResize "1" en TopBar para que, cuando TF2 colapse
            // MMDashboard a collapsed_height "0" (pantalla de carga o dentro de partida), TopBar se deslice y oculte.
            topBarBlock.SetProperty("pinCorner", "2");
            topBarBlock.SetProperty("autoResize", "1");
            // En VGUI2, mouseinputenabled "0" en un panel padre bloquea el mouse de todos sus hijos (FindAGameButton).
            topBarBlock.SetProperty("mouseinputenabled", "1");
        }

        if (hasMovedTopBarVertically)
        {
            // Esquema estilo jullxhud: mover MMDashboard al Y destino y dejar TopBar en ypos="0" compacto
            // para no bloquear otros controles de mainmenuoverride.res.
            topBarBlock.SetProperty("ypos", "0");
            topBarBlock.SetProperty("tall", heightText);
        }

        if (mmBlock is not null)
        {
            if (mmBlock.FindProperty("collapsed_height") is not null)
            {
                mmBlock.SetProperty("collapsed_height", "0");
            }

            if (hasMovedTopBarVertically)
            {
                mmBlock.SetProperty("ypos", topBarY.ToString(CultureInfo.InvariantCulture));
                // Técnica verificada estilo jullxhud: zpos="-1" mantiene MMDashboard por debajo de
                // LoadingDialog / TFStatsSummary / GameUI (zpos >= 0) en pantalla de carga,
                // mientras MainMenuOverride se ajusta a zpos="-2" para quedar detrás en el menú principal.
                mmBlock.SetProperty("zpos", "-1");
                mmBlock.SetProperty("resize_time", "0");
            }
            else if (expandedHeight > minCompactTopBarHeight)
            {
                mmBlock.SetProperty("zpos", "-1");
            }
            else if (mmElement is not null)
            {
                var resetYRaw = topBarContainer.BoundsModifiedByUser && mmElement.CanvasY > 0
                    ? "0"
                    : mmElement.YPosRaw;
                mmBlock.SetProperty("ypos", resetYRaw);
                mmBlock.SetProperty("zpos", mmElement.ZPos.ToString(CultureInfo.InvariantCulture));
            }

            mmBlock.SetProperty("tall", heightText);
            if (mmBlock.FindProperty("expanded_height") is not null)
            {
                mmBlock.SetProperty("expanded_height", heightText);
            }

            if (topBarModified)
            {
                mmBlock.SetProperty("mouseinputenabled", "1");
            }
        }

        if (mmElement is not null)
        {
            mmElement.TallRaw = heightText;
            mmElement.CanvasHeight = expandedHeight;
            if (hasMovedTopBarVertically)
            {
                var yText = topBarY.ToString(CultureInfo.InvariantCulture);
                mmElement.YPosRaw = yText;
                mmElement.CanvasY = topBarY;
            }
        }
    }

    private ResolvedRect ResolveChildMinmodeLocalRect(
        HudVisualElement child,
        VdfBlockNode block,
        HudVisualElement container)
    {
        var refW = child.ParentContainerWidth ?? container.CanvasWidth;
        var refH = child.ParentContainerHeight ?? container.CanvasHeight;

        var mWideRaw = block.GetPropertyValue("wide_minmode") ?? child.WideRaw;
        var mTallRaw = block.GetPropertyValue("tall_minmode") ?? child.TallRaw;
        var mWidth = _layoutResolver.ResolveSize(mWideRaw, refW, child.CanvasWidth);
        var mHeight = _layoutResolver.ResolveSize(mTallRaw, refH, child.CanvasHeight);

        var mXRaw = block.GetPropertyValue("xpos_minmode");
        var mYRaw = block.GetPropertyValue("ypos_minmode");
        var mLocalX = mXRaw is not null
            ? _layoutResolver.ResolveCoordinate(mXRaw, refW, mWidth)
            : child.CanvasX - container.CanvasX;
        var mLocalY = mYRaw is not null
            ? _layoutResolver.ResolveCoordinate(mYRaw, refH, mHeight)
            : child.CanvasY - container.CanvasY;

        return new ResolvedRect(mLocalX, mLocalY, mWidth, mHeight);
    }

    private void SyncExistingContainerMinmodeSize(
        VdfBlockNode containerBlock,
        HudVisualElement container,
        IReadOnlyList<HudVisualElement> children)
    {
        var minWProp = containerBlock.FindProperty("wide_minmode");
        var minHProp = containerBlock.FindProperty("tall_minmode");
        if (minWProp is null && minHProp is null)
        {
            return;
        }

        var requiredMinW = container.CanvasWidth;
        var requiredMinH = container.CanvasHeight;
        foreach (var child in children)
        {
            if (child.SourceBlock is null || ShouldIgnoreChildForContainerLayout(child, container))
            {
                continue;
            }

            var minRect = ResolveChildMinmodeLocalRect(child, child.SourceBlock, container);
            if (minRect.X < CorruptedContainerMinX || minRect.X >= 9000 || minRect.Width > CorruptedContainerMaxWidth)
            {
                continue;
            }

            requiredMinW = Math.Max(requiredMinW, minRect.X + minRect.Width);
            requiredMinH = Math.Max(requiredMinH, minRect.Y + minRect.Height);
        }

        if (minWProp is not null)
        {
            var currentMinW = _layoutResolver.ResolveSize(minWProp.Value, _layoutResolver.CanvasWidth, container.CanvasWidth);
            if (requiredMinW > currentMinW)
            {
                containerBlock.SetProperty(
                    "wide_minmode",
                    _layoutResolver.ToVguiSize(requiredMinW, _layoutResolver.CanvasWidth, minWProp.Value));
            }
        }

        if (minHProp is not null)
        {
            var currentMinH = _layoutResolver.ResolveSize(minHProp.Value, _layoutResolver.CanvasHeight, container.CanvasHeight);
            if (requiredMinH > currentMinH)
            {
                containerBlock.SetProperty(
                    "tall_minmode",
                    _layoutResolver.ToVguiSize(requiredMinH, _layoutResolver.CanvasHeight, minHProp.Value));
            }
        }
    }

    private void RebaseChildrenToContainer(
        HudScreenDocument screenDocument,
        HudVisualElement container,
        IReadOnlyList<HudVisualElement> children,
        double originShiftX,
        double originShiftY)
    {
        foreach (var child in children)
        {
            if (ShouldIgnoreChildForContainerLayout(child, container))
            {
                continue;
            }

            child.ParentOffsetX = container.CanvasX;
            child.ParentOffsetY = container.CanvasY;
            child.ParentContainerWidth = container.CanvasWidth;
            child.ParentContainerHeight = container.CanvasHeight;

            var localX = child.CanvasX - container.CanvasX;
            var localY = child.CanvasY - container.CanvasY;
            var allowRelative = HudAnchorCalculator.CanChildUseRelativeAnchors(
                child,
                _layoutResolver.CanvasWidth,
                _layoutResolver.CanvasHeight);
            child.XPosRaw = _layoutResolver.ToVguiCoordinate(
                localX, container.CanvasWidth, child.CanvasWidth, child.XPosRaw,
                autoAnchorByZone: false, isHorizontal: true, allowRelativeTokens: allowRelative);
            child.YPosRaw = _layoutResolver.ToVguiCoordinate(
                localY, container.CanvasHeight, child.CanvasHeight, child.YPosRaw,
                autoAnchorByZone: false, isHorizontal: false, allowRelativeTokens: allowRelative);

            if (child.SourceBlock is not null)
            {
                ShiftExistingMinmodeCoordinates(
                    child.SourceBlock,
                    -originShiftX,
                    -originShiftY,
                    container.CanvasWidth,
                    container.CanvasHeight,
                    child.CanvasWidth,
                    child.CanvasHeight,
                    allowRelativeTokens: allowRelative);

                // Ya ajustamos *_minmode manualmente por (-originShiftX, -originShiftY);
                // alinear xpos/ypos antes de SyncElementToVdf evita un segundo delta en minmode.
                child.SourceBlock.SetProperty("xpos", child.XPosRaw);
                child.SourceBlock.SetProperty("ypos", child.YPosRaw);
            }

            SyncElementToVdf(screenDocument, child);
        }
    }

    private void ShiftExistingMinmodeCoordinates(
        VdfBlockNode block,
        double deltaX,
        double deltaY,
        double parentW,
        double parentH,
        double elementW,
        double elementH,
        bool allowRelativeTokens = true)
    {
        if (Math.Abs(deltaX) > 0.01 && block.FindProperty("xpos_minmode") is { } minXProp)
        {
            var prevMinX = _layoutResolver.ResolveCoordinate(minXProp.Value, parentW, elementW);
            var updatedMinX = _layoutResolver.ToVguiCoordinate(
                prevMinX + deltaX, parentW, elementW, minXProp.Value,
                autoAnchorByZone: false, isHorizontal: true, allowRelativeTokens: allowRelativeTokens);
            block.SetProperty("xpos_minmode", updatedMinX);
        }

        if (Math.Abs(deltaY) > 0.01 && block.FindProperty("ypos_minmode") is { } minYProp)
        {
            var prevMinY = _layoutResolver.ResolveCoordinate(minYProp.Value, parentH, elementH);
            var updatedMinY = _layoutResolver.ToVguiCoordinate(
                prevMinY + deltaY, parentH, elementH, minYProp.Value,
                autoAnchorByZone: false, isHorizontal: false, allowRelativeTokens: allowRelativeTokens);
            block.SetProperty("ypos_minmode", updatedMinY);
        }
    }

    private readonly record struct ResolvedHudLayoutContainer(
        VdfDocument LayoutDocument,
        string LayoutPath,
        VdfBlockNode ContainerBlock,
        ResolvedRect Rect);

    private ResolvedHudLayoutContainer? ResolveHudLayoutContainer(
        string screenFilePath,
        string layoutBlockName,
        string? hudRootDirectory = null)
    {
        // Subir desde .../resource/ui/archivo.res hasta la raíz del proyecto para buscar scripts/hudlayout.res
        var dir = new DirectoryInfo(Path.GetDirectoryName(screenFilePath)!);
        string? hudLayoutPath = null;
        for (var i = 0; i < 6 && dir is not null; i++)
        {
            var candidate = Path.Combine(dir.FullName, "scripts", "hudlayout.res");
            if (File.Exists(candidate))
            {
                hudLayoutPath = candidate;
                break;
            }

            dir = dir.Parent;
        }

        if (hudLayoutPath is null && !string.IsNullOrWhiteSpace(hudRootDirectory))
        {
            var rootCandidate = Path.Combine(hudRootDirectory, "scripts", "hudlayout.res");
            if (File.Exists(rootCandidate))
            {
                hudLayoutPath = rootCandidate;
            }
        }

        if (hudLayoutPath is null)
        {
            return null;
        }

        var layoutDoc = _parser.Parse(File.ReadAllText(hudLayoutPath));
        var containerBlock = layoutDoc.FirstRootBlock?.FindBlock(layoutBlockName);
        if (containerBlock is null)
        {
            return null;
        }

        var rect = _layoutResolver.ResolveElement(
            containerBlock.GetPropertyValue("xpos") ?? "0",
            containerBlock.GetPropertyValue("ypos") ?? "0",
            containerBlock.GetPropertyValue("wide") ?? "100",
            containerBlock.GetPropertyValue("tall") ?? "48");

        return new ResolvedHudLayoutContainer(layoutDoc, hudLayoutPath, containerBlock, rect);
    }

    private static (string? Path, bool IsPlatformExcluded) ExtractBaseDirective(string rawDirective)
    {
        if (string.IsNullOrWhiteSpace(rawDirective))
        {
            return (null, false);
        }

        var trimmed = rawDirective.TrimStart();
        if (!trimmed.StartsWith("#base", StringComparison.OrdinalIgnoreCase))
        {
            return (null, false);
        }

        if (trimmed.Length > 5 && !char.IsWhiteSpace(trimmed[5]))
        {
            return (null, false);
        }

        var afterKeyword = trimmed[5..].TrimStart();
        if (string.IsNullOrWhiteSpace(afterKeyword))
        {
            return (null, false);
        }

        string? extractedPath;
        string remainder;

        if (afterKeyword[0] == '"')
        {
            var closingQuote = afterKeyword.IndexOf('"', 1);
            if (closingQuote <= 1)
            {
                return (null, false);
            }

            extractedPath = afterKeyword[1..closingQuote];
            remainder = afterKeyword[(closingQuote + 1)..];
        }
        else
        {
            var commentStart = afterKeyword.IndexOf("//", StringComparison.Ordinal);
            var cleanSegment = commentStart >= 0 ? afterKeyword[..commentStart] : afterKeyword;
            var condStart = cleanSegment.IndexOf('[');
            remainder = condStart >= 0 ? cleanSegment[condStart..] : string.Empty;
            var pathPart = condStart >= 0 ? cleanSegment[..condStart] : cleanSegment;
            extractedPath = pathPart.Trim();
        }

        // Quitar comentarios inline y evaluar condición de plataforma opcional (ej. [$OSX], [$X360], [$WIN32])
        var inlineComment = remainder.IndexOf("//", StringComparison.Ordinal);
        var cleanRemainder = (inlineComment >= 0 ? remainder[..inlineComment] : remainder).Trim();
        var bracketStart = cleanRemainder.IndexOf('[');
        if (bracketStart >= 0)
        {
            var bracketEnd = cleanRemainder.IndexOf(']', bracketStart);
            var condition = bracketEnd > bracketStart
                ? cleanRemainder[bracketStart..(bracketEnd + 1)]
                : cleanRemainder[bracketStart..];

            if ((condition.Contains("$X360", StringComparison.OrdinalIgnoreCase) ||
                 condition.Contains("$OSX", StringComparison.OrdinalIgnoreCase) ||
                 condition.Contains("$LINUX", StringComparison.OrdinalIgnoreCase)) &&
                !condition.Contains("$WIN32", StringComparison.OrdinalIgnoreCase))
            {
                return (extractedPath, true);
            }
        }

        return string.IsNullOrWhiteSpace(extractedPath)
            ? (null, false)
            : (extractedPath.Trim(), false);
    }

    private static bool IsVisualElementBlock(VdfBlockNode block)
    {
        if (string.IsNullOrWhiteSpace(block.Key) ||
            block.Key.StartsWith("if_", StringComparison.OrdinalIgnoreCase) ||
            NonVisualBlockNames.Contains(block.Key) ||
            block.Key.EndsWith("_kv", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(block.Condition) &&
            block.Condition.Contains("$X360", StringComparison.OrdinalIgnoreCase) &&
            !block.Condition.Contains("$WIN32", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return block.FindProperty("ControlName") is not null ||
               block.FindProperty("fieldName") is not null ||
               block.FindProperty("xpos") is not null ||
               block.FindProperty("wide") is not null;
    }

    private HudVisualElement BuildElement(VdfBlockNode block, bool inherited, bool screenHasHiddenUserBlock = false)
    {
        var controlName = block.GetPropertyValue("ControlName") ?? "EditablePanel";
        var fieldName = block.GetPropertyValue("fieldName") ?? block.Key;
        var image = block.GetPropertyValue("image");
        if (string.IsNullOrWhiteSpace(image) &&
            controlName.Contains("ImageButton", StringComparison.OrdinalIgnoreCase) &&
            block.FindBlock("SubImage") is null)
        {
            image = block.GetPropertyValue("image_default")
                ?? block.GetPropertyValue("activeimage")
                ?? block.GetPropertyValue("image_armed")
                ?? block.GetPropertyValue("inactiveimage");
        }
        var labelText = block.GetPropertyValue("labelText");
        var shapeHint = block.GetPropertyValue("tf2studio_shape");

        var kind = InferElementKind(controlName, image, labelText, shapeHint);
        var visible = ParseBoolFlag(block.GetPropertyValue("visible"), defaultValue: true);
        var enabled = ParseBoolFlag(block.GetPropertyValue("enabled"), defaultValue: true);
        var zpos = int.TryParse(block.GetPropertyValue("zpos"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var z)
            ? z
            : 0;
        var alpha = int.TryParse(block.GetPropertyValue("alpha"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var a)
            ? Math.Clamp(a, 0, 255)
            : 255;

        var xposRaw = block.GetPropertyValue("xpos") ?? "0";
        var yposRaw = block.GetPropertyValue("ypos") ?? "0";
        var wideRaw = block.GetPropertyValue("wide") ?? "80";
        var tallRaw = block.GetPropertyValue("tall") ?? "32";

        if (string.Equals(block.Key, "Sheet", StringComparison.OrdinalIgnoreCase) &&
            block.FindProperty("wide") is null &&
            block.FindProperty("tabwidth") is not null)
        {
            var tabIndent = int.TryParse(block.GetPropertyValue("tabxindent"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ti) ? ti : 80;
            var tabDelta = int.TryParse(block.GetPropertyValue("tabxdelta"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var td) ? td : 10;
            var tabWidth = int.TryParse(block.GetPropertyValue("tabwidth"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var tw) ? tw : 240;
            var tabHeight = int.TryParse(block.GetPropertyValue("tabheight"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var th) ? th : 20;
            var yOffset = int.TryParse(block.GetPropertyValue("yoffset"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var yo) ? yo : 14;
            xposRaw = tabIndent.ToString(CultureInfo.InvariantCulture);
            yposRaw = yOffset.ToString(CultureInfo.InvariantCulture);
            wideRaw = (tabWidth * 2 + tabDelta).ToString(CultureInfo.InvariantCulture);
            tallRaw = (tabHeight + 8).ToString(CultureInfo.InvariantCulture);
        }

        var isHiddenByUser = ParseBoolFlag(block.GetPropertyValue("tf2studio_hidden"), defaultValue: false);
        if (isHiddenByUser)
        {
            visible = false;
            var restoreRaw = block.GetPropertyValue("tf2studio_restore_bounds");
            if (!string.IsNullOrWhiteSpace(restoreRaw))
            {
                var parts = restoreRaw.Split('|');
                if (parts.Length >= 6)
                {
                    xposRaw = parts[0];
                    yposRaw = parts[1];
                    wideRaw = parts[2];
                    tallRaw = parts[3];
                    enabled = parts[4] != "0";
                    if (int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out var restoredAlpha))
                    {
                        alpha = Math.Clamp(restoredAlpha, 0, 255);
                    }
                }
            }

            // Si un proyecto previo ocultó TopBar por error, recuperarlo para no ocultar FindAGameButton ni PartySlot0..5
            if (string.Equals(block.Key, "TopBar", StringComparison.OrdinalIgnoreCase))
            {
                isHiddenByUser = false;
                visible = true;
                enabled = true;
                alpha = 255;
                if (string.IsNullOrWhiteSpace(restoreRaw))
                {
                    xposRaw = "cs-0.5";
                    yposRaw = "0";
                    wideRaw = "f0";
                    tallRaw = "35";
                }
            }

            // Si un contenedor corrupto previo contaminó las cotas restauradas, acotarlas al crear el elemento
            var resolvedHiddenRect = _layoutResolver.ResolveElement(xposRaw, yposRaw, wideRaw, tallRaw);
            if (resolvedHiddenRect.X < CorruptedContainerMinX || resolvedHiddenRect.X >= 9000)
            {
                xposRaw = "0";
            }

            if (resolvedHiddenRect.Width > CorruptedContainerMaxWidth ||
                (string.IsNullOrWhiteSpace(restoreRaw) && resolvedHiddenRect.Width <= 0))
            {
                wideRaw = "64";
            }

            if (resolvedHiddenRect.Height > CorruptedContainerMaxWidth ||
                (string.IsNullOrWhiteSpace(restoreRaw) && resolvedHiddenRect.Height <= 0))
            {
                tallRaw = "64";
            }
        }
        else if (screenHasHiddenUserBlock &&
                 (SiblingParentContainerNames.Contains(block.Key) ||
                  PromotedParentContainerNames.Contains(block.Key) ||
                  HudLayoutContainersByFileName.Values.Contains(block.Key, StringComparer.OrdinalIgnoreCase)))
        {
            var containerRect = _layoutResolver.ResolveElement(xposRaw, yposRaw, wideRaw, tallRaw);
            if (IsCorruptedContainerRect(containerRect))
            {
                if (DefaultContainerBounds.TryGetValue(block.Key, out var defaults))
                {
                    xposRaw = defaults.XPos;
                    yposRaw = defaults.YPos;
                    wideRaw = defaults.Wide;
                    tallRaw = defaults.Tall;
                }
                else
                {
                    if (containerRect.X < CorruptedContainerMinX)
                    {
                        xposRaw = "0";
                    }

                    if (containerRect.Width > CorruptedContainerMaxWidth)
                    {
                        wideRaw = "250";
                    }
                }
            }
        }

        var borderName = block.GetPropertyValue("border");
        var borderDefault = block.GetPropertyValue("border_default");
        var borderArmed = block.GetPropertyValue("border_armed");
        var paintBorderProp = block.GetPropertyValue("paintborder");
        bool? paintBorder = paintBorderProp is null
            ? null
            : ParseBoolFlag(paintBorderProp, defaultValue: true);
        var paintBgProp = block.GetPropertyValue("paintbackground");
        bool? paintBackground = paintBgProp is null
            ? null
            : ParseBoolFlag(paintBgProp, defaultValue: true);
        var paintBackgroundTypeRaw = block.GetPropertyValue("PaintBackgroundType");
        var defaultBgRaw = block.GetPropertyValue("defaultBgColor_override");
        var armedBgRaw = block.GetPropertyValue("armedBgColor_override");
        var depressedBgRaw = block.GetPropertyValue("depressedBgColor_override");
        var defaultFgRaw = block.GetPropertyValue("defaultFgColor_override");
        var armedFgRaw = block.GetPropertyValue("armedFgColor_override");
        var depressedFgRaw = block.GetPropertyValue("depressedFgColor_override");
        var imageArmedColorRaw = block.GetPropertyValue("image_armedcolor");

        var isDamageAccount = string.Equals(block.Key, "CDamageAccountPanel", StringComparison.OrdinalIgnoreCase);
        var isKillfeed = string.Equals(block.Key, "HudDeathNotice", StringComparison.OrdinalIgnoreCase);

        var positiveColor = block.GetPropertyValue("PositiveColor");
        var negativeColor = block.GetPropertyValue("NegativeColor");
        var deltaLifetime = block.GetPropertyValue("delta_lifetime");
        var deltaFont = block.GetPropertyValue("delta_item_font");
        var deltaFontBig = block.GetPropertyValue("delta_item_font_big");
        var textX = block.GetPropertyValue("text_x");
        var textY = block.GetPropertyValue("text_y");
        var deltaEndY = block.GetPropertyValue("delta_item_end_y");

        var maxNotices = int.TryParse(block.GetPropertyValue("MaxDeathNotices"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var mn) ? Math.Clamp(mn, 1, 20) : 4;
        var lineHeight = int.TryParse(block.GetPropertyValue("LineHeight"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var lh) ? Math.Clamp(lh, 8, 64) : 16;
        var lineSpacing = int.TryParse(block.GetPropertyValue("LineSpacing"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ls) ? Math.Clamp(ls, 0, 32) : 4;
        var cornerGap = int.TryParse(block.GetPropertyValue("CornerGap") ?? block.GetPropertyValue("CornerRadius"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var cg) ? Math.Clamp(cg, 0, 24) : 3;
        var rightJustify = ParseBoolFlag(block.GetPropertyValue("RightJustify"), defaultValue: true);
        var baseBgColor = block.GetPropertyValue("BaseBackgroundColor");
        var localBgColor = block.GetPropertyValue("LocalBackgroundColor");
        var teamBlueColor = block.GetPropertyValue("TeamBlue");
        var teamRedColor = block.GetPropertyValue("TeamRed");
        var iconColor = block.GetPropertyValue("IconColor");
        var localPlayerColor = block.GetPropertyValue("LocalPlayerColor");
        var iconScale = block.GetPropertyValue("IconScale");

        if (isDamageAccount)
        {
            if (block.FindProperty("xpos") is null)
            {
                xposRaw = "c-70";
            }

            if (block.FindProperty("ypos") is null)
            {
                yposRaw = "c-60";
            }

            if (block.FindProperty("wide") is null)
            {
                wideRaw = "140";
            }

            if (block.FindProperty("tall") is null)
            {
                tallRaw = "64";
            }

            kind = HudElementKind.Text;
            labelText = "-90";
        }

        var font = isDamageAccount
            ? deltaFontBig ?? deltaFont ?? "HudFontMedium"
            : isKillfeed
                ? block.GetPropertyValue("TextFont") ?? block.GetPropertyValue("font")
                : block.GetPropertyValue("font");

        var fgColorRaw = isDamageAccount
            ? negativeColor ?? positiveColor ?? "255 0 0 255"
            : block.GetPropertyValue("fgcolor_override")
                ?? block.GetPropertyValue("fgcolor")
                ?? block.GetPropertyValue("defaultFgColor_override");

        var bgColorRaw = isKillfeed
            ? baseBgColor ?? block.GetPropertyValue("bgcolor_override")
            : block.GetPropertyValue("bgcolor_override")
                ?? block.GetPropertyValue("bgcolor")
                ?? block.GetPropertyValue("defaultBgColor_override");

        return new HudVisualElement
        {
            Id = block.Key,
            ControlName = controlName,
            FieldName = fieldName,
            FriendlyName = HudControlDisplayNames.GetFriendlyName(
                block.Key,
                fieldName,
                controlName,
                labelText,
                image,
                block.GetPropertyValue("Command"),
                kind),
            Kind = kind,
            XPosRaw = xposRaw,
            YPosRaw = yposRaw,
            WideRaw = wideRaw,
            TallRaw = tallRaw,
            XPosMinmodeRaw = block.GetPropertyValue("xpos_minmode"),
            YPosMinmodeRaw = block.GetPropertyValue("ypos_minmode"),
            WideMinmodeRaw = block.GetPropertyValue("wide_minmode"),
            TallMinmodeRaw = block.GetPropertyValue("tall_minmode"),
            FontMinmode = block.GetPropertyValue("font_minmode"),
            Visible = visible,
            Enabled = enabled,
            ZPos = zpos,
            FgColorRaw = fgColorRaw,
            BgColorRaw = bgColorRaw,
            FillColorRaw = block.GetPropertyValue("fillcolor"),
            DefaultBgColorRaw = defaultBgRaw,
            ArmedBgColorRaw = armedBgRaw,
            DepressedBgColorRaw = depressedBgRaw,
            DefaultFgColorRaw = defaultFgRaw,
            ArmedFgColorRaw = armedFgRaw,
            DepressedFgColorRaw = depressedFgRaw,
            Font = font,
            LabelText = labelText,
            CommandRaw = string.Equals(shapeHint, "action_button", StringComparison.OrdinalIgnoreCase)
                ? Tf2MenuActionCatalog.NormalizeCommand(block.GetPropertyValue("Command"))
                : block.GetPropertyValue("Command"),
            TextAlignmentRaw = isDamageAccount ? "center" : block.GetPropertyValue("textAlignment"),
            Image = image,
            ImageDrawColorRaw = block.GetPropertyValue("drawColor")
                ?? block.GetPropertyValue("image_drawcolor"),
            ImageArmedColorRaw = imageArmedColorRaw,
            ScaleImage = ParseBoolFlag(block.GetPropertyValue("scaleImage"), defaultValue: false),
            Alpha = alpha,
            BorderName = borderName,
            BorderDefaultName = borderDefault,
            BorderArmedName = borderArmed,
            PaintBorder = paintBorder,
            PaintBackground = paintBackground,
            PaintBackgroundTypeRaw = paintBackgroundTypeRaw,
            PinToSibling = block.GetPropertyValue("pin_to_sibling"),
            PinToSiblingCorner = block.GetPropertyValue("pin_to_sibling_corner"),
            PinCornerToSibling = block.GetPropertyValue("pin_corner_to_sibling"),
            PositiveColorRaw = positiveColor,
            NegativeColorRaw = negativeColor,
            DeltaLifetimeRaw = deltaLifetime,
            DeltaItemFont = deltaFont,
            DeltaItemFontBig = deltaFontBig,
            TextXRaw = textX,
            TextYRaw = textY,
            DeltaItemEndYRaw = deltaEndY,
            MaxDeathNotices = maxNotices,
            LineHeight = lineHeight,
            LineSpacing = lineSpacing,
            CornerGap = cornerGap,
            RightJustify = rightJustify,
            IconScaleRaw = iconScale,
            BaseBackgroundColorRaw = baseBgColor,
            LocalBackgroundColorRaw = localBgColor,
            TeamBlueColorRaw = teamBlueColor,
            TeamRedColorRaw = teamRedColor,
            IconColorRaw = iconColor,
            LocalPlayerColorRaw = localPlayerColor,
            ProportionalToParent = ParseBoolFlag(block.GetPropertyValue("proportionaltoparent"), defaultValue: false),
            IsInheritedFromBase = inherited,
            IsAddedByEditor = block.Key.StartsWith("TF2Studio_", StringComparison.OrdinalIgnoreCase),
            IsHiddenByUser = isHiddenByUser,
            SourceBlock = block
        };
    }

    private static bool ShouldLockAsRootScreenContainer(HudVisualElement element, string? rootBlockKey)
    {
        if (PromotedParentContainerNames.Contains(element.Id) ||
            SiblingParentContainerNames.Contains(element.Id))
        {
            return false;
        }

        if (RootLockedContainerNames.Contains(element.Id) ||
            (!string.IsNullOrWhiteSpace(element.FieldName) && RootLockedContainerNames.Contains(element.FieldName)))
        {
            return true;
        }

        var isRootNamed = !string.IsNullOrWhiteSpace(rootBlockKey) &&
                          string.Equals(element.Id, rootBlockKey, StringComparison.OrdinalIgnoreCase);

        return (isRootNamed || string.Equals(element.ControlName, "Frame", StringComparison.OrdinalIgnoreCase)) &&
               element.CanvasWidth >= VguiLayoutResolver.DefaultCanvasWidth - 4 &&
               element.CanvasHeight >= VguiLayoutResolver.DefaultCanvasHeight - 4 &&
               Math.Abs(element.CanvasX) <= 2 &&
               Math.Abs(element.CanvasY) <= 2;
    }

    public static void PopulateSubElements(
        VguiLayoutResolver layoutResolver,
        HudVisualElement parent,
        VdfBlockNode block,
        double? containerWidth = null,
        double? containerHeight = null,
        bool useMinmode = false)
    {
        ArgumentNullException.ThrowIfNull(layoutResolver);
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(block);

        parent.SubElements.Clear();
        if (IsSpecialPreviewControl(parent))
        {
            PopulateSpecialPreviewSubElements(parent);
            return;
        }

        if (string.Equals(parent.Id, "RankPanel", StringComparison.OrdinalIgnoreCase))
        {
            PopulateRankPanelSubElements(parent);
            OverlayModifiedNestedChildrenOnSubElements(parent);
            return;
        }

        if (string.Equals(parent.Id, "EventPromo", StringComparison.OrdinalIgnoreCase))
        {
            PopulateEventPromoSubElements(layoutResolver, parent, block);
            OverlayModifiedNestedChildrenOnSubElements(parent);
            return;
        }

        if (string.Equals(parent.Id, "FriendsContainer", StringComparison.OrdinalIgnoreCase))
        {
            PopulateFriendsContainerSubElements(layoutResolver, parent, block);
            OverlayModifiedNestedChildrenOnSubElements(parent);
            return;
        }

        var effectiveBlock = block.Blocks.Any(IsVisualElementBlock)
            ? block
            : parent.PreviewTemplateBlock ?? block;

        CollectSubElementsRecursive(
            layoutResolver,
            parent,
            effectiveBlock,
            offsetX: 0,
            offsetY: 0,
            containerWidth: containerWidth ?? parent.CanvasWidth,
            containerHeight: containerHeight ?? parent.CanvasHeight,
            inheritedDrawColor: parent.ImageDrawColorRaw,
            useMinmode: useMinmode,
            depth: 0);

        OverlayModifiedNestedChildrenOnSubElements(parent);
    }

    private static void SyncWindowsConditionalBoundsOverride(VdfBlockNode targetBlock, string key, string value)
    {
        foreach (var prop in targetBlock.Properties)
        {
            if (!string.Equals(prop.Key, key, StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(prop.Condition))
            {
                continue;
            }

            if ((prop.Condition.Contains("!$", StringComparison.OrdinalIgnoreCase) &&
                 prop.Condition.Contains("POSIX", StringComparison.OrdinalIgnoreCase)) ||
                (prop.Condition.Contains("$WIN32", StringComparison.OrdinalIgnoreCase) &&
                 !prop.Condition.Contains("!$", StringComparison.OrdinalIgnoreCase)))
            {
                prop.Value = value;
                prop.IsModified = true;
            }
        }
    }

    private static void OverlayModifiedNestedChildrenOnSubElements(HudVisualElement parent)
    {
        if (parent.NestedChildren.Count == 0 || parent.SubElements.Count == 0)
        {
            return;
        }

        var matched = new HashSet<HudSubElementPreview>(ReferenceEqualityComparer.Instance);
        OverlayModifiedNestedChildrenRecursive(parent, parent, matched);
    }

    private static void OverlayModifiedNestedChildrenRecursive(
        HudVisualElement rootParent,
        HudVisualElement current,
        HashSet<HudSubElementPreview> matched)
    {
        foreach (var child in current.NestedChildren)
        {
            var match = rootParent.SubElements.FirstOrDefault(s =>
                !matched.Contains(s) &&
                string.Equals(s.Id, child.Id, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                matched.Add(match);
                if (child.HasOwnVisualEdits)
                {
                    match.X = child.CanvasX - rootParent.CanvasX;
                    match.Y = child.CanvasY - rootParent.CanvasY;
                    match.Width = child.CanvasWidth;
                    match.Height = child.CanvasHeight;
                    match.ZPos = child.ZPos;
                    match.Visible = child.Visible;
                    match.Font = child.Font;
                    match.LabelText = child.LabelText;
                    match.TextAlignmentRaw = child.TextAlignmentRaw;
                    match.Image = child.Image;
                    match.ScaleImage = child.ScaleImage;
                    match.ImageDrawColorRaw = child.ImageDrawColorRaw;
                    match.BorderName = child.BorderName ?? child.BorderDefaultName;
                    match.FgColorRaw = child.FgColorRaw;
                    match.BgColorRaw = child.BgColorRaw ?? child.FillColorRaw;
                }
            }

            if (child.NestedChildren.Count > 0)
            {
                OverlayModifiedNestedChildrenRecursive(rootParent, child, matched);
            }
        }
    }

    private static void SyncImageButtonStateProperties(
        VdfBlockNode buttonBlock,
        string? newImagePath,
        bool scaleImage,
        bool scaleModified)
    {
        if (!string.IsNullOrWhiteSpace(newImagePath))
        {
            SyncImageButtonStateKeys(buttonBlock, newImagePath);
        }

        if (scaleModified &&
            (buttonBlock.FindProperty("scaleImage") is not null ||
             string.Equals(buttonBlock.GetPropertyValue("ControlName"), "CExImageButton", StringComparison.OrdinalIgnoreCase)))
        {
            buttonBlock.SetProperty("scaleImage", scaleImage ? "1" : "0");
        }
    }

    private static void SyncImageButtonStateKeys(VdfBlockNode targetBlock, string imagePath)
    {
        var isImageButton = string.Equals(
                                targetBlock.GetPropertyValue("ControlName"),
                                "CExImageButton",
                                StringComparison.OrdinalIgnoreCase) ||
                            targetBlock.FindProperty("image_default") is not null ||
                            targetBlock.FindProperty("image_armed") is not null ||
                            targetBlock.FindProperty("image_selected") is not null ||
                            targetBlock.FindProperty("image_depressed") is not null;

        if (isImageButton)
        {
            foreach (var stateKey in new[] { "image_default", "image_armed", "image_selected", "image_depressed" })
            {
                targetBlock.SetProperty(stateKey, imagePath);
            }
        }

        foreach (var optionalKey in new[] { "teambg_2", "teambg_3", "teambg_2_lodef", "teambg_3_lodef", "activeimage", "inactiveimage" })
        {
            if (targetBlock.FindProperty(optionalKey) is not null)
            {
                targetBlock.SetProperty(optionalKey, imagePath);
            }
        }
    }

    private static void CollectSubElementsRecursive(
        VguiLayoutResolver layoutResolver,
        HudVisualElement parent,
        VdfBlockNode containerBlock,
        double offsetX,
        double offsetY,
        double containerWidth,
        double containerHeight,
        string? inheritedDrawColor,
        bool useMinmode,
        int depth)
    {
        if (depth > 3)
        {
            return;
        }

        foreach (var subBlock in containerBlock.Blocks)
        {
            if (!IsVisualElementBlock(subBlock))
            {
                continue;
            }

            var subControl = subBlock.GetPropertyValue("ControlName") ?? "EditablePanel";
            var subRect = layoutResolver.ResolveElement(
                subBlock.GetPropertyValue("xpos") ?? "0",
                subBlock.GetPropertyValue("ypos") ?? "0",
                subBlock.GetPropertyValue("wide") ?? "16",
                subBlock.GetPropertyValue("tall") ?? "16",
                subBlock.GetPropertyValue("xpos_minmode"),
                subBlock.GetPropertyValue("ypos_minmode"),
                subBlock.GetPropertyValue("wide_minmode"),
                subBlock.GetPropertyValue("tall_minmode"),
                useMinmode,
                Math.Max(16, containerWidth),
                Math.Max(16, containerHeight));

            var subDrawColor = subBlock.GetPropertyValue("drawColor")
                ?? subBlock.GetPropertyValue("image_drawcolor")
                ?? subBlock.GetPropertyValue("iconColor")
                ?? (string.Equals(subBlock.Key, "SubImage", StringComparison.OrdinalIgnoreCase)
                    ? inheritedDrawColor
                    : null);

            var subVisible = ParseBoolFlag(subBlock.GetPropertyValue("visible"), defaultValue: true);
            var subZPos = int.TryParse(subBlock.GetPropertyValue("zpos"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var sz)
                ? sz
                : depth;

            var absX = offsetX + subRect.X;
            var absY = offsetY + subRect.Y;

            parent.SubElements.Add(new HudSubElementPreview
            {
                Id = subBlock.Key,
                ControlName = subControl,
                X = absX,
                Y = absY,
                Width = subRect.Width,
                Height = subRect.Height,
                ZPos = subZPos,
                Visible = subVisible,
                Font = useMinmode
                    ? subBlock.GetPropertyValue("font_minmode") ?? subBlock.GetPropertyValue("font")
                    : subBlock.GetPropertyValue("font"),
                LabelText = subBlock.GetPropertyValue("labelText"),
                TextAlignmentRaw = subBlock.GetPropertyValue("textAlignment"),
                Image = subBlock.GetPropertyValue("image") ?? subBlock.GetPropertyValue("icon"),
                ScaleImage = ParseBoolFlag(subBlock.GetPropertyValue("scaleImage"), defaultValue: true),
                ImageDrawColorRaw = subDrawColor,
                BorderName = subBlock.GetPropertyValue("border")
                    ?? subBlock.GetPropertyValue("border_default"),
                FgColorRaw = subBlock.GetPropertyValue("fgcolor_override")
                    ?? subBlock.GetPropertyValue("fgcolor")
                    ?? subBlock.GetPropertyValue("defaultFgColor_override")
                    ?? subBlock.GetPropertyValue("image_drawcolor"),
                BgColorRaw = subBlock.GetPropertyValue("bgcolor_override")
                    ?? subBlock.GetPropertyValue("bgcolor")
                    ?? subBlock.GetPropertyValue("defaultBgColor_override")
                    ?? subBlock.GetPropertyValue("fillcolor")
            });

            if (subVisible && subBlock.Blocks.Any(IsVisualElementBlock))
            {
                CollectSubElementsRecursive(
                    layoutResolver,
                    parent,
                    subBlock,
                    absX,
                    absY,
                    subRect.Width,
                    subRect.Height,
                    subDrawColor,
                    useMinmode,
                    depth + 1);
            }
        }
    }

    public void PopulateNestedChildren(
        VguiLayoutResolver layoutResolver,
        HudVisualElement parent,
        VdfBlockNode containerBlock,
        bool isTemplateOnly,
        bool useMinmode,
        int depth)
    {
        if (depth == 0 && string.Equals(parent.Id, "RankPanel", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var previouslyMaterializedIds = parent.NestedChildren
            .Where(c => c.IsMaterializedByEditor)
            .Select(c => c.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        parent.NestedChildren.Clear();
        if (depth >= 3)
        {
            return;
        }

        if (depth == 0 && string.Equals(parent.Id, "EventPromo", StringComparison.OrdinalIgnoreCase))
        {
            PopulateSimplifiedEventPromoChildren(layoutResolver, parent, containerBlock, isTemplateOnly, useMinmode);
            return;
        }

        var isFriendsContainer = depth == 0 && string.Equals(parent.Id, "FriendsContainer", StringComparison.OrdinalIgnoreCase);

        foreach (var subBlock in containerBlock.Blocks)
        {
            if (!IsVisualElementBlock(subBlock))
            {
                continue;
            }

            if (isFriendsContainer &&
                (string.Equals(subBlock.Key, "InnerShadow", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(subBlock.Key, "BelowDarken", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var realChildBlock = !isTemplateOnly && !parent.IsInheritedFromBase && parent.BaseMergedBlock is not null
                ? parent.SourceBlock?.FindBlock(subBlock.Key)
                : null;
            var baseChildBlock = !isTemplateOnly && parent.BaseMergedBlock is not null
                ? parent.BaseMergedBlock.FindBlock(subBlock.Key)
                : null;
            var childIsInherited = parent.IsInheritedFromBase || isTemplateOnly ||
                (!parent.IsInheritedFromBase && parent.BaseMergedBlock is not null && realChildBlock is null);

            var child = BuildElement(subBlock, inherited: childIsInherited, screenHasHiddenUserBlock: false);
            if (realChildBlock is not null)
            {
                child.SourceBlock = realChildBlock;
                child.BaseMergedBlock = baseChildBlock;
                if (baseChildBlock is not null && subBlock.Blocks.Any(IsVisualElementBlock))
                {
                    child.PreviewTemplateBlock = subBlock;
                }
            }
            else if (baseChildBlock is not null)
            {
                child.BaseMergedBlock = baseChildBlock;
            }
            var childRect = layoutResolver.ResolveElement(
                child.XPosRaw,
                child.YPosRaw,
                child.WideRaw,
                child.TallRaw,
                child.XPosMinmodeRaw,
                child.YPosMinmodeRaw,
                child.WideMinmodeRaw,
                child.TallMinmodeRaw,
                useMinmode,
                Math.Max(16, parent.CanvasWidth),
                Math.Max(16, parent.CanvasHeight));

            child.IsNestedChild = true;
            child.IsMaterializedByEditor = previouslyMaterializedIds.Contains(child.Id) && string.IsNullOrWhiteSpace(child.Image);
            child.ParentContainerId = parent.Id;
            child.ParentContainerElement = parent;
            child.ParentOffsetX = parent.CanvasX;
            child.ParentOffsetY = parent.CanvasY;
            child.ParentContainerWidth = parent.CanvasWidth;
            child.ParentContainerHeight = parent.CanvasHeight;
            child.CanvasX = Math.Round(parent.CanvasX + childRect.X, 1);
            child.CanvasY = Math.Round(parent.CanvasY + childRect.Y, 1);
            child.CanvasWidth = childRect.Width;
            child.CanvasHeight = childRect.Height;

            if (isFriendsContainer && string.Equals(child.Id, "TitleLabel", StringComparison.OrdinalIgnoreCase))
            {
                child.FriendlyName = "Título";
            }

            if (subBlock.Blocks.Any(IsVisualElementBlock) && !isFriendsContainer)
            {
                PopulateSubElements(layoutResolver, child, subBlock, child.CanvasWidth, child.CanvasHeight, useMinmode);
                PopulateNestedChildren(layoutResolver, child, subBlock, isTemplateOnly, useMinmode, depth + 1);
            }

            parent.NestedChildren.Add(child);
        }
    }

    public static void RefreshNestedChildrenLayout(
        VguiLayoutResolver layoutResolver,
        HudVisualElement parent,
        bool useMinmode)
    {
        foreach (var child in parent.NestedChildren)
        {
            var rect = layoutResolver.ResolveElement(
                child.XPosRaw,
                child.YPosRaw,
                child.WideRaw,
                child.TallRaw,
                child.XPosMinmodeRaw,
                child.YPosMinmodeRaw,
                child.WideMinmodeRaw,
                child.TallMinmodeRaw,
                useMinmode,
                Math.Max(16, parent.CanvasWidth),
                Math.Max(16, parent.CanvasHeight));

            child.ParentOffsetX = parent.CanvasX;
            child.ParentOffsetY = parent.CanvasY;
            child.ParentContainerWidth = parent.CanvasWidth;
            child.ParentContainerHeight = parent.CanvasHeight;
            child.CanvasX = Math.Round(parent.CanvasX + rect.X, 1);
            child.CanvasY = Math.Round(parent.CanvasY + rect.Y, 1);
            child.CanvasWidth = rect.Width;
            child.CanvasHeight = rect.Height;

            if (child.SourceBlock is not null && child.SourceBlock.Blocks.Any(IsVisualElementBlock))
            {
                PopulateSubElements(layoutResolver, child, child.SourceBlock, child.CanvasWidth, child.CanvasHeight, useMinmode);
            }

            if (child.NestedChildren.Count > 0)
            {
                RefreshNestedChildrenLayout(layoutResolver, child, useMinmode);
            }
        }
    }

    private static void RebindNestedChildrenSourceBlocks(HudVisualElement parent, VdfBlockNode parentBlock)
    {
        foreach (var child in parent.NestedChildren)
        {
            var matched = parentBlock.FindBlock(child.Id);
            if (matched is not null)
            {
                child.SourceBlock = matched;
                child.IsInheritedFromBase = false;
                RebindNestedChildrenSourceBlocks(child, matched);
            }
        }
    }

    private static readonly string[] EngineerSlotPrefixes = ["sentry", "dispenser", "tele_entrance", "tele_exit"];
    private static readonly string[] SpyClassPrefixes = ["scout", "soldier", "pyro", "demoman", "heavy", "engineer", "medic", "sniper", "spy"];

    private VdfBlockNode? TryResolveClassMenuCardTemplateBlock(
        string screenFilePath,
        string elementId,
        Dictionary<string, VdfBlockNode> cache)
    {
        var dir = Path.GetDirectoryName(screenFilePath);
        if (string.IsNullOrWhiteSpace(dir))
        {
            return null;
        }

        var screenFileName = Path.GetFileName(screenFilePath);
        var cardFileName = ResolveClassMenuCardFileName(screenFileName, elementId);
        if (string.IsNullOrWhiteSpace(cardFileName))
        {
            return null;
        }

        var candidatePath = Path.GetFullPath(Path.Combine(dir, cardFileName));
        if (!File.Exists(candidatePath))
        {
            return null;
        }

        if (cache.TryGetValue(candidatePath, out var cached))
        {
            return cached;
        }

        var merged = LoadMergedCardTemplateRoot(candidatePath, depth: 0);
        if (merged is not null)
        {
            cache[candidatePath] = merged;
        }

        return merged;
    }

    private static string? ResolveClassMenuCardFileName(string screenFileName, string elementId)
    {
        if (string.Equals(screenFileName, "hudmenuengybuild.res", StringComparison.OrdinalIgnoreCase))
        {
            return ResolveIndexedSlotFile(elementId,
                ("active_item_", "_active.res"),
                ("already_built_item_", "_already_built.res"),
                ("cant_afford_item_", "_cant_afford.res"),
                ("unavailable_item_", "_unavailable.res"));
        }

        if (string.Equals(screenFileName, "hudmenuengydestroy.res", StringComparison.OrdinalIgnoreCase))
        {
            return ResolveIndexedSlotFile(elementId,
                ("active_item_", "_active.res"),
                ("inactive_item_", "_inactive.res"),
                ("unavailable_item_", "_inactive.res"));
        }

        if (string.Equals(screenFileName, "hudmenuspydisguise.res", StringComparison.OrdinalIgnoreCase))
        {
            return ResolveIndexedClassFile(elementId,
                ("class_item_red_", "_red.res"),
                ("class_item_blue_", "_blue.res"));
        }

        return null;
    }

    private static string? ResolveIndexedSlotFile(string elementId, params (string Prefix, string Suffix)[] mappings)
    {
        foreach (var (prefix, suffix) in mappings)
        {
            if (elementId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(elementId[prefix.Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) &&
                index >= 1 && index <= EngineerSlotPrefixes.Length)
            {
                return $"{EngineerSlotPrefixes[index - 1]}{suffix}";
            }
        }

        return null;
    }

    private static string? ResolveIndexedClassFile(string elementId, params (string Prefix, string Suffix)[] mappings)
    {
        foreach (var (prefix, suffix) in mappings)
        {
            if (elementId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(elementId[prefix.Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) &&
                index >= 1 && index <= SpyClassPrefixes.Length)
            {
                return $"{SpyClassPrefixes[index - 1]}{suffix}";
            }
        }

        return null;
    }

    private VdfBlockNode? LoadMergedCardTemplateRoot(string cardPath, int depth)
    {
        if (depth >= MaxBaseDepth || !File.Exists(cardPath))
        {
            return null;
        }

        var doc = _parser.Parse(File.ReadAllText(cardPath));
        var merged = new VdfBlockNode("CardPreview");
        var dir = Path.GetDirectoryName(cardPath);

        if (!string.IsNullOrEmpty(dir))
        {
            foreach (var directive in doc.Children.OfType<VdfDirectiveNode>())
            {
                var (baseRel, isPlatformExcluded) = ExtractBaseDirective(directive.RawDirective);
                if (isPlatformExcluded || string.IsNullOrWhiteSpace(baseRel))
                {
                    continue;
                }

                var basePath = ResolveBaseFilePath(dir, hudRootDirectory: null, baseRel);
                if (basePath is not null &&
                    !string.Equals(basePath, Path.GetFullPath(cardPath), StringComparison.OrdinalIgnoreCase) &&
                    LoadMergedCardTemplateRoot(basePath, depth + 1) is { } baseRoot)
                {
                    MergeCardChildBlocks(merged, baseRoot);
                }
            }
        }

        var root = ResolveElementsRootBlock(doc.FirstRootBlock);
        if (root is not null)
        {
            MergeCardChildBlocks(merged, root);
        }

        return merged;
    }

    private static void MergeCardChildBlocks(VdfBlockNode targetRoot, VdfBlockNode sourceRoot)
    {
        foreach (var child in sourceRoot.Blocks)
        {
            var existing = targetRoot.FindBlock(child.Key);
            if (existing is null)
            {
                var clone = new VdfBlockNode(child.Key, child.Condition);
                foreach (var prop in child.Properties)
                {
                    clone.Children.Add(new VdfPropertyNode(prop.Key, prop.Value, prop.Condition));
                }

                targetRoot.AddBlock(clone);
                continue;
            }

            foreach (var prop in child.Properties)
            {
                if (string.IsNullOrWhiteSpace(prop.Condition))
                {
                    existing.SetProperty(prop.Key, prop.Value);
                }
            }
        }
    }

    private static HudElementKind InferElementKind(
        string controlName,
        string? image,
        string? labelText,
        string? shapeHint)
    {
        if (string.Equals(shapeHint, "action_button", StringComparison.OrdinalIgnoreCase))
        {
            return HudElementKind.ActionButton;
        }

        if (string.Equals(shapeHint, "rectangle", StringComparison.OrdinalIgnoreCase))
        {
            return HudElementKind.Rectangle;
        }

        if (string.Equals(shapeHint, "circle", StringComparison.OrdinalIgnoreCase))
        {
            return HudElementKind.Circle;
        }

        if (string.Equals(shapeHint, "gif", StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrWhiteSpace(image) && image.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)))
        {
            return HudElementKind.Gif;
        }

        var isButton = controlName.Contains("Button", StringComparison.OrdinalIgnoreCase);
        if (!isButton &&
            (controlName.Contains("Label", StringComparison.OrdinalIgnoreCase) ||
             (!string.IsNullOrWhiteSpace(labelText) && string.IsNullOrWhiteSpace(image))))
        {
            return HudElementKind.Text;
        }

        if (!isButton &&
            controlName.Contains("Image", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(image))
        {
            return HudElementKind.Image;
        }

        return HudElementKind.Control;
    }

    private static bool ParseBoolFlag(string? value, bool defaultValue)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        return value.Trim() switch
        {
            "0" or "false" or "False" => false,
            "1" or "true" or "True" => true,
            _ => defaultValue
        };
    }

    private static void SetOrClearOptionalProperty(VdfBlockNode block, string key, string? value)
    {
        if (value is not null)
        {
            block.SetProperty(key, value);
        }
    }

    public static void PopulateSpecialPreviewSubElements(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SubElements.Clear();

        if (element.IsDamageAccountPanel)
        {
            element.LabelText = "-90";
            element.FgColorRaw = element.NegativeColorRaw ?? element.FgColorRaw ?? "255 0 0 255";
            element.Font = element.DeltaItemFontBig ?? element.DeltaItemFont ?? element.Font ?? "HudFontMedium";

            element.SubElements.Add(new HudSubElementPreview
            {
                Id = "DamageAccountPositivePreview",
                ControlName = "CExLabel",
                X = Math.Max(4, element.CanvasWidth * 0.55),
                Y = Math.Max(4, element.CanvasHeight * 0.52),
                Width = Math.Max(44, element.CanvasWidth * 0.42),
                Height = Math.Max(20, element.CanvasHeight * 0.42),
                ZPos = 2,
                Visible = true,
                Font = element.DeltaItemFont ?? "HudFontSmall",
                LabelText = "+25",
                TextAlignmentRaw = "center",
                FgColorRaw = element.PositiveColorRaw ?? "0 255 0 255"
            });
            return;
        }

        if (element.IsKillfeedPanel)
        {
            var count = Math.Clamp(element.MaxDeathNotices, 1, 8);
            var rowHeight = Math.Clamp(element.LineHeight, 10, 48);
            var gap = Math.Clamp(element.LineSpacing, 0, 24);
            var rowWidth = Math.Clamp(element.CanvasWidth * 0.34, 150, Math.Max(150, element.CanvasWidth - 8));
            var startX = element.RightJustify ? Math.Max(0, element.CanvasWidth - rowWidth - 4) : 4;
            var samples = new[]
            {
                ("Scout  [Escopeta]  Medic", false),
                ("Tú  [Lanzacohetes]  Heavy", true),
                ("Sniper  [Disparo cabeza]  Spy", false),
                ("Pyro  [Lanzallamas]  Engineer", false)
            };

            for (var i = 0; i < count; i++)
            {
                var (text, isLocal) = samples[i % samples.Length];
                var y = i * (rowHeight + gap);
                if (y + rowHeight > element.CanvasHeight + 2)
                {
                    break;
                }

                element.SubElements.Add(new HudSubElementPreview
                {
                    Id = $"KillfeedRow_{i + 1}",
                    ControlName = "CExLabel",
                    X = startX,
                    Y = y,
                    Width = rowWidth,
                    Height = rowHeight,
                    ZPos = 2,
                    Visible = true,
                    Font = string.IsNullOrWhiteSpace(element.Font) ? "Default" : element.Font,
                    LabelText = text,
                    TextAlignmentRaw = element.RightJustify ? "east" : "west",
                    BgColorRaw = isLocal
                        ? element.LocalBackgroundColorRaw ?? "245 229 196 200"
                        : element.BaseBackgroundColorRaw ?? "46 43 42 220",
                    FgColorRaw = isLocal
                        ? element.LocalPlayerColorRaw ?? "HUDBlack"
                        : (i % 2 == 0
                            ? element.TeamBlueColorRaw ?? "HUDBlueTeamSolid"
                            : element.TeamRedColorRaw ?? "HUDRedTeamSolid")
                });
            }

            return;
        }

        if (IsSectionedListPanel(element))
        {
            PopulateScoreboardListPreviewSubElements(element);
            return;
        }

        if (IsPlayerModelPanel(element))
        {
            PopulatePlayerModelPreviewSubElements(element);
        }
    }

    public static bool IsSpecialPreviewControl(HudVisualElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.IsDamageAccountPanel ||
               element.IsKillfeedPanel ||
               IsSectionedListPanel(element) ||
               IsPlayerModelPanel(element);
    }

    private static bool IsSectionedListPanel(HudVisualElement element) =>
        string.Equals(element.ControlName, "SectionedListPanel", StringComparison.OrdinalIgnoreCase);

    private static bool IsPlayerModelPanel(HudVisualElement element) =>
        string.Equals(element.ControlName, "CTFPlayerModelPanel", StringComparison.OrdinalIgnoreCase);

    private static void PopulateScoreboardListPreviewSubElements(HudVisualElement element)
    {
        var width = Math.Max(48, element.CanvasWidth);
        var height = Math.Max(24, element.CanvasHeight);

        var lineSpacing = 18.0;
        if (element.SourceBlock?.GetPropertyValue("linespacing") is { } lsRaw &&
            double.TryParse(lsRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedLs))
        {
            lineSpacing = Math.Clamp(parsedLs, 12.0, 32.0);
        }

        var lineGap = 5.0;
        if (element.SourceBlock?.GetPropertyValue("linegap") is { } lgRaw &&
            double.TryParse(lgRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedLg))
        {
            lineGap = Math.Clamp(parsedLg, 0.0, 12.0);
        }

        var isRedTeam = element.Id.Contains("red", StringComparison.OrdinalIgnoreCase) ||
                        element.FieldName.Contains("red", StringComparison.OrdinalIgnoreCase);
        var isBlueTeam = !isRedTeam &&
                         (element.Id.Contains("blue", StringComparison.OrdinalIgnoreCase) ||
                          element.FieldName.Contains("blue", StringComparison.OrdinalIgnoreCase));

        var teamHeaderBg = isRedTeam
            ? "145 48 44 195"
            : isBlueTeam
                ? "42 84 128 195"
                : "62 66 74 195";
        var teamHeaderFg = isRedTeam
            ? "255 224 218 255"
            : isBlueTeam
                ? "218 238 255 255"
                : "235 226 202 255";

        var rowFont = string.IsNullOrWhiteSpace(element.Font) ? "ScoreboardSmall" : element.Font;
        var hasCustomTextColor = !string.IsNullOrWhiteSpace(element.FgColorRaw) &&
                                 !string.Equals(element.FgColorRaw.Trim(), "blue", StringComparison.OrdinalIgnoreCase) &&
                                 !string.Equals(element.FgColorRaw.Trim(), "red", StringComparison.OrdinalIgnoreCase);
        var rowTextColor = hasCustomTextColor
            ? element.FgColorRaw!.Trim()
            : "235 226 202 255";

        var headerHeight = Math.Min(height, Math.Max(14.0, lineSpacing - 1.0));
        var innerW = Math.Max(20.0, width - 8.0);
        var rightColW = Math.Clamp(innerW * 0.34, 48.0, 96.0);
        var leftColW = Math.Max(16.0, innerW - rightColW - 4.0);

        element.SubElements.Add(new HudSubElementPreview
        {
            Id = $"{element.Id}_HeaderBg",
            ControlName = "CExLabel",
            X = 2,
            Y = 2,
            Width = width - 4,
            Height = headerHeight,
            ZPos = 1,
            Visible = true,
            Font = "ScoreboardVerySmall",
            LabelText = isRedTeam ? "EQUIPO RED" : isBlueTeam ? "EQUIPO BLU" : "JUGADORES",
            TextAlignmentRaw = "west",
            BgColorRaw = teamHeaderBg,
            FgColorRaw = teamHeaderFg
        });

        element.SubElements.Add(new HudSubElementPreview
        {
            Id = $"{element.Id}_HeaderCols",
            ControlName = "CExLabel",
            X = width - rightColW - 6,
            Y = 2,
            Width = rightColW,
            Height = headerHeight,
            ZPos = 2,
            Visible = true,
            Font = "ScoreboardVerySmall",
            LabelText = "PTS · PING",
            TextAlignmentRaw = "east",
            FgColorRaw = teamHeaderFg
        });

        (string Name, string ScoreAndPing, bool IsLocal)[] samplePlayers = isRedTeam
            ?
            [
                ("Heavy · MannCo", "54   22ms", false),
                ("Pyro · Fuego_M2", "41   29ms", false),
                ("Soldier · Rocket", "33   35ms", false),
                ("Medic · Kritik", "28   40ms", false),
                ("Engineer · Tex", "21   38ms", false),
                ("Spy · Sombras", "16   46ms", false),
                ("Scout · Bonk_01", "11   52ms", false)
            ]
            :
            [
                ("Jugador (Tú) · Scout", "58   19ms", true),
                ("Medic · UberLista", "47   24ms", false),
                ("Soldier · CoheteMX", "38   31ms", false),
                ("Demoman · Sticky", "29   34ms", false),
                ("Sniper · MiraFija", "22   43ms", false),
                ("Heavy · Sandvich", "15   47ms", false),
                ("Pyro · Airblast", "9    55ms", false)
            ];

        var rowStep = lineSpacing + Math.Max(1.0, lineGap * 0.6);
        var currentY = headerHeight + 4.0;
        for (var i = 0; i < 12; i++)
        {
            if (currentY + lineSpacing > height - 2.0)
            {
                break;
            }

            var (playerName, stats, isLocal) = samplePlayers[i % samplePlayers.Length];
            var rowBg = isLocal
                ? "235 226 202 36"
                : (i % 2 == 0 ? "255 255 255 16" : "0 0 0 38");
            var nameFg = isLocal && !hasCustomTextColor
                ? "255 236 168 255"
                : rowTextColor;

            element.SubElements.Add(new HudSubElementPreview
            {
                Id = $"{element.Id}_Row_{i + 1}",
                ControlName = "CExLabel",
                X = 4,
                Y = currentY,
                Width = leftColW,
                Height = lineSpacing,
                ZPos = 2,
                Visible = true,
                Font = rowFont,
                LabelText = playerName,
                TextAlignmentRaw = "west",
                BgColorRaw = rowBg,
                FgColorRaw = nameFg
            });

            element.SubElements.Add(new HudSubElementPreview
            {
                Id = $"{element.Id}_Stats_{i + 1}",
                ControlName = "CExLabel",
                X = 4 + leftColW + 4,
                Y = currentY,
                Width = rightColW,
                Height = lineSpacing,
                ZPos = 3,
                Visible = true,
                Font = rowFont,
                LabelText = stats,
                TextAlignmentRaw = "east",
                FgColorRaw = isLocal ? "255 236 168 255" : "185 194 208 255"
            });

            currentY += rowStep;
        }
    }

    private static void PopulatePlayerModelPreviewSubElements(HudVisualElement element)
    {
        var width = Math.Max(24, element.CanvasWidth);
        var height = Math.Max(24, element.CanvasHeight);

        var imageSide = Math.Clamp(Math.Min(width * 0.78, height * 0.56), 24, 96);
        var imgX = Math.Max(0, (width - imageSide) * 0.5);
        var imgY = Math.Max(4, height * 0.14);

        element.SubElements.Add(new HudSubElementPreview
        {
            Id = $"{element.Id}_ModelPortrait",
            ControlName = "ImagePanel",
            X = imgX,
            Y = imgY,
            Width = imageSide,
            Height = imageSide,
            ZPos = 1,
            Visible = true,
            Image = "../hud/class_scoutred",
            ScaleImage = false
        });

        element.SubElements.Add(new HudSubElementPreview
        {
            Id = $"{element.Id}_Badge3D",
            ControlName = "CExLabel",
            X = 4,
            Y = 4,
            Width = Math.Min(36, Math.Max(24, width - 8)),
            Height = 14,
            ZPos = 2,
            Visible = true,
            Font = "HudFontSmallest",
            LabelText = "3D",
            TextAlignmentRaw = "center",
            BgColorRaw = "15 23 42 190",
            FgColorRaw = "235 226 202 255"
        });
    }

    public static bool MergeBlockIntoDocument(VdfDocument freshDocument, VdfBlockNode updatedBlock)
    {
        ArgumentNullException.ThrowIfNull(freshDocument);
        ArgumentNullException.ThrowIfNull(updatedBlock);

        var freshRoot = freshDocument.FirstRootBlock;
        if (freshRoot is null)
        {
            return false;
        }

        var existingMatch = freshRoot.FindBlock(updatedBlock.Key);
        if (existingMatch is not null)
        {
            var index = freshRoot.Children.IndexOf(existingMatch);
            if (index >= 0)
            {
                updatedBlock.LeadingTrivia = existingMatch.LeadingTrivia;
                updatedBlock.HeaderToBraceTrivia = existingMatch.HeaderToBraceTrivia;
                updatedBlock.ClosingLeadingTrivia = existingMatch.ClosingLeadingTrivia;
                updatedBlock.TrailingTrivia = existingMatch.TrailingTrivia;
                updatedBlock.Condition ??= existingMatch.Condition;
                updatedBlock.KeyQuoted = existingMatch.KeyQuoted;
                freshRoot.Children[index] = updatedBlock;
                return true;
            }
        }

        freshRoot.AddBlock(updatedBlock);
        return true;
    }

    private static void CopyMinmodeContainerProperties(HudVisualElement container, VdfBlockNode targetBlock)
    {
        if (!string.IsNullOrWhiteSpace(container.XPosMinmodeRaw))
        {
            targetBlock.SetProperty("xpos_minmode", container.XPosMinmodeRaw);
        }

        if (!string.IsNullOrWhiteSpace(container.YPosMinmodeRaw))
        {
            targetBlock.SetProperty("ypos_minmode", container.YPosMinmodeRaw);
        }

        if (!string.IsNullOrWhiteSpace(container.WideMinmodeRaw))
        {
            targetBlock.SetProperty("wide_minmode", container.WideMinmodeRaw);
        }

        if (!string.IsNullOrWhiteSpace(container.TallMinmodeRaw))
        {
            targetBlock.SetProperty("tall_minmode", container.TallMinmodeRaw);
        }
    }

    private static void SyncDamageAccountToVdf(VdfBlockNode targetBlock, HudVisualElement element)
    {
        SetOrClearOptionalProperty(targetBlock, "PositiveColor", NormalizeVdfColorValue(element.PositiveColorRaw));
        SetOrClearOptionalProperty(targetBlock, "NegativeColor", NormalizeVdfColorValue(element.NegativeColorRaw));
        SetOrClearOptionalProperty(targetBlock, "delta_lifetime", element.DeltaLifetimeRaw);
        SetOrClearOptionalProperty(targetBlock, "delta_item_font", element.DeltaItemFont);
        SetOrClearOptionalProperty(targetBlock, "delta_item_font_big", element.DeltaItemFontBig);
        SetOrClearOptionalProperty(targetBlock, "text_x", element.TextXRaw);
        SetOrClearOptionalProperty(targetBlock, "text_y", element.TextYRaw);
        SetOrClearOptionalProperty(targetBlock, "delta_item_end_y", element.DeltaItemEndYRaw);
    }

    private void SyncKillfeedToVdf(VdfBlockNode targetBlock, HudVisualElement element)
    {
        var prevXRaw = targetBlock.GetPropertyValue("xpos");
        var prevYRaw = targetBlock.GetPropertyValue("ypos");
        if (!string.Equals(prevXRaw, element.XPosRaw, StringComparison.Ordinal) ||
            !string.Equals(prevYRaw, element.YPosRaw, StringComparison.Ordinal))
        {
            var prevW = _layoutResolver.ResolveSize(targetBlock.GetPropertyValue("wide"), _layoutResolver.CanvasWidth, element.CanvasWidth);
            var prevH = _layoutResolver.ResolveSize(targetBlock.GetPropertyValue("tall"), _layoutResolver.CanvasHeight, element.CanvasHeight);
            var prevX = _layoutResolver.ResolveCoordinate(prevXRaw, _layoutResolver.CanvasWidth, prevW);
            var prevY = _layoutResolver.ResolveCoordinate(prevYRaw, _layoutResolver.CanvasHeight, prevH);
            var nextX = _layoutResolver.ResolveCoordinate(element.XPosRaw, _layoutResolver.CanvasWidth, element.CanvasWidth);
            var nextY = _layoutResolver.ResolveCoordinate(element.YPosRaw, _layoutResolver.CanvasHeight, element.CanvasHeight);

            ShiftExistingMinmodeCoordinates(
                targetBlock,
                nextX - prevX,
                nextY - prevY,
                _layoutResolver.CanvasWidth,
                _layoutResolver.CanvasHeight,
                element.CanvasWidth,
                element.CanvasHeight);
        }

        ClearAnchoringOnManualMove(targetBlock, element, prevXRaw, prevYRaw);

        var allowRelative = HudAnchorCalculator.CanChildUseRelativeAnchors(
            element,
            _layoutResolver.CanvasWidth,
            _layoutResolver.CanvasHeight);
        if (!allowRelative && !element.IsHiddenByUser)
        {
            var coordParentW = element.ParentContainerWidth ?? _layoutResolver.CanvasWidth;
            var coordParentH = element.ParentContainerHeight ?? _layoutResolver.CanvasHeight;

            if (HudAnchorCalculator.UsesRelativeVguiToken(element.XPosRaw))
            {
                element.XPosRaw = _layoutResolver.ToVguiCoordinate(
                    element.CanvasX - element.ParentOffsetX,
                    coordParentW,
                    element.CanvasWidth,
                    element.XPosRaw,
                    autoAnchorByZone: false,
                    isHorizontal: true,
                    allowRelativeTokens: false);
            }

            if (HudAnchorCalculator.UsesRelativeVguiToken(element.YPosRaw))
            {
                element.YPosRaw = _layoutResolver.ToVguiCoordinate(
                    element.CanvasY - element.ParentOffsetY,
                    coordParentH,
                    element.CanvasHeight,
                    element.YPosRaw,
                    autoAnchorByZone: false,
                    isHorizontal: false,
                    allowRelativeTokens: false);
            }

            if (HudAnchorCalculator.UsesRelativeVguiToken(element.WideRaw))
            {
                element.WideRaw = _layoutResolver.ToVguiSize(element.CanvasWidth, coordParentW, previousRaw: null);
            }

            if (HudAnchorCalculator.UsesRelativeVguiToken(element.TallRaw))
            {
                element.TallRaw = _layoutResolver.ToVguiSize(element.CanvasHeight, coordParentH, previousRaw: null);
            }

            if (element.MinmodeBoundsModifiedByUser)
            {
                if (HudAnchorCalculator.UsesRelativeVguiToken(element.XPosMinmodeRaw))
                {
                    var minX = _layoutResolver.ResolveCoordinate(element.XPosMinmodeRaw, coordParentW, element.CanvasWidth);
                    element.XPosMinmodeRaw = _layoutResolver.ToVguiCoordinate(
                        minX, coordParentW, element.CanvasWidth, element.XPosMinmodeRaw,
                        autoAnchorByZone: false, isHorizontal: true, allowRelativeTokens: false);
                }

                if (HudAnchorCalculator.UsesRelativeVguiToken(element.YPosMinmodeRaw))
                {
                    var minY = _layoutResolver.ResolveCoordinate(element.YPosMinmodeRaw, coordParentH, element.CanvasHeight);
                    element.YPosMinmodeRaw = _layoutResolver.ToVguiCoordinate(
                        minY, coordParentH, element.CanvasHeight, element.YPosMinmodeRaw,
                        autoAnchorByZone: false, isHorizontal: false, allowRelativeTokens: false);
                }

                if (HudAnchorCalculator.UsesRelativeVguiToken(element.WideMinmodeRaw))
                {
                    var minW = _layoutResolver.ResolveSize(element.WideMinmodeRaw, coordParentW, element.CanvasWidth);
                    element.WideMinmodeRaw = _layoutResolver.ToVguiSize(minW, coordParentW, previousRaw: null);
                }

                if (HudAnchorCalculator.UsesRelativeVguiToken(element.TallMinmodeRaw))
                {
                    var minH = _layoutResolver.ResolveSize(element.TallMinmodeRaw, coordParentH, element.CanvasHeight);
                    element.TallMinmodeRaw = _layoutResolver.ToVguiSize(minH, coordParentH, previousRaw: null);
                }
            }
        }

        targetBlock.SetProperty("xpos", element.XPosRaw);
        targetBlock.SetProperty("ypos", element.YPosRaw);
        targetBlock.SetProperty("wide", element.WideRaw);
        targetBlock.SetProperty("tall", element.TallRaw);
        if (element.PinToSiblingModifiedByUser)
        {
            if (!string.IsNullOrWhiteSpace(element.PinToSibling))
            {
                targetBlock.SetProperty("pin_to_sibling", element.PinToSibling.Trim());
                if (!string.IsNullOrWhiteSpace(element.PinToSiblingCorner))
                {
                    targetBlock.SetProperty("pin_to_sibling_corner", element.PinToSiblingCorner.Trim());
                }
                else
                {
                    targetBlock.RemoveProperty("pin_to_sibling_corner");
                }

                if (!string.IsNullOrWhiteSpace(element.PinCornerToSibling))
                {
                    targetBlock.SetProperty("pin_corner_to_sibling", element.PinCornerToSibling.Trim());
                }
                else
                {
                    targetBlock.RemoveProperty("pin_corner_to_sibling");
                }
            }
            else
            {
                targetBlock.RemoveProperty("pin_to_sibling");
                targetBlock.RemoveProperty("pin_to_sibling_corner");
                targetBlock.RemoveProperty("pin_corner_to_sibling");
                targetBlock.RemoveProperty("pin_corner");
            }
        }

        if (element.MinmodeBoundsModifiedByUser)
        {
            CopyMinmodeContainerProperties(element, targetBlock);
        }

        targetBlock.SetProperty("visible", element.Visible ? "1" : "0");
        if (targetBlock.FindProperty("enabled") is not null || !element.Enabled)
        {
            targetBlock.SetProperty("enabled", element.Enabled ? "1" : "0");
        }

        targetBlock.SetProperty("MaxDeathNotices", Math.Clamp(element.MaxDeathNotices, 1, 20).ToString(CultureInfo.InvariantCulture));
        targetBlock.SetProperty("LineHeight", Math.Clamp(element.LineHeight, 8, 64).ToString(CultureInfo.InvariantCulture));
        targetBlock.SetProperty("LineSpacing", Math.Clamp(element.LineSpacing, 0, 32).ToString(CultureInfo.InvariantCulture));

        var cornerValue = Math.Clamp(element.CornerGap, 0, 24).ToString(CultureInfo.InvariantCulture);
        if (targetBlock.FindProperty("CornerGap") is not null || targetBlock.FindProperty("CornerRadius") is null)
        {
            targetBlock.SetProperty("CornerGap", cornerValue);
        }

        if (targetBlock.FindProperty("CornerRadius") is not null)
        {
            targetBlock.SetProperty("CornerRadius", cornerValue);
        }

        targetBlock.SetProperty("RightJustify", element.RightJustify ? "1" : "0");
        SetOrClearOptionalProperty(targetBlock, "IconScale", element.IconScaleRaw);
        SetOrClearOptionalProperty(targetBlock, "TextFont", element.Font);
        SetOrClearOptionalProperty(targetBlock, "BaseBackgroundColor", NormalizeVdfColorValue(element.BaseBackgroundColorRaw));
        SetOrClearOptionalProperty(targetBlock, "LocalBackgroundColor", NormalizeVdfColorValue(element.LocalBackgroundColorRaw));
        SetOrClearOptionalProperty(targetBlock, "TeamBlue", NormalizeVdfColorValue(element.TeamBlueColorRaw));
        SetOrClearOptionalProperty(targetBlock, "TeamRed", NormalizeVdfColorValue(element.TeamRedColorRaw));
        SetOrClearOptionalProperty(targetBlock, "IconColor", NormalizeVdfColorValue(element.IconColorRaw));
        SetOrClearOptionalProperty(targetBlock, "LocalPlayerColor", NormalizeVdfColorValue(element.LocalPlayerColorRaw));
    }

    private static void ClearAnchoringOnManualMove(
        VdfBlockNode targetBlock,
        HudVisualElement element,
        string? prevXRaw,
        string? prevYRaw)
    {
        var positionEditedByUser = element.BoundsModifiedByUser ||
                                   element.MinmodeBoundsModifiedByUser ||
                                   !string.Equals(prevXRaw, element.XPosRaw, StringComparison.Ordinal) ||
                                   !string.Equals(prevYRaw, element.YPosRaw, StringComparison.Ordinal);
        if (!positionEditedByUser)
        {
            return;
        }

        var preserveMatchmakingAnchoring =
            string.Equals(element.Id, "TopBar", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(element.Id, "MMDashboard", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(element.ParentContainerId, "TopBar", StringComparison.OrdinalIgnoreCase);

        if (!preserveMatchmakingAnchoring)
        {
            var existingPinCorner = targetBlock.FindProperty("pinCorner");
            if (existingPinCorner is not null &&
                !string.Equals(existingPinCorner.Value.Trim(), "0", StringComparison.Ordinal))
            {
                targetBlock.SetProperty("pinCorner", "0");
            }

            var existingAutoResize = targetBlock.FindProperty("autoResize");
            if (existingAutoResize is not null &&
                !string.Equals(existingAutoResize.Value.Trim(), "0", StringComparison.Ordinal))
            {
                targetBlock.SetProperty("autoResize", "0");
            }
        }

        // Al reposicionar manualmente cualquier control sin pin_to_sibling configurado por el usuario,
        // limpiar pin_to_sibling heredado porque en Source VGUI resta xpos/ypos y desplaza el control.
        if (!element.PinToSiblingModifiedByUser)
        {
            targetBlock.RemoveProperty("pin_to_sibling");
            targetBlock.RemoveProperty("pin_to_sibling_corner");
            targetBlock.RemoveProperty("pin_corner_to_sibling");
            targetBlock.RemoveProperty("pin_corner");
            element.PinToSibling = null;
            element.PinToSiblingCorner = null;
            element.PinCornerToSibling = null;
        }
    }

    public void DetachPinToSiblingPreservingBounds(
        HudScreenDocument screenDocument,
        HudVisualElement element,
        bool useMinmode,
        double? liveX = null,
        double? liveY = null,
        double? liveWidth = null,
        double? liveHeight = null)
    {
        ArgumentNullException.ThrowIfNull(screenDocument);
        ArgumentNullException.ThrowIfNull(element);

        var containerW = element.ParentContainerWidth ?? _layoutResolver.CanvasWidth;
        var containerH = element.ParentContainerHeight ?? _layoutResolver.CanvasHeight;

        var visualX = liveX ?? element.CanvasX;
        var visualY = liveY ?? element.CanvasY;
        var visualW = Math.Max(4.0, liveWidth ?? element.CanvasWidth);
        var visualH = Math.Max(4.0, liveHeight ?? element.CanvasHeight);

        var localX = visualX - element.ParentOffsetX;
        var localY = visualY - element.ParentOffsetY;

        var activeXRaw = useMinmode && !string.IsNullOrWhiteSpace(element.XPosMinmodeRaw)
            ? element.XPosMinmodeRaw
            : element.XPosRaw;
        var activeYRaw = useMinmode && !string.IsNullOrWhiteSpace(element.YPosMinmodeRaw)
            ? element.YPosMinmodeRaw
            : element.YPosRaw;
        var activeWideRaw = useMinmode && !string.IsNullOrWhiteSpace(element.WideMinmodeRaw)
            ? element.WideMinmodeRaw
            : element.WideRaw;
        var activeTallRaw = useMinmode && !string.IsNullOrWhiteSpace(element.TallMinmodeRaw)
            ? element.TallMinmodeRaw
            : element.TallRaw;

        var allowRelative = HudAnchorCalculator.CanChildUseRelativeAnchors(
            element,
            _layoutResolver.CanvasWidth,
            _layoutResolver.CanvasHeight);
        var detachedXRaw = _layoutResolver.ToVguiCoordinate(
            localX, containerW, visualW, activeXRaw,
            autoAnchorByZone: false, isHorizontal: true, allowRelativeTokens: allowRelative);
        var detachedYRaw = _layoutResolver.ToVguiCoordinate(
            localY, containerH, visualH, activeYRaw,
            autoAnchorByZone: false, isHorizontal: false, allowRelativeTokens: allowRelative);
        var detachedWideRaw = PreserveOrFreezeDetachedSize(activeWideRaw, visualW, containerW);
        var detachedTallRaw = PreserveOrFreezeDetachedSize(activeTallRaw, visualH, containerH);

        element.PinToSibling = null;
        element.PinToSiblingCorner = null;
        element.PinCornerToSibling = null;
        element.PinToSiblingModifiedByUser = true;

        if (useMinmode)
        {
            element.XPosMinmodeRaw = detachedXRaw;
            element.YPosMinmodeRaw = detachedYRaw;
            element.WideMinmodeRaw = detachedWideRaw;
            element.TallMinmodeRaw = detachedTallRaw;
            element.MinmodeBoundsModifiedByUser = true;
        }
        else
        {
            element.XPosRaw = detachedXRaw;
            element.YPosRaw = detachedYRaw;
            element.WideRaw = detachedWideRaw;
            element.TallRaw = detachedTallRaw;
            element.BoundsModifiedByUser = true;
        }

        element.CanvasX = Math.Round(visualX, 1);
        element.CanvasY = Math.Round(visualY, 1);
        element.CanvasWidth = Math.Round(visualW, 1);
        element.CanvasHeight = Math.Round(visualH, 1);

        ResolveLayoutForMode(screenDocument, useMinmode);
    }

    private string PreserveOrFreezeDetachedSize(string? existingSizeRaw, double visualSize, double containerSize)
    {
        var trimmed = existingSizeRaw?.Trim();
        if (!string.IsNullOrWhiteSpace(trimmed) &&
            !trimmed.StartsWith("f", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("p", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("o", StringComparison.OrdinalIgnoreCase))
        {
            var resolved = _layoutResolver.ResolveSize(trimmed, containerSize, visualSize);
            if (Math.Abs(resolved - visualSize) <= 0.6)
            {
                return trimmed;
            }
        }

        return ((int)Math.Round(Math.Max(4.0, visualSize))).ToString(CultureInfo.InvariantCulture);
    }

    public static bool CanDuplicateElement(HudVisualElement? element) =>
        element is not null &&
        !element.IsNestedChild &&
        !element.IsHudLayoutContainer &&
        !element.IsRootScreenLocked &&
        !element.IsPositionLocked &&
        !element.IsParentContainer;

    public HudVisualElement CloneElementForDuplicate(
        HudVisualElement source,
        string newId,
        double offsetX = 10.0,
        double offsetY = 10.0)
    {
        ArgumentNullException.ThrowIfNull(source);

        var maxX = Math.Max(0.0, _layoutResolver.CanvasWidth - source.CanvasWidth);
        var maxY = Math.Max(0.0, _layoutResolver.CanvasHeight - source.CanvasHeight);
        var nextX = Math.Clamp(Math.Round(source.CanvasX + offsetX, 1), 0.0, maxX);
        var nextY = Math.Clamp(Math.Round(source.CanvasY + offsetY, 1), 0.0, maxY);

        var containerW = source.ParentContainerWidth ?? _layoutResolver.CanvasWidth;
        var containerH = source.ParentContainerHeight ?? _layoutResolver.CanvasHeight;
        var localX = nextX - source.ParentOffsetX;
        var localY = nextY - source.ParentOffsetY;

        var allowRelative = HudAnchorCalculator.CanChildUseRelativeAnchors(
            source,
            _layoutResolver.CanvasWidth,
            _layoutResolver.CanvasHeight);
        var nextXRaw = _layoutResolver.ToVguiCoordinate(
            localX, containerW, source.CanvasWidth, source.XPosRaw,
            autoAnchorByZone: false, isHorizontal: true, allowRelativeTokens: allowRelative);
        var nextYRaw = _layoutResolver.ToVguiCoordinate(
            localY, containerH, source.CanvasHeight, source.YPosRaw,
            autoAnchorByZone: false, isHorizontal: false, allowRelativeTokens: allowRelative);

        var clonedBlock = source.SourceBlock?.DeepClone();
        if (clonedBlock is not null)
        {
            clonedBlock.Key = newId;
            clonedBlock.OriginalHeaderContent = null;
            clonedBlock.SetProperty("fieldName", newId);
            clonedBlock.SetProperty("xpos", nextXRaw);
            clonedBlock.SetProperty("ypos", nextYRaw);
            clonedBlock.SetProperty("visible", "1");
            clonedBlock.SetProperty("enabled", "1");
            clonedBlock.RemoveProperty("tf2studio_hidden");
            clonedBlock.RemoveProperty("tf2studio_restore_bounds");
        }

        var clone = new HudVisualElement
        {
            Id = newId,
            ControlName = source.ControlName,
            FieldName = newId,
            FriendlyName = string.IsNullOrWhiteSpace(source.LabelText)
                ? $"{source.FriendlyName} (copia)"
                : source.LabelText,
            Kind = source.Kind,
            XPosRaw = nextXRaw,
            YPosRaw = nextYRaw,
            WideRaw = source.WideRaw,
            TallRaw = source.TallRaw,
            CanvasX = nextX,
            CanvasY = nextY,
            CanvasWidth = source.CanvasWidth,
            CanvasHeight = source.CanvasHeight,
            Visible = true,
            Enabled = true,
            ZPos = source.ZPos + 1,
            FgColorRaw = source.FgColorRaw,
            BgColorRaw = source.BgColorRaw,
            FillColorRaw = source.FillColorRaw,
            DefaultBgColorRaw = source.DefaultBgColorRaw,
            ArmedBgColorRaw = source.ArmedBgColorRaw,
            DepressedBgColorRaw = source.DepressedBgColorRaw,
            DefaultFgColorRaw = source.DefaultFgColorRaw,
            ArmedFgColorRaw = source.ArmedFgColorRaw,
            DepressedFgColorRaw = source.DepressedFgColorRaw,
            Font = source.Font,
            LabelText = source.LabelText,
            CommandRaw = source.CommandRaw,
            TextAlignmentRaw = source.TextAlignmentRaw,
            Image = source.Image,
            ImageDrawColorRaw = source.ImageDrawColorRaw,
            ImageArmedColorRaw = source.ImageArmedColorRaw,
            ScaleImage = source.ScaleImage,
            ScaleImageModifiedByUser = source.ScaleImageModifiedByUser,
            Alpha = source.Alpha > 0 ? source.Alpha : 255,
            BorderName = source.BorderName,
            BorderDefaultName = source.BorderDefaultName,
            BorderArmedName = source.BorderArmedName,
            PaintBorder = source.PaintBorder,
            PaintBackground = source.PaintBackground,
            PaintBackgroundTypeRaw = source.PaintBackgroundTypeRaw,
            CustomBorderColorRaw = source.CustomBorderColorRaw,
            CustomBorderThickness = source.CustomBorderThickness,
            CustomBorderRounded = source.CustomBorderRounded,
            CustomBorderImage = source.CustomBorderImage,
            PinToSibling = source.PinToSibling,
            PinToSiblingCorner = source.PinToSiblingCorner,
            PinCornerToSibling = source.PinCornerToSibling,
            PinToSiblingModifiedByUser = source.PinToSiblingModifiedByUser,
            ProportionalToParent = source.ProportionalToParent,
            ParentContainerId = source.ParentContainerId,
            ParentContainerElement = source.ParentContainerElement,
            ParentOffsetX = source.ParentOffsetX,
            ParentOffsetY = source.ParentOffsetY,
            ParentContainerWidth = source.ParentContainerWidth,
            ParentContainerHeight = source.ParentContainerHeight,
            IsAddedByEditor = true,
            BoundsModifiedByUser = true,
            BgColorModifiedByUser = source.BgColorModifiedByUser,
            ButtonStatesModifiedByUser = source.ButtonStatesModifiedByUser,
            BorderModifiedByUser = source.BorderModifiedByUser,
            ImageModifiedByUser = source.ImageModifiedByUser,
            VisibleModifiedByUser = source.VisibleModifiedByUser,
            OpacityModifiedByUser = source.OpacityModifiedByUser,
            SpecialTextOrFontModifiedByUser = source.SpecialTextOrFontModifiedByUser,
            SpecialPropertiesModifiedByUser = source.SpecialPropertiesModifiedByUser,
            SourceBlock = clonedBlock
        };

        if (clonedBlock is not null && clonedBlock.Blocks.Any(IsVisualElementBlock))
        {
            PopulateSubElements(_layoutResolver, clone, clonedBlock, clone.CanvasWidth, clone.CanvasHeight, useMinmode: false);
            PopulateNestedChildren(_layoutResolver, clone, clonedBlock, isTemplateOnly: false, useMinmode: false, depth: 0);
        }

        return clone;
    }

    private static string? NormalizeVdfColorValue(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        if (HudColor.TryParseRgba(trimmed, out var rgba))
        {
            return rgba.ToRgbaString();
        }

        if (HudColor.TryParseHex(trimmed, out var hex))
        {
            return hex.ToRgbaString();
        }

        return trimmed;
    }

    private static bool HasNonTransparentColorValue(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) ||
            string.Equals(raw.Trim(), "Blank", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var trimmed = raw.Trim();
        if (HudColor.TryParseRgba(trimmed, out var color))
        {
            return color.A > 0;
        }

        if (HudColor.TryParseHex(trimmed, out var hexColor))
        {
            return hexColor.A > 0;
        }

        return true;
    }

    private static bool IsCoveringButtonBorder(string? borderName)
    {
        if (string.IsNullOrWhiteSpace(borderName))
        {
            return false;
        }

        var trimmed = borderName.Trim();
        return string.Equals(trimmed, "MainMenuButtonDefault", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trimmed, "MainMenuButtonArmed", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trimmed, "MainMenuButtonDisabled", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trimmed, "MainMenuSubButtonBorder", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trimmed, "QuickplayBorder", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPositiveDimensionRaw(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var trimmed = raw.Trim();
        if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numeric))
        {
            return numeric > 0;
        }

        return !string.Equals(trimmed, "0", StringComparison.OrdinalIgnoreCase);
    }

    private static void EnsureCompleteButtonSubBlockProperties(VdfBlockNode subBlock, HudVisualElement parent)
    {
        if (!IsPositiveDimensionRaw(subBlock.GetPropertyValue("wide")))
        {
            subBlock.SetProperty("wide", IsPositiveDimensionRaw(parent.WideRaw) ? parent.WideRaw : "120");
        }

        if (!IsPositiveDimensionRaw(subBlock.GetPropertyValue("tall")))
        {
            subBlock.SetProperty("tall", IsPositiveDimensionRaw(parent.TallRaw) ? parent.TallRaw : "26");
        }

        if (subBlock.FindProperty("visible") is null)
        {
            subBlock.SetProperty("visible", "1");
        }

        if (subBlock.FindProperty("enabled") is null)
        {
            subBlock.SetProperty("enabled", "1");
        }

        if (subBlock.FindProperty("paintbackground") is null)
        {
            var hasBg = HasNonTransparentColorValue(subBlock.GetPropertyValue("defaultBgColor_override") ?? subBlock.GetPropertyValue("bgcolor_override"));
            subBlock.SetProperty("paintbackground", hasBg ? "1" : "0");
        }

        if (subBlock.FindProperty("paintborder") is null)
        {
            var border = subBlock.GetPropertyValue("border_default") ?? subBlock.GetPropertyValue("border");
            var hasBorder = !string.IsNullOrWhiteSpace(border) &&
                            !string.Equals(border, "NoBorder", StringComparison.OrdinalIgnoreCase);
            subBlock.SetProperty("paintborder", hasBorder ? "1" : "0");
        }
    }

    private static bool IsDynamicPositionLockedTopBarChild(HudVisualElement element) =>
        PositionLockedTopBarChildNames.Contains(element.Id) ||
        (!string.IsNullOrWhiteSpace(element.FieldName) && PositionLockedTopBarChildNames.Contains(element.FieldName));

    public static bool IsMedicChargeLabel(HudVisualElement? element) =>
        element is not null &&
        (string.Equals(element.Id, "ChargeLabel", StringComparison.OrdinalIgnoreCase) ||
         string.Equals(element.Id, "IndividualChargesLabel", StringComparison.OrdinalIgnoreCase));

    public static bool EnsureMedicLabelFitsFontHeight(
        HudVisualElement element,
        double fontPixelSize,
        VguiLayoutResolver layoutResolver)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(layoutResolver);

        if (!IsMedicChargeLabel(element) || fontPixelSize <= 0)
        {
            return false;
        }

        var requiredTall = Math.Max(15.0, Math.Ceiling(fontPixelSize + 6.0));
        var requiredWide = Math.Max(90.0, Math.Ceiling(Math.Max(90.0, fontPixelSize * 5.2)));
        var changed = false;

        if (element.CanvasHeight < requiredTall)
        {
            element.CanvasHeight = requiredTall;
            element.TallRaw = layoutResolver.ToVguiSize(
                requiredTall,
                element.ParentContainerHeight ?? layoutResolver.CanvasHeight,
                element.TallRaw);
            changed = true;
        }

        if (element.CanvasWidth < requiredWide)
        {
            element.CanvasWidth = requiredWide;
            element.WideRaw = layoutResolver.ToVguiSize(
                requiredWide,
                element.ParentContainerWidth ?? layoutResolver.CanvasWidth,
                element.WideRaw);
            changed = true;
        }

        if (changed)
        {
            element.BoundsModifiedByUser = true;
        }

        return changed;
    }

    private void PopulateSimplifiedEventPromoChildren(
        VguiLayoutResolver layoutResolver,
        HudVisualElement parent,
        VdfBlockNode eventPromoBlock,
        bool isTemplateOnly,
        bool useMinmode)
    {
        var bgBlock = eventPromoBlock.FindBlock("Background") ?? eventPromoBlock;
        if (string.IsNullOrWhiteSpace(parent.BorderName))
        {
            parent.BorderName = bgBlock.GetPropertyValue("border") ?? "MainMenuBGBorder";
            parent.PaintBorder ??= ParseBoolFlag(bgBlock.GetPropertyValue("paintborder"), defaultValue: true);
        }

        var bgColor = bgBlock.GetPropertyValue("bgcolor_override");
        if (string.IsNullOrWhiteSpace(parent.BgColorRaw) && !string.IsNullOrWhiteSpace(bgColor))
        {
            parent.BgColorRaw = bgColor;
        }

        var bgLocal = layoutResolver.ResolveElement(
            bgBlock.GetPropertyValue("xpos") ?? "0",
            bgBlock.GetPropertyValue("ypos") ?? "0",
            bgBlock.GetPropertyValue("wide") ?? "260",
            bgBlock.GetPropertyValue("tall") ?? "96",
            parent.CanvasWidth,
            parent.CanvasHeight);

        foreach (var key in new[] { "TitleLabel", "CyclingAd" })
        {
            var subBlock = bgBlock.FindBlock(key);
            if (subBlock is null)
            {
                continue;
            }

            var child = BuildElement(subBlock, inherited: isTemplateOnly, screenHasHiddenUserBlock: false);
            child.FriendlyName = string.Equals(key, "TitleLabel", StringComparison.OrdinalIgnoreCase)
                ? "Título"
                : "Artículo";
            if (string.Equals(key, "CyclingAd", StringComparison.OrdinalIgnoreCase))
            {
                child.LabelText = "Winter 2026 Cosmetic Key · Mex$ 43,00";
                child.FgColorRaw = "235 226 202 255";
                child.BgColorRaw = "26 24 22 215";
                child.Font = "HudFontSmallestBold";
                child.TextAlignmentRaw = "west";
            }

            var localRect = layoutResolver.ResolveElement(
                child.XPosRaw,
                child.YPosRaw,
                child.WideRaw,
                child.TallRaw,
                child.XPosMinmodeRaw,
                child.YPosMinmodeRaw,
                child.WideMinmodeRaw,
                child.TallMinmodeRaw,
                useMinmode,
                Math.Max(16, bgLocal.Width),
                Math.Max(16, bgLocal.Height));

            child.IsNestedChild = true;
            child.ParentContainerId = parent.Id;
            child.ParentContainerElement = parent;
            child.ParentOffsetX = parent.CanvasX;
            child.ParentOffsetY = parent.CanvasY;
            child.ParentContainerWidth = parent.CanvasWidth;
            child.ParentContainerHeight = parent.CanvasHeight;
            child.CanvasX = Math.Round(parent.CanvasX + bgLocal.X + localRect.X, 1);
            child.CanvasY = Math.Round(parent.CanvasY + bgLocal.Y + localRect.Y, 1);
            child.CanvasWidth = localRect.Width;
            child.CanvasHeight = localRect.Height;
            parent.NestedChildren.Add(child);
        }
    }

    private static void PopulateEventPromoSubElements(
        VguiLayoutResolver layoutResolver,
        HudVisualElement parent,
        VdfBlockNode eventPromoBlock)
    {
        var bgBlock = eventPromoBlock.FindBlock("Background") ?? eventPromoBlock;
        var bgLocal = layoutResolver.ResolveElement(
            bgBlock.GetPropertyValue("xpos") ?? "0",
            bgBlock.GetPropertyValue("ypos") ?? "0",
            bgBlock.GetPropertyValue("wide") ?? "260",
            bgBlock.GetPropertyValue("tall") ?? "96",
            parent.CanvasWidth,
            parent.CanvasHeight);

        parent.SubElements.Add(new HudSubElementPreview
        {
            Id = "Background",
            ControlName = "EditablePanel",
            X = bgLocal.X,
            Y = bgLocal.Y,
            Width = bgLocal.Width,
            Height = bgLocal.Height,
            ZPos = 0,
            Visible = true,
            BorderName = parent.BorderName ?? bgBlock.GetPropertyValue("border") ?? "MainMenuBGBorder",
            BgColorRaw = parent.BgColorRaw ?? bgBlock.GetPropertyValue("bgcolor_override") ?? "46 43 42 230"
        });

        var titleBlock = bgBlock.FindBlock("TitleLabel");
        if (titleBlock is not null)
        {
            var r = layoutResolver.ResolveElement(
                titleBlock.GetPropertyValue("xpos") ?? "12",
                titleBlock.GetPropertyValue("ypos") ?? "0",
                titleBlock.GetPropertyValue("wide") ?? "f0",
                titleBlock.GetPropertyValue("tall") ?? "30",
                bgLocal.Width,
                bgLocal.Height);
            parent.SubElements.Add(new HudSubElementPreview
            {
                Id = "TitleLabel",
                ControlName = "CExLabel",
                X = bgLocal.X + r.X,
                Y = bgLocal.Y + r.Y,
                Width = r.Width,
                Height = r.Height,
                ZPos = 2,
                Visible = true,
                LabelText = "DESTACADO",
                Font = titleBlock.GetPropertyValue("font") ?? "HudFontSmallBold",
                TextAlignmentRaw = titleBlock.GetPropertyValue("textAlignment") ?? "west",
                FgColorRaw = titleBlock.GetPropertyValue("fgcolor_override") ?? "235 227 203 255"
            });
        }

        var adBlock = bgBlock.FindBlock("CyclingAd");
        if (adBlock is not null)
        {
            var r = layoutResolver.ResolveElement(
                adBlock.GetPropertyValue("xpos") ?? "5",
                adBlock.GetPropertyValue("ypos") ?? "27",
                adBlock.GetPropertyValue("wide") ?? "f10",
                adBlock.GetPropertyValue("tall") ?? "60",
                bgLocal.Width,
                bgLocal.Height);
            parent.SubElements.Add(new HudSubElementPreview
            {
                Id = "CyclingAd",
                ControlName = "EditablePanel",
                X = bgLocal.X + r.X,
                Y = bgLocal.Y + r.Y,
                Width = r.Width,
                Height = r.Height,
                ZPos = 3,
                Visible = true,
                BgColorRaw = "24 22 20 200",
                BorderName = "InnerShadowBorder",
                LabelText = "Winter 2026 Cosmetic Key · Mex$ 43,00",
                Font = "HudFontSmallestBold",
                TextAlignmentRaw = "west",
                FgColorRaw = "235 226 202 255"
            });
        }
    }

    private static void PopulateFriendsContainerSubElements(
        VguiLayoutResolver layoutResolver,
        HudVisualElement parent,
        VdfBlockNode friendsBlock)
    {
        var titleBlock = friendsBlock.FindBlock("TitleLabel");
        if (titleBlock is not null)
        {
            var r = layoutResolver.ResolveElement(
                titleBlock.GetPropertyValue("xpos") ?? "12",
                titleBlock.GetPropertyValue("ypos") ?? "0",
                titleBlock.GetPropertyValue("wide") ?? "f0",
                titleBlock.GetPropertyValue("tall") ?? "30",
                parent.CanvasWidth,
                parent.CanvasHeight);
            parent.SubElements.Add(new HudSubElementPreview
            {
                Id = "TitleLabel",
                ControlName = "CExLabel",
                X = r.X,
                Y = r.Y,
                Width = r.Width,
                Height = r.Height,
                ZPos = 2,
                Visible = true,
                LabelText = "AMIGOS",
                Font = titleBlock.GetPropertyValue("font") ?? "HudFontSmallBold",
                TextAlignmentRaw = titleBlock.GetPropertyValue("textAlignment") ?? "west",
                FgColorRaw = titleBlock.GetPropertyValue("fgcolor_override") ?? "235 227 203 255"
            });
        }

        var listBlock = friendsBlock.FindBlock("SteamFriendsList");
        var listRect = listBlock is not null
            ? layoutResolver.ResolveElement(
                listBlock.GetPropertyValue("xpos") ?? "cs-0.5",
                listBlock.GetPropertyValue("ypos") ?? "rs1-10",
                listBlock.GetPropertyValue("wide") ?? "f10",
                listBlock.GetPropertyValue("tall") ?? "110",
                parent.CanvasWidth,
                parent.CanvasHeight)
            : new ResolvedRect(5, 30, Math.Max(40, parent.CanvasWidth - 10), Math.Max(40, parent.CanvasHeight - 40));

        parent.SubElements.Add(new HudSubElementPreview
        {
            Id = "SteamFriendsList",
            ControlName = "EditablePanel",
            X = listRect.X,
            Y = listRect.Y,
            Width = listRect.Width,
            Height = listRect.Height,
            ZPos = 3,
            Visible = true,
            BgColorRaw = "18 16 15 190",
            BorderName = "InnerShadowBorder"
        });

        var sampleFriends = new[]
        {
            "D.D.Coffee",
            "Coffee",
            "Heartlucifer666",
            "Ike Ss j 239",
            "King of Demolition",
            "myFinal hope22",
            "Scarlettai716",
            "UniJakob"
        };

        var colW = Math.Max(40.0, (listRect.Width - 24.0) / 2.0);
        for (var i = 0; i < sampleFriends.Length; i++)
        {
            var col = i % 2;
            var row = i / 2;
            var rowY = listRect.Y + 8.0 + row * 24.0;
            if (rowY + 20.0 > listRect.Y + listRect.Height)
            {
                break;
            }

            var cellX = listRect.X + 8.0 + col * (colW + 8.0);
            parent.SubElements.Add(new HudSubElementPreview
            {
                Id = $"FriendRowPreview_{i}",
                ControlName = "CExLabel",
                X = cellX,
                Y = rowY,
                Width = colW,
                Height = 20,
                ZPos = 4,
                Visible = true,
                LabelText = sampleFriends[i],
                Font = "HudFontSmallestBold",
                TextAlignmentRaw = "west",
                FgColorRaw = "235 226 202 255",
                BgColorRaw = "38 35 33 170"
            });
        }
    }

    private void TryPopulateMainMenuPvpRankSimulation(
        HudScreenDocument screenDoc,
        string mainMenuFilePath,
        string resolvedHudRoot,
        Dictionary<string, HudVisualElement> elementsByKey)
    {
        if (!elementsByKey.TryGetValue("RankPanel", out var rankPanel))
        {
            return;
        }

        var localRankPath = Path.Combine(resolvedHudRoot, "resource", "ui", "pvprankpanel.res");
        var sourceRankPath = File.Exists(localRankPath)
            ? localRankPath
            : FindBundledTemplateFileForRank(mainMenuFilePath);
        if (string.IsNullOrEmpty(sourceRankPath) || !File.Exists(sourceRankPath))
        {
            return;
        }

        try
        {
            var pvpDoc = _parser.Parse(File.ReadAllText(sourceRankPath));
            screenDoc.PvpRankDocument = pvpDoc;
            screenDoc.PvpRankFilePath = localRankPath;

            var bgPanelBlock = pvpDoc.FirstRootBlock?.FindBlock("BGPanel");
            var modelContainer = pvpDoc.FirstRootBlock?.FindBlock("ModelContainer");
            var medalBlock = modelContainer?.FindBlock("MedalButton");
            var nameBlock = bgPanelBlock?.FindBlock("NameLabel");
            var desc1Block = bgPanelBlock?.FindBlock("DescLine1");
            var desc2Block = bgPanelBlock?.FindBlock("DescLine2");
            var statsBlock = bgPanelBlock?.FindBlock("StatsContainer");
            var xpBarBlock = statsBlock?.FindBlock("XPBar");
            var xpProgressBlock = xpBarBlock?.FindBlock("ProgressBarsContainer");
            var currentXpBlock = xpBarBlock?.FindBlock("CurrentXPLabel");
            var nextXpBlock = xpBarBlock?.FindBlock("NextLevelXPLabel");

            var panelW = Math.Max(120.0, rankPanel.CanvasWidth);
            var panelH = Math.Max(48.0, rankPanel.CanvasHeight);

            var (bgLocal, statsLocal, xpAreaLocal) = ResolvePvpRankLayoutOffsets(pvpDoc, rankPanel);

            rankPanel.NestedChildren.Clear();

            ResolvedRect medalDrawRect;
            if (IsStockRankChildBlock(medalBlock, "cs-0.5", "cs-0.5+2", "o1", "42"))
            {
                var medalSize = Math.Clamp(bgLocal.Height - 14.0, 28.0, 44.0);
                medalDrawRect = new ResolvedRect(
                    bgLocal.X + 7.0,
                    bgLocal.Y + Math.Max(4.0, (bgLocal.Height - medalSize) / 2.0),
                    medalSize,
                    medalSize);
            }
            else
            {
                medalDrawRect = _layoutResolver.ResolveElement(
                    medalBlock!.GetPropertyValue("xpos") ?? "7",
                    medalBlock.GetPropertyValue("ypos") ?? "20",
                    medalBlock.GetPropertyValue("wide") ?? "44",
                    medalBlock.GetPropertyValue("tall") ?? "44",
                    panelW,
                    panelH);
            }
            AddRankChild(rankPanel, "MedalButton", "Medalla", HudElementKind.Control, medalBlock, medalDrawRect,
                labelText: "★", fgColor: "235 190 70 255", bgColor: "68 38 112 230", borderName: "TFThinLineBorder");

            var nameMaxW = Math.Max(60.0, bgLocal.Width - 65.0 - 24.0);
            var nameIsStock = IsStockRankChildBlock(nameBlock, "65", "5", "f0", "20");
            var nameRectRaw = ResolveRankBgChildRect(nameBlock, bgLocal, 65, 5, 175, 12);
            var nameRect = nameIsStock
                ? new ResolvedRect(
                    nameRectRaw.X,
                    Math.Min(nameRectRaw.Y, bgLocal.Y + 5.0),
                    Math.Min(nameRectRaw.Width, nameMaxW),
                    12.0)
                : nameRectRaw;
            AddRankChild(rankPanel, "NameLabel", "Nombre de usuario", HudElementKind.Text, nameBlock, nameRect,
                labelText: "ISSAC", font: nameBlock?.GetPropertyValue("font") ?? "HudFontSmallishBold", fgColor: nameBlock?.GetPropertyValue("fgcolor_override") ?? "235 226 202 255", align: "west");

            var desc1IsStock = IsStockRankChildBlock(desc1Block, "65", "19", "195", "20");
            var desc1RectRaw = ResolveRankBgChildRect(desc1Block, bgLocal, 65, 19, 175, 10);
            var desc1Rect = desc1IsStock
                ? new ResolvedRect(
                    desc1RectRaw.X,
                    Math.Max(nameRect.Y + nameRect.Height + 1.0, Math.Min(desc1RectRaw.Y, bgLocal.Y + 18.0)),
                    Math.Min(desc1RectRaw.Width, nameMaxW),
                    10.0)
                : desc1RectRaw;
            AddRankChild(rankPanel, "DescLine1", "Casual / Competitivo", HudElementKind.Text, desc1Block, desc1Rect,
                labelText: "CASUAL", font: desc1Block?.GetPropertyValue("font") ?? "HudFontSmallestBold", fgColor: desc1Block?.GetPropertyValue("fgcolor_override") ?? "235 226 202 255", align: "west");

            var desc2IsStock = IsStockRankChildBlock(desc2Block, "65", "29", "195", "20");
            var desc2RectRaw = ResolveRankBgChildRect(desc2Block, bgLocal, 65, 29, 175, 10);
            var desc2Rect = desc2IsStock
                ? new ResolvedRect(
                    desc2RectRaw.X,
                    Math.Max(desc1Rect.Y + desc1Rect.Height + 1.0, Math.Min(desc2RectRaw.Y, bgLocal.Y + 29.0)),
                    Math.Min(desc2RectRaw.Width, nameMaxW),
                    10.0)
                : desc2RectRaw;
            AddRankChild(rankPanel, "DescLine2", "Nivel y rango", HudElementKind.Text, desc2Block, desc2Rect,
                labelText: "NIVEL: 132 RANGO: 3", font: desc2Block?.GetPropertyValue("font") ?? "HudFontSmallestBold", fgColor: desc2Block?.GetPropertyValue("fgcolor_override") ?? "235 226 202 255", align: "west");

            var progIsStock = IsStockRankChildBlock(xpProgressBlock, "0", "rs1-10", "p1", "7");
            var progRectLocal = xpProgressBlock is not null
                ? _layoutResolver.ResolveElement(
                    xpProgressBlock.GetPropertyValue("xpos") ?? "0",
                    xpProgressBlock.GetPropertyValue("ypos") ?? "rs1-10",
                    xpProgressBlock.GetPropertyValue("wide") ?? "p1",
                    xpProgressBlock.GetPropertyValue("tall") ?? "7",
                    xpAreaLocal.Width,
                    xpAreaLocal.Height)
                : new ResolvedRect(0, 13, xpAreaLocal.Width, 6);
            var progRect = progIsStock
                ? new ResolvedRect(
                    bgLocal.X + statsLocal.X + xpAreaLocal.X + progRectLocal.X,
                    Math.Max(desc2Rect.Y + desc2Rect.Height + 2.0, bgLocal.Y + bgLocal.Height - 19.0),
                    progRectLocal.Width,
                    Math.Clamp(progRectLocal.Height, 6.0, 7.0))
                : new ResolvedRect(
                    bgLocal.X + statsLocal.X + xpAreaLocal.X + progRectLocal.X,
                    bgLocal.Y + statsLocal.Y + xpAreaLocal.Y + progRectLocal.Y,
                    progRectLocal.Width,
                    progRectLocal.Height);
            AddRankChild(rankPanel, "ProgressBarsContainer", "Barra de experiencia", HudElementKind.Rectangle, xpProgressBlock, progRect,
                bgColor: "94 150 49 255", fgColor: "94 150 49 255", borderName: "InnerShadowBorderThin");

            var xpLabelY = progRect.Y + progRect.Height + 2.0;
            var xpLabelMaxW = Math.Max(40.0, (statsLocal.Width - 4.0) / 2.0);
            var curXpIsStock = IsStockRankChildBlock(currentXpBlock, "0", "rs1", "100", "20");
            var curXpLocal = currentXpBlock is not null
                ? _layoutResolver.ResolveElement(
                    currentXpBlock.GetPropertyValue("xpos") ?? "0",
                    currentXpBlock.GetPropertyValue("ypos") ?? "rs1",
                    currentXpBlock.GetPropertyValue("wide") ?? "100",
                    currentXpBlock.GetPropertyValue("tall") ?? "20",
                    xpAreaLocal.Width,
                    xpAreaLocal.Height)
                : new ResolvedRect(0, 10, 90, 11);
            var curXpRect = curXpIsStock
                ? new ResolvedRect(
                    bgLocal.X + statsLocal.X + xpAreaLocal.X + curXpLocal.X,
                    xpLabelY,
                    Math.Min(xpLabelMaxW, curXpLocal.Width),
                    11.0)
                : new ResolvedRect(
                    bgLocal.X + statsLocal.X + xpAreaLocal.X + curXpLocal.X,
                    bgLocal.Y + statsLocal.Y + xpAreaLocal.Y + curXpLocal.Y,
                    curXpLocal.Width,
                    curXpLocal.Height);
            AddRankChild(rankPanel, "CurrentXPLabel", "Experiencia actual", HudElementKind.Text, currentXpBlock, curXpRect,
                labelText: "124889 exp", font: currentXpBlock?.GetPropertyValue("font") ?? "ItemFontAttribSmall", fgColor: currentXpBlock?.GetPropertyValue("fgcolor_override") ?? "235 226 202 255", align: "west");

            var nextXpIsStock = IsStockRankChildBlock(nextXpBlock, "rs1", "rs1", "100", "20");
            var nextXpLocal = nextXpBlock is not null
                ? _layoutResolver.ResolveElement(
                    nextXpBlock.GetPropertyValue("xpos") ?? "rs1",
                    nextXpBlock.GetPropertyValue("ypos") ?? "rs1",
                    nextXpBlock.GetPropertyValue("wide") ?? "100",
                    nextXpBlock.GetPropertyValue("tall") ?? "20",
                    xpAreaLocal.Width,
                    xpAreaLocal.Height)
                : new ResolvedRect(xpAreaLocal.Width - 90, 10, 90, 11);
            var nextXpWidth = Math.Min(xpLabelMaxW, nextXpLocal.Width);
            var nextXpX = Math.Max(
                curXpRect.X + curXpRect.Width + 2.0,
                bgLocal.X + statsLocal.X + xpAreaLocal.X + xpAreaLocal.Width - nextXpWidth);
            var nextXpRect = nextXpIsStock
                ? new ResolvedRect(
                    nextXpX,
                    xpLabelY,
                    nextXpWidth,
                    11.0)
                : new ResolvedRect(
                    bgLocal.X + statsLocal.X + xpAreaLocal.X + nextXpLocal.X,
                    bgLocal.Y + statsLocal.Y + xpAreaLocal.Y + nextXpLocal.Y,
                    nextXpLocal.Width,
                    nextXpLocal.Height);
            AddRankChild(rankPanel, "NextLevelXPLabel", "Experiencia siguiente nivel", HudElementKind.Text, nextXpBlock, nextXpRect,
                labelText: "126500 exp", font: nextXpBlock?.GetPropertyValue("font") ?? "ItemFontAttribSmall", fgColor: nextXpBlock?.GetPropertyValue("fgcolor_override") ?? "235 226 202 255", align: "east");

            elementsByKey.TryGetValue("CycleRankTypeButton", out var cycleBtn);
            var gearLocalX = cycleBtn is not null
                ? Math.Clamp(cycleBtn.CanvasX - rankPanel.CanvasX, 0, Math.Max(0, panelW - 16))
                : Math.Max(0, bgLocal.X + bgLocal.Width - 19.0);
            var gearLocalY = cycleBtn is not null
                ? Math.Clamp(cycleBtn.CanvasY - rankPanel.CanvasY, 0, Math.Max(0, panelH - 16))
                : Math.Max(0, bgLocal.Y + 4.0);
            var gearRect = new ResolvedRect(
                gearLocalX,
                gearLocalY,
                cycleBtn?.CanvasWidth > 0 ? cycleBtn.CanvasWidth : 15,
                cycleBtn?.CanvasHeight > 0 ? cycleBtn.CanvasHeight : 15);
            AddRankChild(rankPanel, "CycleRankTypeButton", "Botón de perfil/ajustes", HudElementKind.ActionButton, cycleBtn?.SourceBlock, gearRect,
                image: cycleBtn?.Image ?? "glyph_options", fgColor: "235 226 202 255", bgColor: "46 43 42 220", scaleImage: true);

            PopulateRankPanelSubElements(rankPanel);
            OverlayModifiedNestedChildrenOnSubElements(rankPanel);
        }
        catch
        {
            // Mantener carga segura si pvprankpanel.res no existe o está incompleto.
        }
    }

    private ResolvedRect ResolveRankBgChildRect(
        VdfBlockNode? block,
        ResolvedRect bgLocal,
        double fallbackX,
        double fallbackY,
        double fallbackW,
        double fallbackH)
    {
        var r = block is not null
            ? _layoutResolver.ResolveElement(
                block.GetPropertyValue("xpos") ?? fallbackX.ToString(CultureInfo.InvariantCulture),
                block.GetPropertyValue("ypos") ?? fallbackY.ToString(CultureInfo.InvariantCulture),
                block.GetPropertyValue("wide") ?? fallbackW.ToString(CultureInfo.InvariantCulture),
                block.GetPropertyValue("tall") ?? fallbackH.ToString(CultureInfo.InvariantCulture),
                bgLocal.Width,
                bgLocal.Height)
            : new ResolvedRect(fallbackX, fallbackY, fallbackW, fallbackH);
        return new ResolvedRect(
            Math.Round(bgLocal.X + r.X, 1),
            Math.Round(bgLocal.Y + r.Y, 1),
            Math.Round(Math.Min(r.Width, Math.Max(20, bgLocal.Width - r.X)), 1),
            Math.Round(r.Height, 1));
    }

    private static void AddRankChild(
        HudVisualElement rankPanel,
        string id,
        string friendlyName,
        HudElementKind kind,
        VdfBlockNode? sourceBlock,
        ResolvedRect localRect,
        string? labelText = null,
        string? font = null,
        string? fgColor = null,
        string? bgColor = null,
        string? borderName = null,
        string? image = null,
        string? align = null,
        bool scaleImage = false)
    {
        var clampedWidth = Math.Round(Math.Clamp(localRect.Width, 6, Math.Max(6, rankPanel.CanvasWidth)), 1);
        var clampedHeight = Math.Round(Math.Clamp(localRect.Height, 6, Math.Max(6, rankPanel.CanvasHeight)), 1);
        var clampedLocalX = Math.Round(Math.Clamp(localRect.X, 0, Math.Max(0, rankPanel.CanvasWidth - clampedWidth)), 1);
        var clampedLocalY = Math.Round(Math.Clamp(localRect.Y, 0, Math.Max(0, rankPanel.CanvasHeight - clampedHeight)), 1);
        rankPanel.NestedChildren.Add(new HudVisualElement
        {
            Id = id,
            FieldName = id,
            ControlName = sourceBlock?.GetPropertyValue("ControlName") ?? "EditablePanel",
            FriendlyName = friendlyName,
            Kind = kind,
            IsNestedChild = true,
            ParentContainerId = rankPanel.Id,
            ParentContainerElement = rankPanel,
            ParentOffsetX = rankPanel.CanvasX,
            ParentOffsetY = rankPanel.CanvasY,
            ParentContainerWidth = rankPanel.CanvasWidth,
            ParentContainerHeight = rankPanel.CanvasHeight,
            CanvasX = Math.Round(rankPanel.CanvasX + clampedLocalX, 1),
            CanvasY = Math.Round(rankPanel.CanvasY + clampedLocalY, 1),
            CanvasWidth = clampedWidth,
            CanvasHeight = clampedHeight,
            XPosRaw = Math.Round(clampedLocalX).ToString(CultureInfo.InvariantCulture),
            YPosRaw = Math.Round(clampedLocalY).ToString(CultureInfo.InvariantCulture),
            WideRaw = Math.Round(clampedWidth).ToString(CultureInfo.InvariantCulture),
            TallRaw = Math.Round(clampedHeight).ToString(CultureInfo.InvariantCulture),
            Visible = sourceBlock is null || ParseBoolFlag(sourceBlock.GetPropertyValue("visible"), defaultValue: true),
            Enabled = true,
            ZPos = int.TryParse(sourceBlock?.GetPropertyValue("zpos"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var z) ? z : 10,
            LabelText = labelText,
            Font = font,
            FgColorRaw = fgColor,
            BgColorRaw = bgColor,
            BorderName = borderName,
            Image = image,
            TextAlignmentRaw = align,
            ScaleImage = scaleImage,
            SourceBlock = sourceBlock
        });
    }

    /// <summary>
    /// Mantiene sincronizados de forma idempotente todos los NestedChildren respecto a la posición
    /// y tamaño actual del contenedor padre para evitar que queden desfasados o duplicados al arrastrar o redimensionar.
    /// </summary>
    public static void SyncNestedChildrenToParentBounds(
        HudVisualElement parent,
        double parentX,
        double parentY,
        double parentW,
        double parentH)
    {
        if (parent.NestedChildren.Count == 0)
        {
            return;
        }

        var safeParentW = Math.Max(10.0, parentW);
        var safeParentH = Math.Max(10.0, parentH);
        foreach (var child in parent.NestedChildren)
        {
            var dx = parentX - child.ParentOffsetX;
            var dy = parentY - child.ParentOffsetY;
            var resized = child.ParentContainerWidth is { } prevPw && Math.Abs(prevPw - safeParentW) > 0.5 ||
                          child.ParentContainerHeight is { } prevPh && Math.Abs(prevPh - safeParentH) > 0.5;
            child.ParentOffsetX = parentX;
            child.ParentOffsetY = parentY;
            child.ParentContainerWidth = safeParentW;
            child.ParentContainerHeight = safeParentH;
            if (Math.Abs(dx) > 0.001 || Math.Abs(dy) > 0.001)
            {
                child.CanvasX = Math.Round(child.CanvasX + dx, 1);
                child.CanvasY = Math.Round(child.CanvasY + dy, 1);
            }

            if (resized)
            {
                child.CanvasWidth = Math.Round(Math.Min(child.CanvasWidth, safeParentW), 1);
                child.CanvasHeight = Math.Round(Math.Min(child.CanvasHeight, safeParentH), 1);
                child.CanvasX = Math.Round(Math.Clamp(child.CanvasX, parentX, parentX + Math.Max(0, safeParentW - child.CanvasWidth)), 1);
                child.CanvasY = Math.Round(Math.Clamp(child.CanvasY, parentY, parentY + Math.Max(0, safeParentH - child.CanvasHeight)), 1);
            }

            if (child.NestedChildren.Count > 0)
            {
                SyncNestedChildrenToParentBounds(child, child.CanvasX, child.CanvasY, child.CanvasWidth, child.CanvasHeight);
            }
        }
    }

    private static ResolvedRect ComputeSafePvpRankBgRect(double panelW, double panelH)
    {
        var safeW = Math.Max(120.0, panelW);
        var safeH = Math.Max(48.0, panelH);
        if (Math.Abs(safeW - 320.0) <= 1.0 && Math.Abs(safeH - 100.0) <= 1.0)
        {
            return new ResolvedRect(60.0, 20.0, 260.0, 60.0);
        }

        var bgX = Math.Round(Math.Clamp(safeW * 0.1875, 42.0, 68.0));
        var bgW = Math.Max(80.0, Math.Round(safeW - bgX));
        var maxBgH = Math.Max(44.0, safeH - 8.0);
        var bgH = safeH >= 100.0
            ? Math.Round(safeH - 40.0)
            : Math.Round(Math.Clamp(safeH - 10.0, Math.Min(maxBgH, 48.0), maxBgH));
        var bgY = Math.Round(Math.Max(2.0, (safeH - bgH) / 2.0));
        return new ResolvedRect(bgX, bgY, bgW, bgH);
    }

    private static bool IsStockRankChildBlock(
        VdfBlockNode? block,
        string stockX,
        string stockY,
        string stockW,
        string stockH)
    {
        if (block is null)
        {
            return true;
        }

        return string.Equals(block.GetPropertyValue("xpos")?.Trim(), stockX, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(block.GetPropertyValue("ypos")?.Trim(), stockY, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(block.GetPropertyValue("wide")?.Trim(), stockW, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(block.GetPropertyValue("tall")?.Trim(), stockH, StringComparison.OrdinalIgnoreCase);
    }

    private static void PopulateRankPanelSubElements(HudVisualElement rankPanel)
    {
        var safeBg = ComputeSafePvpRankBgRect(rankPanel.CanvasWidth, rankPanel.CanvasHeight);
        rankPanel.SubElements.Clear();
        rankPanel.SubElements.Add(new HudSubElementPreview
        {
            Id = "RankCardBackgroundPreview",
            ControlName = "EditablePanel",
            X = safeBg.X,
            Y = safeBg.Y,
            Width = safeBg.Width,
            Height = safeBg.Height,
            ZPos = 0,
            Visible = true,
            BgColorRaw = rankPanel.BgColorRaw ?? "46 43 42 230",
            BorderName = rankPanel.BorderName ?? "MainMenuBGBorder"
        });

        foreach (var child in rankPanel.NestedChildren)
        {
            rankPanel.SubElements.Add(new HudSubElementPreview
            {
                Id = child.Id,
                ControlName = child.ControlName,
                X = child.CanvasX - rankPanel.CanvasX,
                Y = child.CanvasY - rankPanel.CanvasY,
                Width = child.CanvasWidth,
                Height = child.CanvasHeight,
                ZPos = child.ZPos + 1,
                Visible = child.Visible,
                LabelText = child.LabelText,
                Font = child.Font,
                TextAlignmentRaw = child.TextAlignmentRaw,
                Image = child.Image,
                ScaleImage = child.ScaleImage,
                BorderName = child.BorderName,
                FgColorRaw = child.FgColorRaw,
                BgColorRaw = child.BgColorRaw
            });
        }
    }

    private (ResolvedRect BgLocal, ResolvedRect StatsLocal, ResolvedRect XpAreaLocal) ResolvePvpRankLayoutOffsets(
        VdfDocument? pvpDoc,
        HudVisualElement rankPanel)
    {
        var panelW = Math.Max(120.0, rankPanel.CanvasWidth);
        var panelH = Math.Max(48.0, rankPanel.CanvasHeight);

        var bgPanelBlock = pvpDoc?.FirstRootBlock?.FindBlock("BGPanel");
        var statsBlock = bgPanelBlock?.FindBlock("StatsContainer");
        var xpBarBlock = statsBlock?.FindBlock("XPBar");

        var bgLocal = bgPanelBlock is not null
            ? _layoutResolver.ResolveElement(
                bgPanelBlock.GetPropertyValue("xpos") ?? "rs1",
                bgPanelBlock.GetPropertyValue("ypos") ?? "20",
                bgPanelBlock.GetPropertyValue("wide") ?? "260",
                bgPanelBlock.GetPropertyValue("tall") ?? "f40",
                panelW,
                panelH)
            : ComputeSafePvpRankBgRect(panelW, panelH);

        if (bgLocal.Height < 36.0 || bgLocal.Width < 100.0)
        {
            bgLocal = ComputeSafePvpRankBgRect(panelW, panelH);
        }

        var statsLocal = statsBlock is not null
            ? _layoutResolver.ResolveElement(
                statsBlock.GetPropertyValue("xpos") ?? "rs1-5",
                statsBlock.GetPropertyValue("ypos") ?? "0",
                statsBlock.GetPropertyValue("wide") ?? "f70",
                statsBlock.GetPropertyValue("tall") ?? "f0",
                bgLocal.Width,
                bgLocal.Height)
            : new ResolvedRect(65, 0, Math.Max(80, bgLocal.Width - 70), bgLocal.Height);

        var xpAreaLocal = xpBarBlock is not null
            ? _layoutResolver.ResolveElement(
                xpBarBlock.GetPropertyValue("xpos") ?? "cs-0.5",
                xpBarBlock.GetPropertyValue("ypos") ?? "rs1-3",
                xpBarBlock.GetPropertyValue("wide") ?? "p1",
                xpBarBlock.GetPropertyValue("tall") ?? "30",
                statsLocal.Width,
                statsLocal.Height)
            : new ResolvedRect(0, Math.Max(0, statsLocal.Height - 33), statsLocal.Width, 30);

        if (xpAreaLocal.Y < 0)
        {
            var safeXpH = Math.Min(xpAreaLocal.Height, Math.Max(18.0, statsLocal.Height - 4.0));
            xpAreaLocal = xpAreaLocal with
            {
                Y = Math.Max(0.0, statsLocal.Height - safeXpH - 2.0),
                Height = safeXpH
            };
        }

        return (bgLocal, statsLocal, xpAreaLocal);
    }

    private void SyncPvpRankContainerStateToVdf(HudScreenDocument screenDocument, HudVisualElement rankPanel)
    {
        if (!rankPanel.BoundsModifiedByUser)
        {
            return;
        }

        if (screenDocument.RootBlock?.FindBlock("RankModelPanel") is { } rankModelBlock &&
            rankModelBlock.FindProperty("tf2studio_hidden") is null)
        {
            var dx = Math.Round(rankPanel.CanvasX - 77.0);
            var dy = Math.Round(rankPanel.CanvasY - 72.0);
            var modelX = -256.0 + dx;
            var modelY = -120.0 + dy;
            rankModelBlock.SetProperty("xpos", modelX >= 0 ? $"cs-0.5+{modelX:0}" : $"cs-0.5{modelX:0}");
            rankModelBlock.SetProperty("ypos", modelY >= 0 ? $"cs-0.5+{modelY:0}" : $"cs-0.5{modelY:0}");
        }

        if (screenDocument.PvpRankDocument?.FirstRootBlock is not { } pvpRoot)
        {
            return;
        }

        var isStockSize = Math.Abs(rankPanel.CanvasWidth - 320.0) <= 1.0 &&
                          Math.Abs(rankPanel.CanvasHeight - 100.0) <= 1.0;
        var bgBlock = pvpRoot.FindBlock("BGPanel");
        if (bgBlock is null)
        {
            return;
        }

        var alreadyCustomBg =
            !string.Equals(bgBlock.GetPropertyValue("tall"), "f40", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(bgBlock.GetPropertyValue("wide"), "260", StringComparison.OrdinalIgnoreCase);

        if (isStockSize && !alreadyCustomBg)
        {
            return;
        }

        var safeBg = ComputeSafePvpRankBgRect(rankPanel.CanvasWidth, rankPanel.CanvasHeight);
        bgBlock.SetProperty("xpos", Math.Round(safeBg.X).ToString(CultureInfo.InvariantCulture));
        bgBlock.SetProperty("ypos", Math.Round(safeBg.Y).ToString(CultureInfo.InvariantCulture));
        bgBlock.SetProperty("wide", Math.Round(safeBg.Width).ToString(CultureInfo.InvariantCulture));
        bgBlock.SetProperty("tall", Math.Round(safeBg.Height).ToString(CultureInfo.InvariantCulture));

        if (bgBlock.FindBlock("StatsContainer") is { } statsBlock)
        {
            var statsX = Math.Round(Math.Clamp(65.0, 46.0, Math.Max(46.0, safeBg.Width - 65.0)));
            var statsW = Math.Max(60.0, Math.Round(safeBg.Width - statsX - 5.0));
            statsBlock.SetProperty("xpos", statsX.ToString(CultureInfo.InvariantCulture));
            statsBlock.SetProperty("ypos", "0");
            statsBlock.SetProperty("wide", statsW.ToString(CultureInfo.InvariantCulture));
            statsBlock.SetProperty("tall", "f0");

            if (statsBlock.FindBlock("XPBar") is { } xpBarBlock)
            {
                var xpH = Math.Round(Math.Clamp(safeBg.Height * 0.5, 22.0, Math.Max(22.0, safeBg.Height - 10.0)));
                xpBarBlock.SetProperty("xpos", "0");
                xpBarBlock.SetProperty("ypos", "rs1-3");
                xpBarBlock.SetProperty("wide", "p1");
                xpBarBlock.SetProperty("tall", xpH.ToString(CultureInfo.InvariantCulture));
            }
        }
    }

    private void SyncRankPanelChildToVdf(
        HudScreenDocument screenDocument,
        HudVisualElement rankPanel,
        HudVisualElement child)
    {
        if (string.Equals(child.Id, "CycleRankTypeButton", StringComparison.OrdinalIgnoreCase))
        {
            var cycleBlock = screenDocument.RootBlock?.FindBlock("CycleRankTypeButton") ?? child.SourceBlock;
            if (cycleBlock is null)
            {
                return;
            }

            if (child.BoundsModifiedByUser || rankPanel.BoundsModifiedByUser)
            {
                cycleBlock.SetProperty("xpos", _layoutResolver.ToVguiCoordinate(
                    child.CanvasX, _layoutResolver.CanvasWidth, child.CanvasWidth, cycleBlock.GetPropertyValue("xpos")));
                cycleBlock.SetProperty("ypos", _layoutResolver.ToVguiCoordinate(
                    child.CanvasY, _layoutResolver.CanvasHeight, child.CanvasHeight, cycleBlock.GetPropertyValue("ypos")));
                cycleBlock.SetProperty("wide", Math.Round(child.CanvasWidth).ToString(CultureInfo.InvariantCulture));
                cycleBlock.SetProperty("tall", Math.Round(child.CanvasHeight).ToString(CultureInfo.InvariantCulture));
            }

            cycleBlock.SetProperty("visible", child.Visible ? "1" : "0");
            return;
        }

        if (child.SourceBlock is not { } rankChildBlock || !child.HasAnyUserEdits)
        {
            return;
        }

        if (child.BoundsModifiedByUser)
        {
            var (bgLocal, statsLocal, xpAreaLocal) = ResolvePvpRankLayoutOffsets(screenDocument.PvpRankDocument, rankPanel);
            var localX = child.CanvasX - rankPanel.CanvasX;
            var localY = child.CanvasY - rankPanel.CanvasY;
            var parentW = Math.Max(20.0, rankPanel.CanvasWidth);
            var parentH = Math.Max(20.0, rankPanel.CanvasHeight);
            if (string.Equals(child.Id, "NameLabel", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(child.Id, "DescLine1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(child.Id, "DescLine2", StringComparison.OrdinalIgnoreCase))
            {
                localX -= bgLocal.X;
                localY -= bgLocal.Y;
                parentW = Math.Max(20.0, bgLocal.Width);
                parentH = Math.Max(14.0, bgLocal.Height);
            }
            else if (string.Equals(child.Id, "ProgressBarsContainer", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(child.Id, "CurrentXPLabel", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(child.Id, "NextLevelXPLabel", StringComparison.OrdinalIgnoreCase))
            {
                localX -= bgLocal.X + statsLocal.X + xpAreaLocal.X;
                localY -= bgLocal.Y + statsLocal.Y + xpAreaLocal.Y;
                parentW = Math.Max(20.0, xpAreaLocal.Width);
                parentH = Math.Max(14.0, xpAreaLocal.Height);
            }

            var safeX = Math.Round(Math.Clamp(localX, 0.0, Math.Max(0.0, parentW - 6.0)));
            var safeY = Math.Round(Math.Clamp(localY, 0.0, Math.Max(0.0, parentH - 6.0)));
            var safeW = Math.Round(Math.Clamp(child.CanvasWidth, 6.0, Math.Max(6.0, parentW - safeX)));
            var safeH = Math.Round(Math.Clamp(child.CanvasHeight, 6.0, Math.Max(6.0, parentH - safeY)));

            rankChildBlock.SetProperty("xpos", safeX.ToString(CultureInfo.InvariantCulture));
            rankChildBlock.SetProperty("ypos", safeY.ToString(CultureInfo.InvariantCulture));
            rankChildBlock.SetProperty("wide", safeW.ToString(CultureInfo.InvariantCulture));
            rankChildBlock.SetProperty("tall", safeH.ToString(CultureInfo.InvariantCulture));
        }

        if (child.SpecialTextOrFontModifiedByUser)
        {
            SetOrClearOptionalProperty(rankChildBlock, "font", child.Font);
            if (!string.IsNullOrWhiteSpace(child.FgColorRaw))
            {
                rankChildBlock.SetProperty("fgcolor_override", NormalizeVdfColorValue(child.FgColorRaw) ?? child.FgColorRaw);
            }
        }

        if (child.VisibleModifiedByUser)
        {
            rankChildBlock.SetProperty("visible", child.Visible ? "1" : "0");
        }
    }

    private static string? FindBundledTemplateFileForRank(string referenceFilePath)
    {
        var dir = Path.GetDirectoryName(referenceFilePath);
        while (!string.IsNullOrWhiteSpace(dir))
        {
            var candidate = Path.Combine(dir, "Templates", "DefaultTF2", "resource", "ui", "pvprankpanel.res");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = Path.GetDirectoryName(dir);
        }

        var appCandidate = Path.Combine(AppContext.BaseDirectory, "Templates", "DefaultTF2", "resource", "ui", "pvprankpanel.res");
        return File.Exists(appCandidate) ? appCandidate : null;
    }
}

