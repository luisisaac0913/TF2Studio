using System.IO.Compression;
using System.Text;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Materials;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Services;

public sealed record HudExportProgress(
    int Percentage,
    string Stage,
    string? Detail = null);

public sealed record HudExportResult(
    string OutputDirectory,
    int FilesExported,
    IReadOnlyList<string> Warnings,
    int SkippedUnchangedCount = 0);

public sealed record HudDifferentialExportSummary(
    int TotalExportableFiles,
    int IncludedFiles,
    int SkippedUnchangedFiles);

public sealed record ImportedMediaResource(
    string VguiImageValue,
    string AbsoluteFilePath,
    bool IsGif);

public sealed record AutoexecConflictReport(
    bool TfCfgAutoexecExists,
    string TfCfgAutoexecPath,
    bool TfCfgAutoexecAlreadyExecsTf2Studio,
    IReadOnlyList<string> ConflictingCustomAutoexecMods);

public interface IHudScreenService
{
    string? ResolveScreenFilePath(StudioProject project, HudScreenDefinition definition);

    HudProjectDiagnosticsReport InspectProjectDiagnostics(StudioProject project);

    Task<Result<HudScreenDocument>> LoadScreenAsync(
        StudioProject project,
        HudScreenDefinition definition,
        CancellationToken cancellationToken = default);

    Task<Result> SaveScreenAsync(
        HudScreenDocument screenDocument,
        CancellationToken cancellationToken = default);

    bool SyncContainerLayout(HudScreenDocument screenDocument);

    void ResolveLayoutForMode(HudScreenDocument screenDocument, bool useMinmode);

    HudVisualElement? EnsureElementMaterialized(HudScreenDocument screenDocument, HudVisualElement element);

    void SyncElementToVdf(HudScreenDocument screenDocument, HudVisualElement element);

    HudVisualElement? MaterializeChildSubBlock(
        HudScreenDocument screenDocument,
        HudVisualElement parent,
        string childKey,
        string controlName,
        Action<VdfBlockNode>? configureDefaults = null);

    HudVisualElement CloneElementForDuplicate(
        HudVisualElement source,
        string newId,
        double offsetX = 10.0,
        double offsetY = 10.0);

    void DetachPinToSiblingPreservingBounds(
        HudScreenDocument screenDocument,
        HudVisualElement element,
        bool useMinmode,
        double? liveX = null,
        double? liveY = null,
        double? liveWidth = null,
        double? liveHeight = null);

    Task<Result<VdfDocument>> LoadClientSchemeAsync(
        StudioProject project,
        CancellationToken cancellationToken = default);

    Task<Result> SaveClientSchemeAsync(
        StudioProject project,
        VdfDocument schemeDocument,
        CancellationToken cancellationToken = default);

    Task<Result<ImportedMediaResource>> ImportMediaAssetAsync(
        StudioProject project,
        string sourceFilePath,
        CancellationToken cancellationToken = default);

    HudDifferentialExportSummary InspectDifferentialExport(
        StudioProject project,
        string? templateRootDirectory = null);

    Task<Result<HudExportResult>> ExportHudAsync(
        StudioProject project,
        string targetParentDirectory,
        CancellationToken cancellationToken = default,
        IProgress<HudExportProgress>? progress = null,
        bool differentialOnly = false,
        string? templateRootDirectory = null);

    Task<Result<HudExportResult>> ExportHudToZipAsync(
        StudioProject project,
        string targetZipFilePath,
        CancellationToken cancellationToken = default,
        IProgress<HudExportProgress>? progress = null,
        bool differentialOnly = false,
        string? templateRootDirectory = null);

    Task<HudExportValidationResult> ValidateHudForExportAsync(
        StudioProject project,
        CancellationToken cancellationToken = default);

    IReadOnlyList<string> DetectConflictingCustomHuds(
        string customRootDirectory,
        string currentHudName);

    AutoexecConflictReport InspectAutoexecConflicts(
        string customRootDirectory,
        string currentHudName);

    Task<Result> EnsureTfAutoexecExecAsync(
        string tfCfgAutoexecPath,
        CancellationToken cancellationToken = default);

    Task<Result<HudInstallResult>> InstallToCustomAsync(
        StudioProject project,
        string customRootDirectory,
        CancellationToken cancellationToken = default,
        IProgress<HudExportProgress>? progress = null,
        bool differentialOnly = false,
        string? templateRootDirectory = null);

    Task<Result> UninstallFromCustomAsync(
        string hudName,
        string customRootDirectory,
        CancellationToken cancellationToken = default);
}

public sealed class HudScreenService : IHudScreenService
{
    private readonly VdfParser _vdfParser;
    private readonly VdfSerializer _vdfSerializer;
    private readonly HudScreenParser _screenParser;

    public HudScreenService(
        VdfParser vdfParser,
        VdfSerializer vdfSerializer,
        HudScreenParser screenParser)
    {
        _vdfParser = vdfParser;
        _vdfSerializer = vdfSerializer;
        _screenParser = screenParser;
    }

    public string? ResolveScreenFilePath(StudioProject project, HudScreenDefinition definition)
    {
        if (project is null || string.IsNullOrWhiteSpace(project.RootDirectory) || !Directory.Exists(project.RootDirectory))
        {
            return null;
        }

        return ResolveScreenCandidate(project.RootDirectory, definition)?.FullPath;
    }

    public HudProjectDiagnosticsReport InspectProjectDiagnostics(StudioProject project)
    {
        if (project is null || string.IsNullOrWhiteSpace(project.RootDirectory))
        {
            return new HudProjectDiagnosticsReport(false, null, [], [], [], []);
        }

        return HudImportDiagnostics.InspectProject(project.RootDirectory, _vdfParser);
    }

    public Task<Result<HudScreenDocument>> LoadScreenAsync(
        StudioProject project,
        HudScreenDefinition definition,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var resolved = ResolveScreenCandidate(project.RootDirectory, definition);
            var fullPath = resolved?.FullPath
                ?? Path.GetFullPath(Path.Combine(project.RootDirectory, definition.RelativePath));
            var effectiveRelPath = resolved?.RelativePath ?? definition.RelativePath;
            var usedEquivalent = resolved?.UsedEquivalent == true;

            if (!File.Exists(fullPath))
            {
                TryCopyFromBundledTemplate(definition.RelativePath, fullPath);
            }

            if (HudScreenParser.RequiresHudLayoutFile(effectiveRelPath) ||
                HudScreenParser.RequiresHudLayoutFile(definition.RelativePath))
            {
                var hudLayoutPath = Path.GetFullPath(Path.Combine(project.RootDirectory, "scripts", "hudlayout.res"));
                if (!File.Exists(hudLayoutPath))
                {
                    TryCopyFromBundledTemplate("scripts/hudlayout.res", hudLayoutPath);
                }
            }

            if (!File.Exists(fullPath))
            {
                return Task.FromResult(Result<HudScreenDocument>.Failure(
                    "Hud.ScreenNotFound",
                    $"No se encontró el archivo '{definition.RelativePath}' en el proyecto."));
            }

            var effectiveDefinition = string.Equals(effectiveRelPath, definition.RelativePath, StringComparison.OrdinalIgnoreCase)
                ? definition
                : definition with { RelativePath = effectiveRelPath };

            var doc = _screenParser.ParseFile(effectiveDefinition, fullPath, project.RootDirectory);
            if (usedEquivalent)
            {
                var eqNotice = $"Pantalla resuelta mediante archivo equivalente '{effectiveRelPath}' (en lugar de '{definition.RelativePath}').";
                if (!doc.Warnings.Contains(eqNotice, StringComparer.Ordinal))
                {
                    doc.Warnings.Insert(0, eqNotice);
                }
            }

            HudImportDiagnostics.AppendScreenAnimationNotices(doc, project.RootDirectory);
            return Task.FromResult(Result<HudScreenDocument>.Success(doc));
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result<HudScreenDocument>.Failure(
                "Hud.LoadFailed",
                $"Error al leer '{definition.RelativePath}': {ex.Message}"));
        }
    }

    public bool SyncContainerLayout(HudScreenDocument screenDocument) =>
        _screenParser.SyncHudLayoutContainer(screenDocument);

    public void ResolveLayoutForMode(HudScreenDocument screenDocument, bool useMinmode) =>
        _screenParser.ResolveLayoutForMode(screenDocument, useMinmode);

    public HudVisualElement? EnsureElementMaterialized(HudScreenDocument screenDocument, HudVisualElement element) =>
        _screenParser.EnsureElementMaterialized(screenDocument, element);

    public void SyncElementToVdf(HudScreenDocument screenDocument, HudVisualElement element) =>
        _screenParser.SyncElementToVdf(screenDocument, element);

    public HudVisualElement? MaterializeChildSubBlock(
        HudScreenDocument screenDocument,
        HudVisualElement parent,
        string childKey,
        string controlName,
        Action<VdfBlockNode>? configureDefaults = null) =>
        _screenParser.MaterializeChildSubBlock(screenDocument, parent, childKey, controlName, configureDefaults);

    public HudVisualElement CloneElementForDuplicate(
        HudVisualElement source,
        string newId,
        double offsetX = 10.0,
        double offsetY = 10.0) =>
        _screenParser.CloneElementForDuplicate(source, newId, offsetX, offsetY);

    public void DetachPinToSiblingPreservingBounds(
        HudScreenDocument screenDocument,
        HudVisualElement element,
        bool useMinmode,
        double? liveX = null,
        double? liveY = null,
        double? liveWidth = null,
        double? liveHeight = null) =>
        _screenParser.DetachPinToSiblingPreservingBounds(screenDocument, element, useMinmode, liveX, liveY, liveWidth, liveHeight);

    public async Task<Result> SaveScreenAsync(
        HudScreenDocument screenDocument,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (screenDocument.IsVirtualHudLayoutScreen &&
                !string.IsNullOrWhiteSpace(screenDocument.TargetBlockName))
            {
                foreach (var element in screenDocument.Elements)
                {
                    _screenParser.SyncElementToVdf(screenDocument, element);
                }

                var updatedVirtualBlock = screenDocument.Elements
                    .FirstOrDefault(e => string.Equals(e.Id, screenDocument.TargetBlockName, StringComparison.OrdinalIgnoreCase))
                    ?.SourceBlock
                    ?? screenDocument.RootBlock?.FindBlock(screenDocument.TargetBlockName);

                if (updatedVirtualBlock is not null)
                {
                    await SaveMergedHudLayoutBlockAsync(
                        screenDocument.FilePath,
                        updatedVirtualBlock,
                        screenDocument.VdfDocument,
                        cancellationToken);
                }
                else
                {
                    var virtualSerialized = _vdfSerializer.Serialize(screenDocument.VdfDocument);
                    await WriteTextAtomicallyAsync(screenDocument.FilePath, virtualSerialized, createBackup: true, cancellationToken);
                }

                return Result.Success();
            }

            var hudLayoutUpdated = _screenParser.SyncHudLayoutContainer(screenDocument);

            foreach (var element in screenDocument.Elements)
            {
                if (!element.IsInheritedFromBase || element.HasAnyUserEdits)
                {
                    _screenParser.SyncElementToVdf(screenDocument, element);
                }
            }

            var serialized = _vdfSerializer.Serialize(screenDocument.VdfDocument);
            await WriteTextAtomicallyAsync(screenDocument.FilePath, serialized, createBackup: true, cancellationToken);

            if (string.Equals(screenDocument.ScreenId, "loading_dialog", StringComparison.OrdinalIgnoreCase))
            {
                await SyncLoadingDialogNoBannerAsync(screenDocument, serialized, cancellationToken);
            }

            if (string.Equals(screenDocument.ScreenId, "main_menu", StringComparison.OrdinalIgnoreCase))
            {
                await SyncMainMenuZOrderWithMovedDashboardAsync(screenDocument, cancellationToken);
                if (screenDocument.PvpRankDocument is not null &&
                    !string.IsNullOrWhiteSpace(screenDocument.PvpRankFilePath) &&
                    screenDocument.Elements.Any(e =>
                        string.Equals(e.Id, "RankPanel", StringComparison.OrdinalIgnoreCase) &&
                        (e.BoundsModifiedByUser ||
                         e.NestedChildren.Any(c => c.HasAnyUserEdits &&
                                                   !string.Equals(c.Id, "CycleRankTypeButton", StringComparison.OrdinalIgnoreCase)))))
                {
                    var rankSerialized = _vdfSerializer.Serialize(screenDocument.PvpRankDocument);
                    await WriteTextAtomicallyAsync(screenDocument.PvpRankFilePath, rankSerialized, createBackup: true, cancellationToken);
                }
            }

            if (string.Equals(screenDocument.ScreenId, "mode_selector", StringComparison.OrdinalIgnoreCase))
            {
                await SyncMainMenuAndLoadingHierarchyForDashboardAsync(screenDocument, cancellationToken);
            }

            if (screenDocument.HudLayoutDocument is not null &&
                !string.IsNullOrWhiteSpace(screenDocument.HudLayoutFilePath) &&
                (hudLayoutUpdated ||
                 screenDocument.HudLayoutContainer?.BoundsModifiedByUser == true ||
                 screenDocument.HudLayoutContainer?.MinmodeBoundsModifiedByUser == true))
            {
                var updatedContainerBlock = screenDocument.HudLayoutContainer is not null
                    ? screenDocument.HudLayoutDocument.FirstRootBlock?.FindBlock(screenDocument.HudLayoutContainer.Id)
                    : null;

                if (updatedContainerBlock is not null)
                {
                    await SaveMergedHudLayoutBlockAsync(
                        screenDocument.HudLayoutFilePath,
                        updatedContainerBlock,
                        screenDocument.HudLayoutDocument,
                        cancellationToken);
                }
                else
                {
                    var layoutSerialized = _vdfSerializer.Serialize(screenDocument.HudLayoutDocument);
                    await WriteTextAtomicallyAsync(screenDocument.HudLayoutFilePath, layoutSerialized, createBackup: true, cancellationToken);
                }
            }

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure("Hud.SaveFailed", $"No se pudo guardar '{screenDocument.RelativePath}': {ex.Message}");
        }
    }

    private async Task SaveMergedHudLayoutBlockAsync(
        string hudLayoutPath,
        VdfBlockNode updatedBlock,
        VdfDocument fallbackDocument,
        CancellationToken cancellationToken)
    {
        VdfDocument documentToWrite;
        if (File.Exists(hudLayoutPath))
        {
            var currentText = await File.ReadAllTextAsync(hudLayoutPath, cancellationToken);
            documentToWrite = _vdfParser.Parse(currentText);
            if (!HudScreenParser.MergeBlockIntoDocument(documentToWrite, updatedBlock))
            {
                documentToWrite = fallbackDocument;
            }
        }
        else
        {
            documentToWrite = fallbackDocument;
        }

        var layoutSerialized = _vdfSerializer.Serialize(documentToWrite);
        await WriteTextAtomicallyAsync(hudLayoutPath, layoutSerialized, createBackup: true, cancellationToken);
    }

    private async Task SyncMainMenuZOrderWithMovedDashboardAsync(
        HudScreenDocument mainMenuDoc,
        CancellationToken cancellationToken)
    {
        var hudRoot = ResolveHudRootDirectory(mainMenuDoc);
        if (string.IsNullOrWhiteSpace(hudRoot))
        {
            return;
        }

        var dashPath = Path.Combine(hudRoot, "resource", "ui", "matchmakingdashboard.res");
        if (!File.Exists(dashPath))
        {
            return;
        }

        var dashDoc = _vdfParser.Parse(await File.ReadAllTextAsync(dashPath, cancellationToken));
        var mmBlock = dashDoc.FirstRootBlock?.FindBlock("MMDashboard");
        if (mmBlock is null || !IsMatchmakingDashboardMovedOrExpanded(mmBlock, out var mmZPos) || mmZPos >= 0)
        {
            return;
        }

        var menuRoot = mainMenuDoc.RootBlock?.FindBlock("MainMenuOverride");
        if (menuRoot is null)
        {
            return;
        }

        var hasMenuZPos = int.TryParse(
            menuRoot.GetPropertyValue("zpos")?.Trim(),
            System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture,
            out var currentMenuZPos);
        var desiredMenuZPos = mmZPos - 1;
        if (hasMenuZPos && currentMenuZPos <= desiredMenuZPos)
        {
            return;
        }

        menuRoot.SetProperty("zpos", desiredMenuZPos.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var updatedMenuText = _vdfSerializer.Serialize(mainMenuDoc.VdfDocument);
        await WriteTextAtomicallyAsync(mainMenuDoc.FilePath, updatedMenuText, createBackup: false, cancellationToken);
    }

    private async Task SyncMainMenuAndLoadingHierarchyForDashboardAsync(
        HudScreenDocument screenDocument,
        CancellationToken cancellationToken)
    {
        var mmBlock = screenDocument.RootBlock?.FindBlock("MMDashboard");
        if (mmBlock is null)
        {
            return;
        }

        var hudRoot = ResolveHudRootDirectory(screenDocument);
        if (string.IsNullOrWhiteSpace(hudRoot))
        {
            return;
        }

        var isMovedOrExpanded = IsMatchmakingDashboardMovedOrExpanded(mmBlock, out var mmZPos);
        var mainMenuPath = Path.Combine(hudRoot, "resource", "ui", "mainmenuoverride.res");

        if (isMovedOrExpanded && mmZPos < 0)
        {
            // Mantener MainMenuOverride (incluyendo Background / ColorOverlay) por debajo de MMDashboard (zpos -1)
            // para que FindAGameButton permanezca visible y clicable en el menú principal, pero debajo de LoadingDialog/StatSummary (>= 0).
            if (File.Exists(mainMenuPath))
            {
                var menuText = await File.ReadAllTextAsync(mainMenuPath, cancellationToken);
                var menuDoc = _vdfParser.Parse(menuText);
                var menuRoot = menuDoc.FirstRootBlock?.FindBlock("MainMenuOverride");
                if (menuRoot is not null)
                {
                    var hasMenuZPos = int.TryParse(
                        menuRoot.GetPropertyValue("zpos")?.Trim(),
                        System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out var currentMenuZPos);
                    var desiredMenuZPos = mmZPos - 1; // -2 cuando MMDashboard es -1
                    if (!hasMenuZPos || currentMenuZPos > desiredMenuZPos)
                    {
                        menuRoot.SetProperty("zpos", desiredMenuZPos.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        await WriteTextAtomicallyAsync(mainMenuPath, _vdfSerializer.Serialize(menuDoc), createBackup: true, cancellationToken);
                    }
                }
            }

            // Si algún HUD de terceros hubiera dejado TFStatsSummary o LoadingDialog con zpos < 0, devolverlos a 0 (>= 0 > -1)
            await EnsureMinimumZPosIfPresentAsync(
                Path.Combine(hudRoot, "resource", "ui", "statsummary.res"),
                "TFStatsSummary",
                minZPos: 0,
                cancellationToken);
            await EnsureMinimumZPosIfPresentAsync(
                Path.Combine(hudRoot, "resource", "loadingdialog.res"),
                "LoadingDialog",
                minZPos: 0,
                cancellationToken);
            return;
        }

        if (!isMovedOrExpanded && File.Exists(mainMenuPath))
        {
            var menuText = await File.ReadAllTextAsync(mainMenuPath, cancellationToken);
            var menuDoc = _vdfParser.Parse(menuText);
            var menuRoot = menuDoc.FirstRootBlock?.FindBlock("MainMenuOverride");
            if (menuRoot is not null &&
                string.Equals(menuRoot.GetPropertyValue("zpos")?.Trim(), "-2", StringComparison.Ordinal))
            {
                menuRoot.SetProperty("zpos", "0");
                await WriteTextAtomicallyAsync(mainMenuPath, _vdfSerializer.Serialize(menuDoc), createBackup: true, cancellationToken);
            }
        }
    }

    private async Task EnsureMinimumZPosIfPresentAsync(
        string filePath,
        string rootBlockKey,
        int minZPos,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath))
        {
            return;
        }

        var text = await File.ReadAllTextAsync(filePath, cancellationToken);
        var doc = _vdfParser.Parse(text);
        var rootBlock = doc.FirstRootBlock?.FindBlock(rootBlockKey);
        if (rootBlock is null)
        {
            return;
        }

        var hasZPos = int.TryParse(
            rootBlock.GetPropertyValue("zpos")?.Trim(),
            System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture,
            out var currentZPos);
        if (!hasZPos || currentZPos >= minZPos)
        {
            return;
        }

        rootBlock.SetProperty("zpos", minZPos.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await WriteTextAtomicallyAsync(filePath, _vdfSerializer.Serialize(doc), createBackup: true, cancellationToken);
    }

    private static bool IsMatchmakingDashboardMovedOrExpanded(VdfBlockNode mmBlock, out int mmZPos)
    {
        _ = int.TryParse(
            mmBlock.GetPropertyValue("ypos")?.Trim(),
            System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture,
            out var mmYPos);
        _ = int.TryParse(
            mmBlock.GetPropertyValue("tall")?.Trim(),
            System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture,
            out var mmTall);
        _ = int.TryParse(
            mmBlock.GetPropertyValue("expanded_height")?.Trim(),
            System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture,
            out var mmExpandedHeight);
        _ = int.TryParse(
            mmBlock.GetPropertyValue("zpos")?.Trim(),
            System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture,
            out mmZPos);

        return mmYPos > 0 || mmTall > 35 || mmExpandedHeight > 35;
    }

    private static string? ResolveHudRootDirectory(HudScreenDocument screenDocument) =>
        !string.IsNullOrWhiteSpace(screenDocument.HudRootDirectory)
            ? screenDocument.HudRootDirectory
            : Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(screenDocument.FilePath)));

    private async Task SyncLoadingDialogNoBannerAsync(
        HudScreenDocument screenDocument,
        string serializedLoadingDialog,
        CancellationToken cancellationToken)
    {
        var dir = Path.GetDirectoryName(screenDocument.FilePath);
        if (string.IsNullOrWhiteSpace(dir))
        {
            return;
        }

        var noBannerPath = Path.Combine(dir, "loadingdialognobanner.res");
        if (!File.Exists(noBannerPath))
        {
            TryCopyFromBundledTemplate("resource/loadingdialognobanner.res", noBannerPath);
        }

        if (!File.Exists(noBannerPath))
        {
            return;
        }

        var sourceCloneDoc = _vdfParser.Parse(serializedLoadingDialog);
        var sourceRoot = sourceCloneDoc.FirstRootBlock;
        var noBannerDoc = _vdfParser.Parse(await File.ReadAllTextAsync(noBannerPath, cancellationToken));
        var noBannerRoot = noBannerDoc.FirstRootBlock;
        if (sourceRoot is null || noBannerRoot is null)
        {
            return;
        }

        string[] sharedBlockNames = ["InfoLabel", "progress", "CancelButton"];
        foreach (var blockName in sharedBlockNames)
        {
            var src = sourceRoot.FindBlock(blockName);
            if (src is not null)
            {
                HudScreenParser.MergeBlockIntoDocument(noBannerDoc, src);
            }
        }

        // Sincronizar propiedades visuales del contenedor LoadingDialog conservando alto compacto sin banner
        var srcDialog = sourceRoot.FindBlock("LoadingDialog");
        var dstDialog = noBannerRoot.FindBlock("LoadingDialog");
        if (srcDialog is not null && dstDialog is not null)
        {
            var originalNoBannerTall = dstDialog.GetPropertyValue("tall") ?? "112";
            foreach (var prop in srcDialog.Properties)
            {
                if (string.Equals(prop.Key, "tall", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                dstDialog.SetProperty(prop.Key, prop.Value);
            }

            var resolver = new VguiLayoutResolver();
            var minCompactTall = resolver.ResolveSize(originalNoBannerTall, VguiLayoutResolver.DefaultCanvasHeight, 112);
            var requiredBottom = minCompactTall;
            foreach (var blockName in sharedBlockNames)
            {
                var childBlock = noBannerRoot.FindBlock(blockName);
                if (childBlock is null)
                {
                    continue;
                }

                var childY = resolver.ResolveCoordinate(childBlock.GetPropertyValue("ypos"), minCompactTall, 24);
                var childH = resolver.ResolveSize(childBlock.GetPropertyValue("tall"), minCompactTall, 24);
                requiredBottom = Math.Max(requiredBottom, childY + childH + 16);
            }

            dstDialog.SetProperty(
                "tall",
                ((int)Math.Ceiling(requiredBottom)).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        // Sincronizar elementos agregados por el usuario (TF2Studio_*) y remover huérfanos en no-banner
        var sourceCustomBlocks = sourceRoot.Blocks
            .Where(b => b.Key.StartsWith("TF2Studio_", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var sourceCustomKeys = sourceCustomBlocks
            .Select(b => b.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        noBannerRoot.Children.RemoveAll(n =>
            n is VdfBlockNode b &&
            b.Key.StartsWith("TF2Studio_", StringComparison.OrdinalIgnoreCase) &&
            !sourceCustomKeys.Contains(b.Key));

        foreach (var customBlock in sourceCustomBlocks)
        {
            HudScreenParser.MergeBlockIntoDocument(noBannerDoc, customBlock);
        }

        var noBannerSerialized = _vdfSerializer.Serialize(noBannerDoc);
        await WriteTextAtomicallyAsync(noBannerPath, noBannerSerialized, createBackup: true, cancellationToken);
    }

    public async Task<Result<VdfDocument>> LoadClientSchemeAsync(
        StudioProject project,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var schemePath = Path.GetFullPath(Path.Combine(project.RootDirectory, "resource", "clientscheme.res"));
            if (!File.Exists(schemePath))
            {
                TryCopyFromBundledTemplate("resource/clientscheme.res", schemePath);
            }

            if (!File.Exists(schemePath))
            {
                return Result<VdfDocument>.Failure(
                    "Hud.ClientSchemeNotFound",
                    "No se encontró 'resource/clientscheme.res' en el proyecto.");
            }

            var content = await File.ReadAllTextAsync(schemePath, cancellationToken);
            var doc = _vdfParser.Parse(content);
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { schemePath };
            await PopulateClientSchemeBaseDocumentsAsync(
                project.RootDirectory,
                schemePath,
                doc,
                doc.BaseDocuments,
                visited,
                depth: 0,
                cancellationToken);
            return Result<VdfDocument>.Success(doc);
        }
        catch (Exception ex)
        {
            return Result<VdfDocument>.Failure(
                "Hud.ClientSchemeLoadFailed",
                $"Error al leer ClientScheme.res: {ex.Message}");
        }
    }

    private async Task PopulateClientSchemeBaseDocumentsAsync(
        string projectRootDirectory,
        string currentFilePath,
        VdfDocument currentDocument,
        List<VdfDocument> targetBaseDocuments,
        HashSet<string> visitedPaths,
        int depth,
        CancellationToken cancellationToken)
    {
        if (depth >= 8)
        {
            return;
        }

        var fullRoot = Path.GetFullPath(projectRootDirectory);
        var currentDir = Path.GetDirectoryName(Path.GetFullPath(currentFilePath)) ?? fullRoot;

        foreach (var directive in currentDocument.Children.OfType<VdfDirectiveNode>())
        {
            var raw = directive.RawDirective.Trim();
            if (!raw.StartsWith("#base", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var remainder = raw[5..].Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(remainder))
            {
                continue;
            }

            var candidate = Path.GetFullPath(Path.Combine(currentDir, remainder.Replace('/', Path.DirectorySeparatorChar)));
            if (!candidate.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(candidate) ||
                !visitedPaths.Add(candidate))
            {
                continue;
            }

            try
            {
                var baseText = await File.ReadAllTextAsync(candidate, cancellationToken);
                var baseDoc = _vdfParser.Parse(baseText);
                await PopulateClientSchemeBaseDocumentsAsync(
                    fullRoot,
                    candidate,
                    baseDoc,
                    targetBaseDocuments,
                    visitedPaths,
                    depth + 1,
                    cancellationToken);
                targetBaseDocuments.Add(baseDoc);
            }
            catch
            {
                // Ignorar archivos #base externos ilegibles sin bloquear el esquema principal
            }
        }
    }

    public async Task<Result> SaveClientSchemeAsync(
        StudioProject project,
        VdfDocument schemeDocument,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var schemePath = Path.GetFullPath(Path.Combine(project.RootDirectory, "resource", "clientscheme.res"));
            var serialized = _vdfSerializer.Serialize(schemeDocument);
            await WriteTextAtomicallyAsync(schemePath, serialized, createBackup: true, cancellationToken);
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure(
                "Hud.ClientSchemeSaveFailed",
                $"No se pudo guardar ClientScheme.res: {ex.Message}");
        }
    }

    public async Task<Result<ImportedMediaResource>> ImportMediaAssetAsync(
        StudioProject project,
        string sourceFilePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
        {
            return Result<ImportedMediaResource>.Failure(
                "Hud.MediaNotFound",
                "El archivo de imagen seleccionado no existe.");
        }

        try
        {
            var ext = Path.GetExtension(sourceFilePath).ToLowerInvariant();
            var isGif = ext == ".gif";
            var baseName = SanitizeFileName(Path.GetFileNameWithoutExtension(sourceFilePath));

            if (!isGif)
            {
                // Usar materials/vgui/replay/thumbnails/ para compatibilidad con servidores Valve (sv_pure 1)
                var materialsDir = Path.Combine(project.RootDirectory, "materials", "vgui", "replay", "thumbnails");
                Directory.CreateDirectory(materialsDir);

                var uniqueStem = baseName;
                var counter = 1;
                while (File.Exists(Path.Combine(materialsDir, $"{uniqueStem}.vtf")) ||
                       File.Exists(Path.Combine(materialsDir, $"{uniqueStem}.png")))
                {
                    uniqueStem = $"{baseName}_{counter}";
                    counter++;
                }

                var pngBytes = await File.ReadAllBytesAsync(sourceFilePath, cancellationToken);
                var vtfBytes = VtfGenerator.CreateVtfFromPngBytes(pngBytes);
                var vmtText = VtfGenerator.BuildVmtContent($"vgui/replay/thumbnails/{uniqueStem}");

                var pngPreviewPath = Path.Combine(materialsDir, $"{uniqueStem}.png");
                var vtfPath = Path.Combine(materialsDir, $"{uniqueStem}.vtf");
                var vmtPath = Path.Combine(materialsDir, $"{uniqueStem}.vmt");

                await File.WriteAllBytesAsync(pngPreviewPath, pngBytes, cancellationToken);
                await File.WriteAllBytesAsync(vtfPath, vtfBytes, cancellationToken);
                await File.WriteAllTextAsync(vmtPath, vmtText, new UTF8Encoding(false), cancellationToken);

                // En Source Engine ImagePanel resuelve rutas relativas a materials/vgui/
                var vguiImage = $"replay/thumbnails/{uniqueStem}";
                return Result<ImportedMediaResource>.Success(
                    new ImportedMediaResource(vguiImage, pngPreviewPath, IsGif: false));
            }

            var customMaterialsDir = Path.Combine(project.RootDirectory, "materials", "vgui", "custom");
            Directory.CreateDirectory(customMaterialsDir);

            var safeFileName = $"{baseName}{ext}";
            var targetPath = Path.Combine(customMaterialsDir, safeFileName);
            var gifCounter = 1;
            while (File.Exists(targetPath))
            {
                safeFileName = $"{baseName}_{gifCounter}{ext}";
                targetPath = Path.Combine(customMaterialsDir, safeFileName);
                gifCounter++;
            }

            await using var src = new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            await using var dst = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None);
            await src.CopyToAsync(dst, cancellationToken);

            var gifVguiImage = $"custom/{safeFileName}";
            return Result<ImportedMediaResource>.Success(
                new ImportedMediaResource(gifVguiImage, targetPath, IsGif: true));
        }
        catch (Exception ex)
        {
            return Result<ImportedMediaResource>.Failure(
                "Hud.MediaImportFailed",
                $"No se pudo importar la imagen: {ex.Message}");
        }
    }

    public async Task<HudExportValidationResult> ValidateHudForExportAsync(
        StudioProject project,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(project.RootDirectory) || !Directory.Exists(project.RootDirectory))
        {
            return new HudExportValidationResult(false, "La carpeta del proyecto HUD no existe.", []);
        }

        var infoVdfPath = Path.Combine(project.RootDirectory, "info.vdf");
        if (!File.Exists(infoVdfPath))
        {
            return new HudExportValidationResult(
                false,
                "Falta el archivo obligatorio 'info.vdf' en la raíz del proyecto HUD.",
                []);
        }

        try
        {
            var infoContent = await File.ReadAllTextAsync(infoVdfPath, cancellationToken);
            var infoDoc = _vdfParser.Parse(infoContent);
            var uiVersion = HudImportDiagnostics.ExtractUiVersionFromInfoVdf(infoDoc);
            if (!string.Equals(uiVersion, "3", StringComparison.Ordinal))
            {
                return new HudExportValidationResult(
                    false,
                    "El archivo 'info.vdf' debe contener '\"ui_version\" \"3\"' para ser válido en Team Fortress 2.",
                    []);
            }
        }
        catch (Exception ex)
        {
            return new HudExportValidationResult(false, $"No se pudo validar 'info.vdf': {ex.Message}", []);
        }

        var hasResources =
            Directory.Exists(Path.Combine(project.RootDirectory, "resource")) ||
            Directory.Exists(Path.Combine(project.RootDirectory, "scripts")) ||
            Directory.Exists(Path.Combine(project.RootDirectory, "materials")) ||
            Directory.Exists(Path.Combine(project.RootDirectory, "media")) ||
            Directory.Exists(Path.Combine(project.RootDirectory, "sound"));

        if (!hasResources)
        {
            return new HudExportValidationResult(
                false,
                "El proyecto no contiene carpetas de recursos HUD (resource/, scripts/, materials/, media/ o sound/).",
                []);
        }

        var gifFiles = Directory
            .EnumerateFiles(project.RootDirectory, "*.gif", SearchOption.AllDirectories)
            .Where(path => !IsInsideBackupsDirectory(project.RootDirectory, path))
            .Select(path => Path.GetRelativePath(project.RootDirectory, path).Replace('\\', '/'))
            .ToList();

        var warnings = new List<string>();
        if (gifFiles.Count > 0)
        {
            warnings.Add(
                $"Se detectaron {gifFiles.Count} archivo(s) GIF ({string.Join(", ", gifFiles.Take(3))}). " +
                "Para que Team Fortress 2 los muestre animados dentro del juego, requieren conversión externa a .vtf animado; el resto del HUD se exportará con normalidad.");
        }

        var hasCircleShapes = Directory
            .EnumerateFiles(project.RootDirectory, "*.res", SearchOption.AllDirectories)
            .Where(path => !IsInsideBackupsDirectory(project.RootDirectory, path))
            .Any(path =>
            {
                try
                {
                    var text = File.ReadAllText(path);
                    return text.Contains("\"tf2studio_shape\"", StringComparison.OrdinalIgnoreCase) &&
                           text.Contains("\"circle\"", StringComparison.OrdinalIgnoreCase);
                }
                catch
                {
                    return false;
                }
            });

        if (hasCircleShapes)
        {
            warnings.Add(
                "Se detectaron elementos Círculo: Source Engine VGUI los dibuja con esquinas redondeadas (PaintBackgroundType \"2\"); para un círculo perfecto en TF2 se requiere asignar una textura .vtf circular.");
        }

        var audioValidator = new Tf2AudioAssetService();
        foreach (var audioRelPath in new[]
                 {
                     Tf2AudioAssetService.HitsoundRelativePath,
                     Tf2AudioAssetService.KillsoundRelativePath,
                     Tf2AudioAssetService.ButtonHoverRelativePath,
                     Tf2AudioAssetService.ButtonClickRelativePath,
                     StartupAndMusicService.GameStartupWavRelativePath
                 })
        {
            var audioFullPath = Path.Combine(project.RootDirectory, audioRelPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(audioFullPath))
            {
                continue;
            }

            var inspection = audioValidator.InspectFile(audioFullPath);
            if (!inspection.IsTf2Compatible)
            {
                warnings.Add(
                    $"Audio '{audioRelPath}' podría no reproducirse en TF2: {inspection.IssueMessage ?? inspection.FormatSummary}");
            }
        }

        var menuMp3FullPath = Path.Combine(
            project.RootDirectory,
            StartupAndMusicService.GameStartupMp3RelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(menuMp3FullPath))
        {
            var mp3Inspection = StartupAndMusicService.InspectMp3File(menuMp3FullPath);
            if (mp3Inspection.IsValidMp3 && mp3Inspection.SampleRate > 0 && !mp3Inspection.IsTf2Compatible)
            {
                warnings.Add(mp3Inspection.WarningMessage ??
                    $"Música del menú a {mp3Inspection.SampleRate} Hz: TF2 requiere MP3 a 44100 Hz.");
            }
        }

        return new HudExportValidationResult(true, null, warnings);
    }

    public IReadOnlyList<string> DetectConflictingCustomHuds(
        string customRootDirectory,
        string currentHudName)
    {
        if (string.IsNullOrWhiteSpace(customRootDirectory) || !Directory.Exists(customRootDirectory))
        {
            return [];
        }

        var conflicts = new List<string>();
        foreach (var dir in Directory.EnumerateDirectories(customRootDirectory))
        {
            var name = Path.GetFileName(dir);
            if (string.Equals(name, currentHudName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var hasInfoVdf = File.Exists(Path.Combine(dir, "info.vdf"));
            var hasResourceUi = Directory.Exists(Path.Combine(dir, "resource", "ui"));
            if (hasInfoVdf || hasResourceUi)
            {
                conflicts.Add(name);
            }
        }

        conflicts.Sort(StringComparer.OrdinalIgnoreCase);
        return conflicts;
    }

    public AutoexecConflictReport InspectAutoexecConflicts(
        string customRootDirectory,
        string currentHudName)
    {
        if (string.IsNullOrWhiteSpace(customRootDirectory))
        {
            return new AutoexecConflictReport(false, string.Empty, false, []);
        }

        var fullCustom = Path.GetFullPath(customRootDirectory);
        var tfRoot = Directory.GetParent(fullCustom)?.FullName;
        var tfAutoexecPath = tfRoot is not null
            ? Path.Combine(tfRoot, "cfg", "autoexec.cfg")
            : string.Empty;

        var tfAutoexecExists = !string.IsNullOrWhiteSpace(tfAutoexecPath) && File.Exists(tfAutoexecPath);
        var alreadyExecs = false;
        if (tfAutoexecExists)
        {
            try
            {
                var content = File.ReadAllText(tfAutoexecPath);
                alreadyExecs = content.Contains("tf2studio_autoexec", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                alreadyExecs = false;
            }
        }

        var customConflicts = new List<string>();
        if (Directory.Exists(fullCustom))
        {
            foreach (var dir in Directory.EnumerateDirectories(fullCustom))
            {
                var name = Path.GetFileName(dir);
                if (string.Equals(name, currentHudName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (File.Exists(Path.Combine(dir, "cfg", "autoexec.cfg")))
                {
                    customConflicts.Add(name);
                }
            }

            customConflicts.Sort(StringComparer.OrdinalIgnoreCase);
        }

        return new AutoexecConflictReport(tfAutoexecExists, tfAutoexecPath, alreadyExecs, customConflicts);
    }

    public async Task<Result> EnsureTfAutoexecExecAsync(
        string tfCfgAutoexecPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(tfCfgAutoexecPath))
        {
            return Result.Failure("Hud.AutoexecEmptyPath", "La ruta de tf/cfg/autoexec.cfg es obligatoria.");
        }

        try
        {
            var fullPath = Path.GetFullPath(tfCfgAutoexecPath);
            var existing = File.Exists(fullPath)
                ? await File.ReadAllTextAsync(fullPath, cancellationToken)
                : null;
            var merged = Tf2CfgGeneratorService.MergeMarkedSection(existing, "exec tf2studio_autoexec");
            await WriteTextAtomicallyAsync(fullPath, merged, createBackup: File.Exists(fullPath), cancellationToken);
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure("Hud.AutoexecUpdateFailed", $"No se pudo actualizar tf/cfg/autoexec.cfg: {ex.Message}");
        }
    }

    public HudDifferentialExportSummary InspectDifferentialExport(
        StudioProject project,
        string? templateRootDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (string.IsNullOrWhiteSpace(project.RootDirectory) || !Directory.Exists(project.RootDirectory))
        {
            return new HudDifferentialExportSummary(0, 0, 0);
        }

        var plan = BuildExportFilePlan(
            project.RootDirectory,
            differentialOnly: true,
            templateRootDirectory,
            CancellationToken.None);
        return new HudDifferentialExportSummary(
            plan.TotalExportableFiles,
            plan.FilesToExport.Count,
            plan.SkippedUnchangedCount);
    }

    public async Task<Result<HudExportResult>> ExportHudAsync(
        StudioProject project,
        string targetParentDirectory,
        CancellationToken cancellationToken = default,
        IProgress<HudExportProgress>? progress = null,
        bool differentialOnly = false,
        string? templateRootDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(targetParentDirectory))
        {
            return Result<HudExportResult>.Failure("Hud.ExportEmptyTarget", "Selecciona una carpeta destino para exportar.");
        }

        var lastPercent = 0;
        ReportProgress(progress, ref lastPercent, 2, "Validando proyecto HUD...", project.Name);

        var validation = await Task.Run(() => ValidateHudForExportAsync(project, cancellationToken), cancellationToken);
        if (!validation.IsValid)
        {
            return Result<HudExportResult>.Failure("Hud.ExportValidationFailed", validation.ErrorMessage!);
        }

        try
        {
            var exportRoot = Path.Combine(Path.GetFullPath(targetParentDirectory), project.Name);
            ReportProgress(
                progress,
                ref lastPercent,
                10,
                differentialOnly ? "Calculando exportación diferencial..." : "Preparando archivos para exportar...",
                project.Name);

            var plan = await Task.Run(
                () => BuildExportFilePlan(project.RootDirectory, differentialOnly, templateRootDirectory, cancellationToken),
                cancellationToken);

            if (differentialOnly && Directory.Exists(exportRoot))
            {
                ReportProgress(progress, ref lastPercent, 14, "Limpiando archivos obsoletos...", project.Name);
                await Task.Run(() => PruneObsoleteFiles(exportRoot, plan.FilesToExport), cancellationToken);
            }

            var exportedCount = await Task.Run(
                () => CopyPlannedFilesWithProgressAsync(
                    exportRoot,
                    plan.FilesToExport,
                    skipEditorMetadataStageLookup: true,
                    progress,
                    startPercent: 16,
                    endPercent: 90,
                    baseStage: "Copiando archivos del HUD...",
                    cancellationToken),
                cancellationToken);

            lastPercent = Math.Max(lastPercent, 90);
            ReportProgress(progress, ref lastPercent, 93, "Procesando materiales y texturas...", null);
            await Task.Run(() => MigrateLegacyCustomTexturesForSvPureAsync(exportRoot, cancellationToken), cancellationToken);

            var detail = differentialOnly
                ? $"{exportedCount} archivos copiados · {plan.SkippedUnchangedCount} sin cambios omitidos"
                : $"{exportedCount} archivos copiados";
            ReportProgress(progress, ref lastPercent, 100, "Exportación completada.", detail);
            return Result<HudExportResult>.Success(
                new HudExportResult(exportRoot, exportedCount, validation.Warnings, plan.SkippedUnchangedCount));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Result<HudExportResult>.Failure("Hud.ExportFailed", $"No se pudo exportar el HUD: {ex.Message}");
        }
    }

    public async Task<Result<HudExportResult>> ExportHudToZipAsync(
        StudioProject project,
        string targetZipFilePath,
        CancellationToken cancellationToken = default,
        IProgress<HudExportProgress>? progress = null,
        bool differentialOnly = false,
        string? templateRootDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(targetZipFilePath))
        {
            return Result<HudExportResult>.Failure("Hud.ExportZipEmptyTarget", "Selecciona una ruta destino para el archivo .zip.");
        }

        var lastPercent = 0;
        ReportProgress(progress, ref lastPercent, 2, "Validando proyecto HUD...", project.Name);

        var validation = await Task.Run(() => ValidateHudForExportAsync(project, cancellationToken), cancellationToken);
        if (!validation.IsValid)
        {
            return Result<HudExportResult>.Failure("Hud.ExportValidationFailed", validation.ErrorMessage!);
        }

        var fullZipPath = Path.GetFullPath(targetZipFilePath);
        var stagingParent = Path.Combine(Path.GetTempPath(), $"TF2StudioZip_{Guid.NewGuid():N}");
        var stagedHudRoot = Path.Combine(stagingParent, project.Name);
        var tempZipPath = $"{fullZipPath}.{Guid.NewGuid():N}.tmp";

        try
        {
            var zipParentDir = Path.GetDirectoryName(fullZipPath);
            if (!string.IsNullOrEmpty(zipParentDir))
            {
                Directory.CreateDirectory(zipParentDir);
            }

            ReportProgress(
                progress,
                ref lastPercent,
                10,
                differentialOnly ? "Calculando exportación diferencial..." : "Preparando archivos para empaquetar...",
                project.Name);

            var plan = await Task.Run(
                () => BuildExportFilePlan(project.RootDirectory, differentialOnly, templateRootDirectory, cancellationToken),
                cancellationToken);

            await Task.Run(
                () => CopyPlannedFilesWithProgressAsync(
                    stagedHudRoot,
                    plan.FilesToExport,
                    skipEditorMetadataStageLookup: true,
                    progress,
                    startPercent: 14,
                    endPercent: 52,
                    baseStage: "Preparando paquete del HUD...",
                    cancellationToken),
                cancellationToken);

            lastPercent = Math.Max(lastPercent, 52);
            ReportProgress(progress, ref lastPercent, 56, "Procesando materiales y texturas...", null);
            await Task.Run(() => MigrateLegacyCustomTexturesForSvPureAsync(stagedHudRoot, cancellationToken), cancellationToken);

            var packedCount = await Task.Run(() =>
            {
                var stagedFiles = Directory
                    .EnumerateFiles(stagedHudRoot, "*", SearchOption.AllDirectories)
                    .Select(path => (FullPath: path, RelativePath: Path.GetRelativePath(stagedHudRoot, path)))
                    .OrderBy(entry => entry.RelativePath, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                using (var archive = ZipFile.Open(tempZipPath, ZipArchiveMode.Create))
                {
                    var total = stagedFiles.Count;
                    var processed = 0;
                    var zipLastPercent = 58;
                    foreach (var (filePath, relativePath) in stagedFiles)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var entryName = $"{project.Name}/{relativePath.Replace('\\', '/')}";
                        archive.CreateEntryFromFile(filePath, entryName, CompressionLevel.Optimal);
                        processed++;

                        if (progress is not null && total > 0)
                        {
                            var computed = 58 + (int)Math.Floor((processed / (double)total) * 38.0);
                            computed = Math.Clamp(computed, zipLastPercent, 96);
                            if (computed > zipLastPercent || processed == total)
                            {
                                zipLastPercent = computed;
                                progress.Report(new HudExportProgress(computed, "Comprimiendo paquete .zip...", entryName));
                            }
                        }
                    }
                }

                File.Move(tempZipPath, fullZipPath, overwrite: true);
                return stagedFiles.Count;
            }, cancellationToken);

            lastPercent = Math.Max(lastPercent, 96);
            var detail = differentialOnly
                ? $"{packedCount} archivos empaquetados · {plan.SkippedUnchangedCount} sin cambios omitidos"
                : $"{packedCount} archivos empaquetados";
            ReportProgress(progress, ref lastPercent, 100, "Archivo .zip exportado correctamente.", detail);

            return Result<HudExportResult>.Success(
                new HudExportResult(fullZipPath, packedCount, validation.Warnings, plan.SkippedUnchangedCount));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Result<HudExportResult>.Failure("Hud.ExportZipFailed", $"No se pudo generar el archivo .zip: {ex.Message}");
        }
        finally
        {
            if (File.Exists(tempZipPath))
            {
                try
                {
                    File.Delete(tempZipPath);
                }
                catch
                {
                    // Ignorar fallo de limpieza temporal.
                }
            }

            if (Directory.Exists(stagingParent))
            {
                try
                {
                    Directory.Delete(stagingParent, recursive: true);
                }
                catch
                {
                    // Ignorar fallo de limpieza temporal.
                }
            }
        }
    }

    public async Task<Result<HudInstallResult>> InstallToCustomAsync(
        StudioProject project,
        string customRootDirectory,
        CancellationToken cancellationToken = default,
        IProgress<HudExportProgress>? progress = null,
        bool differentialOnly = false,
        string? templateRootDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(customRootDirectory))
        {
            return Result<HudInstallResult>.Failure("Hud.InstallEmptyTarget", "Selecciona una carpeta tf/custom válida.");
        }

        var lastPercent = 0;
        ReportProgress(progress, ref lastPercent, 2, "Validando proyecto HUD...", project.Name);

        var validation = await Task.Run(() => ValidateHudForExportAsync(project, cancellationToken), cancellationToken);
        if (!validation.IsValid)
        {
            return Result<HudInstallResult>.Failure("Hud.InstallValidationFailed", validation.ErrorMessage!);
        }

        try
        {
            var fullCustomRoot = Path.GetFullPath(customRootDirectory);
            Directory.CreateDirectory(fullCustomRoot);

            var installTarget = Path.Combine(fullCustomRoot, project.Name);
            string? backupDir = null;

            if (Directory.Exists(installTarget))
            {
                ReportProgress(progress, ref lastPercent, 10, "Creando copia de seguridad en Backups/...", project.Name);
                backupDir = Path.Combine(
                    project.RootDirectory,
                    "Backups",
                    $"{project.Name}_{DateTime.Now:yyyyMMdd_HHmmss_fff}");

                await Task.Run(
                    () => CopyDirectoryFilesWithProgressAsync(
                        installTarget,
                        backupDir,
                        skipEditorMetadata: false,
                        progress,
                        startPercent: 10,
                        endPercent: 25,
                        baseStage: "Respaldando instalación previa...",
                        cancellationToken),
                    cancellationToken);

                lastPercent = Math.Max(lastPercent, 25);
                Directory.Delete(installTarget, recursive: true);
            }
            else
            {
                ReportProgress(progress, ref lastPercent, 20, "Preparando instalación en tf/custom/...", project.Name);
            }

            var plan = await Task.Run(
                () => BuildExportFilePlan(project.RootDirectory, differentialOnly, templateRootDirectory, cancellationToken),
                cancellationToken);

            var copyStart = Math.Max(lastPercent, 25);
            var copiedCount = await Task.Run(
                () => CopyPlannedFilesWithProgressAsync(
                    installTarget,
                    plan.FilesToExport,
                    skipEditorMetadataStageLookup: true,
                    progress,
                    startPercent: copyStart,
                    endPercent: 88,
                    baseStage: "Instalando archivos en tf/custom/...",
                    cancellationToken),
                cancellationToken);

            lastPercent = Math.Max(lastPercent, 88);
            ReportProgress(progress, ref lastPercent, 91, "Procesando materiales, fuentes y sonidos...", null);
            CleanOrphanedMediaAndAudioFiles(project.RootDirectory, installTarget);
            await Task.Run(() => MigrateLegacyCustomTexturesForSvPureAsync(installTarget, cancellationToken), cancellationToken);

            ReportProgress(progress, ref lastPercent, 96, "Aplicando configuración e instalando en tf/custom...", project.Name);
            var warnings = validation.Warnings.ToList();
            if (File.Exists(Path.Combine(installTarget, "cfg", "tf2studio_autoexec.cfg")))
            {
                var autoexecReport = InspectAutoexecConflicts(fullCustomRoot, project.Name);
                if (autoexecReport.TfCfgAutoexecExists && !autoexecReport.TfCfgAutoexecAlreadyExecsTf2Studio)
                {
                    warnings.Add(
                        $"Existe '{autoexecReport.TfCfgAutoexecPath}': en TF2 los archivos en tf/custom/ pueden quedar sombreados o reemplazar tu autoexec.cfg original; añade 'exec tf2studio_autoexec' si tus ajustes CFG no cargan al iniciar.");
                }

                if (autoexecReport.ConflictingCustomAutoexecMods.Count > 0)
                {
                    warnings.Add(
                        $"Otras carpetas en tf/custom/ contienen su propio cfg/autoexec.cfg ({string.Join(", ", autoexecReport.ConflictingCustomAutoexecMods)}) y pueden impedir por prioridad que se ejecute cfg/autoexec.cfg de '{project.Name}'. Ejecuta 'exec tf2studio_autoexec' desde tu autoexec principal si hace falta.");
                }
            }

            var completeDetail = differentialOnly
                ? $"{copiedCount} archivos copiados · {plan.SkippedUnchangedCount} sin cambios omitidos"
                : $"{copiedCount} archivos copiados";
            ReportProgress(progress, ref lastPercent, 100, "Instalación completada en tf/custom/.", completeDetail);
            return Result<HudInstallResult>.Success(
                new HudInstallResult(installTarget, backupDir, copiedCount, warnings, plan.SkippedUnchangedCount));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Result<HudInstallResult>.Failure("Hud.InstallFailed", $"No se pudo instalar el HUD en tf/custom/: {ex.Message}");
        }
    }

    public Task<Result> UninstallFromCustomAsync(
        string hudName,
        string customRootDirectory,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(hudName) || string.IsNullOrWhiteSpace(customRootDirectory))
        {
            return Task.FromResult(Result.Failure("Hud.UninstallInvalidArgs", "Especifica el nombre del HUD y la carpeta tf/custom/."));
        }

        try
        {
            var targetDir = Path.Combine(Path.GetFullPath(customRootDirectory), hudName.Trim());
            if (Directory.Exists(targetDir))
            {
                Directory.Delete(targetDir, recursive: true);
            }

            return Task.FromResult(Result.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure("Hud.UninstallFailed", $"No se pudo desinstalar el HUD: {ex.Message}"));
        }
    }

    private sealed record PlannedExportFile(string SourcePath, string RelativePath);

    private sealed record DifferentialExportPlan(
        IReadOnlyList<PlannedExportFile> FilesToExport,
        int TotalExportableFiles,
        int SkippedUnchangedCount);

    private static DifferentialExportPlan BuildExportFilePlan(
        string projectRoot,
        bool differentialOnly,
        string? templateRootOverride,
        CancellationToken cancellationToken)
    {
        var exportable = new List<PlannedExportFile>();
        foreach (var filePath in Directory.EnumerateFiles(projectRoot, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ShouldSkipEditorMetadataFile(projectRoot, filePath))
            {
                continue;
            }

            exportable.Add(new PlannedExportFile(filePath, Path.GetRelativePath(projectRoot, filePath)));
        }

        exportable.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.RelativePath, b.RelativePath));
        if (!differentialOnly)
        {
            return new DifferentialExportPlan(exportable, exportable.Count, 0);
        }

        var resolvedTemplateRoot = !string.IsNullOrWhiteSpace(templateRootOverride) && Directory.Exists(templateRootOverride)
            ? Path.GetFullPath(templateRootOverride)
            : ResolveDefaultTemplateDirectory();
        if (resolvedTemplateRoot is null)
        {
            return new DifferentialExportPlan(exportable, exportable.Count, 0);
        }

        var templateFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var templateFile in Directory.EnumerateFiles(resolvedTemplateRoot, "*", SearchOption.AllDirectories))
        {
            var normRel = Path.GetRelativePath(resolvedTemplateRoot, templateFile).Replace('\\', '/');
            templateFiles[normRel] = templateFile;
        }

        var projectFilesByNormRel = new Dictionary<string, PlannedExportFile>(StringComparer.OrdinalIgnoreCase);
        var includedNormRels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in exportable)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var normRel = item.RelativePath.Replace('\\', '/');
            projectFilesByNormRel[normRel] = item;

            if (normRel.Equals("info.vdf", StringComparison.OrdinalIgnoreCase))
            {
                includedNormRels.Add(normRel);
                continue;
            }

            if (IsLegacyConsole360Path(normRel))
            {
                if (templateFiles.TryGetValue(normRel, out var tpl360Path) &&
                    !FilesMatchForDifferentialExport(normRel, item.SourcePath, tpl360Path))
                {
                    includedNormRels.Add(normRel);
                }

                continue;
            }

            if (!templateFiles.TryGetValue(normRel, out var templateFilePath) ||
                !FilesMatchForDifferentialExport(normRel, item.SourcePath, templateFilePath))
            {
                includedNormRels.Add(normRel);
            }
        }

        // Asegurar manifest si existe scripts/hudanimations_custom.txt
        if (includedNormRels.Contains("scripts/hudanimations_custom.txt") &&
            projectFilesByNormRel.ContainsKey("scripts/hudanimations_manifest.txt"))
        {
            includedNormRels.Add("scripts/hudanimations_manifest.txt");
        }

        // Cierre transitivo de directivas #base en .res incluidos (p. ej. clientscheme_*.res no presentes en DefaultTF2)
        var pendingBaseScan = new Queue<string>(
            includedNormRels.Where(r => r.EndsWith(".res", StringComparison.OrdinalIgnoreCase)));
        while (pendingBaseScan.Count > 0)
        {
            var currentNormRel = pendingBaseScan.Dequeue();
            if (!projectFilesByNormRel.TryGetValue(currentNormRel, out var fileEntry))
            {
                continue;
            }

            foreach (var baseTargetNormRel in ExtractReferencedBasePaths(currentNormRel, fileEntry.SourcePath, projectFilesByNormRel))
            {
                if (!templateFiles.ContainsKey(baseTargetNormRel) &&
                    includedNormRels.Add(baseTargetNormRel) &&
                    baseTargetNormRel.EndsWith(".res", StringComparison.OrdinalIgnoreCase))
                {
                    pendingBaseScan.Enqueue(baseTargetNormRel);
                }
            }
        }

        var includedFiles = exportable
            .Where(item => includedNormRels.Contains(item.RelativePath.Replace('\\', '/')))
            .ToList();

        return new DifferentialExportPlan(
            includedFiles,
            exportable.Count,
            exportable.Count - includedFiles.Count);
    }

    private static IEnumerable<string> ExtractReferencedBasePaths(
        string ownerNormRel,
        string ownerSourcePath,
        IReadOnlyDictionary<string, PlannedExportFile> projectFilesByNormRel)
    {
        IEnumerable<string> lines;
        try
        {
            lines = File.ReadLines(ownerSourcePath).Take(64);
        }
        catch
        {
            yield break;
        }

        var ownerDir = Path.GetDirectoryName(ownerNormRel)?.Replace('\\', '/') ?? string.Empty;
        foreach (var line in lines)
        {
            var trimmed = line.TrimStart();
            if (!trimmed.StartsWith("#base", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var rest = trimmed["#base".Length..].Trim();
            string targetToken;
            if (rest.StartsWith('"'))
            {
                var closeIdx = rest.IndexOf('"', 1);
                if (closeIdx <= 1)
                {
                    continue;
                }

                targetToken = rest[1..closeIdx];
            }
            else
            {
                var endIdx = rest.IndexOfAny([' ', '\t', '/']);
                targetToken = endIdx > 0 ? rest[..endIdx] : rest;
            }

            if (string.IsNullOrWhiteSpace(targetToken))
            {
                continue;
            }

            var cleanToken = targetToken.Replace('\\', '/').Trim();
            var candidates = new[]
            {
                NormalizeRelativeSegments(string.IsNullOrEmpty(ownerDir) ? cleanToken : $"{ownerDir}/{cleanToken}"),
                NormalizeRelativeSegments($"resource/{cleanToken}"),
                NormalizeRelativeSegments($"resource/ui/{cleanToken}"),
                NormalizeRelativeSegments(cleanToken)
            };

            foreach (var candidate in candidates)
            {
                if (!string.IsNullOrEmpty(candidate) && projectFilesByNormRel.ContainsKey(candidate))
                {
                    yield return candidate;
                    break;
                }
            }
        }
    }

    private static string NormalizeRelativeSegments(string relativePath)
    {
        var stack = new List<string>();
        foreach (var part in relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".")
            {
                continue;
            }

            if (part == "..")
            {
                if (stack.Count > 0)
                {
                    stack.RemoveAt(stack.Count - 1);
                }

                continue;
            }

            stack.Add(part);
        }

        return string.Join('/', stack);
    }

    private static bool IsLegacyConsole360Path(string normRel)
    {
        var segments = normRel.Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < segments.Length - 1; i++)
        {
            if (segments[i].EndsWith("_360", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsDifferentialNormalizedTextFile(string normRel) =>
        normRel.EndsWith(".res", StringComparison.OrdinalIgnoreCase) ||
        normRel.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
        normRel.EndsWith(".vdf", StringComparison.OrdinalIgnoreCase) ||
        normRel.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase);

    private static bool FilesMatchForDifferentialExport(string normRel, string firstPath, string secondPath)
    {
        if (FilesHaveIdenticalBytes(firstPath, secondPath))
        {
            return true;
        }

        if (!IsDifferentialNormalizedTextFile(normRel) || !File.Exists(firstPath) || !File.Exists(secondPath))
        {
            return false;
        }

        var normalizedFirst = ReadNormalizedLineEndings(firstPath);
        var normalizedSecond = ReadNormalizedLineEndings(secondPath);
        return string.Equals(normalizedFirst, normalizedSecond, StringComparison.Ordinal);
    }

    private static string ReadNormalizedLineEndings(string filePath)
    {
        using var reader = new StreamReader(filePath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    private static bool FilesHaveIdenticalBytes(string firstPath, string secondPath)
    {
        var firstInfo = new FileInfo(firstPath);
        var secondInfo = new FileInfo(secondPath);
        if (!firstInfo.Exists || !secondInfo.Exists || firstInfo.Length != secondInfo.Length)
        {
            return false;
        }

        const int bufferSize = 16 * 1024;
        var bufferA = new byte[bufferSize];
        var bufferB = new byte[bufferSize];

        using var streamA = new FileStream(firstPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var streamB = new FileStream(secondPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        while (true)
        {
            var readA = streamA.Read(bufferA, 0, bufferSize);
            var readB = streamB.Read(bufferB, 0, bufferSize);
            if (readA != readB)
            {
                return false;
            }

            if (readA == 0)
            {
                return true;
            }

            if (!bufferA.AsSpan(0, readA).SequenceEqual(bufferB.AsSpan(0, readB)))
            {
                return false;
            }
        }
    }

    private static bool ShouldSkipEditorMetadataFile(string projectRoot, string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        return fileName.EndsWith(".tf2studio.json", StringComparison.OrdinalIgnoreCase) ||
               fileName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) ||
               fileName.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) ||
               fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
               IsInsideBackupsDirectory(projectRoot, filePath);
    }

    private static void PruneObsoleteFiles(string destinationRoot, IReadOnlyList<PlannedExportFile> plannedFiles)
    {
        if (!Directory.Exists(destinationRoot))
        {
            return;
        }

        var expectedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in plannedFiles)
        {
            var norm = file.RelativePath.Replace('\\', '/');
            expectedPaths.Add(norm);
            if (norm.StartsWith("materials/vgui/tf2studio/", StringComparison.OrdinalIgnoreCase))
            {
                expectedPaths.Add("materials/vgui/replay/thumbnails/" + norm["materials/vgui/tf2studio/".Length..]);
            }
        }

        foreach (var existingFile in Directory.EnumerateFiles(destinationRoot, "*", SearchOption.AllDirectories))
        {
            var normExisting = Path.GetRelativePath(destinationRoot, existingFile).Replace('\\', '/');
            if (!expectedPaths.Contains(normExisting))
            {
                File.Delete(existingFile);
            }
        }

        foreach (var subDir in Directory.EnumerateDirectories(destinationRoot, "*", SearchOption.AllDirectories)
                     .OrderByDescending(path => path.Length))
        {
            DeleteDirectoryIfEmpty(subDir);
        }
    }

    private static async Task<int> CopyPlannedFilesWithProgressAsync(
        string destinationRoot,
        IReadOnlyList<PlannedExportFile> filesToCopy,
        bool skipEditorMetadataStageLookup,
        IProgress<HudExportProgress>? progress,
        int startPercent,
        int endPercent,
        string baseStage,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(destinationRoot);
        if (filesToCopy.Count == 0)
        {
            progress?.Report(new HudExportProgress(endPercent, baseStage));
            return 0;
        }

        var copied = 0;
        var total = filesToCopy.Count;
        var lastReportedPercent = startPercent;
        string? lastStage = null;

        foreach (var file in filesToCopy)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var destFile = Path.Combine(destinationRoot, file.RelativePath);
            var destDir = Path.GetDirectoryName(destFile);
            if (!string.IsNullOrEmpty(destDir))
            {
                Directory.CreateDirectory(destDir);
            }

            await using var src = new FileStream(file.SourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            await using var dst = new FileStream(destFile, FileMode.Create, FileAccess.Write, FileShare.None);
            await src.CopyToAsync(dst, cancellationToken);
            copied++;

            if (progress is not null)
            {
                var fraction = copied / (double)total;
                var computed = startPercent + (int)Math.Floor(fraction * (endPercent - startPercent));
                computed = Math.Clamp(computed, lastReportedPercent, endPercent);
                var stage = skipEditorMetadataStageLookup ? ResolveCopyStage(file.RelativePath) : baseStage;

                if (computed > lastReportedPercent || !string.Equals(stage, lastStage, StringComparison.Ordinal) || copied == total)
                {
                    lastReportedPercent = computed;
                    lastStage = stage;
                    progress.Report(new HudExportProgress(computed, stage, file.RelativePath.Replace('\\', '/')));
                }
            }
        }

        return copied;
    }

    private static Task<int> CopyDirectoryFilesWithProgressAsync(
        string sourceRoot,
        string destinationRoot,
        bool skipEditorMetadata,
        IProgress<HudExportProgress>? progress,
        int startPercent,
        int endPercent,
        string baseStage,
        CancellationToken cancellationToken)
    {
        var filesToCopy = new List<PlannedExportFile>();
        foreach (var filePath in Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (skipEditorMetadata && ShouldSkipEditorMetadataFile(sourceRoot, filePath))
            {
                continue;
            }

            filesToCopy.Add(new PlannedExportFile(filePath, Path.GetRelativePath(sourceRoot, filePath)));
        }

        return CopyPlannedFilesWithProgressAsync(
            destinationRoot,
            filesToCopy,
            skipEditorMetadata,
            progress,
            startPercent,
            endPercent,
            baseStage,
            cancellationToken);
    }

    private static string ResolveCopyStage(string relativePath)
    {
        var normalized = relativePath.Replace('\\', '/');
        if (normalized.EndsWith(".res", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("info.vdf", StringComparison.OrdinalIgnoreCase))
        {
            return "Copiando archivos .res...";
        }

        if (normalized.StartsWith("materials/", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("resource/fonts/", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("sound/", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("media/", StringComparison.OrdinalIgnoreCase))
        {
            return "Procesando materiales, fuentes y sonidos...";
        }

        if (normalized.StartsWith("cfg/", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("scripts/", StringComparison.OrdinalIgnoreCase))
        {
            return "Aplicando configuración y scripts...";
        }

        return "Copiando archivos del HUD...";
    }

    private static void ReportProgress(
        IProgress<HudExportProgress>? progress,
        ref int lastPercent,
        int percent,
        string stage,
        string? detail)
    {
        var clamped = Math.Clamp(percent, lastPercent, 100);
        lastPercent = clamped;
        progress?.Report(new HudExportProgress(clamped, stage, detail));
    }

    private static bool IsInsideBackupsDirectory(string projectRoot, string filePath)
    {
        var relative = Path.GetRelativePath(projectRoot, filePath);
        return relative.StartsWith("Backups" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
               relative.StartsWith("Backups/", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task WriteTextAtomicallyAsync(
        string destinationPath,
        string content,
        bool createBackup,
        CancellationToken cancellationToken)
    {
        var fullPath = Path.GetFullPath(destinationPath);
        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);

        var tempPath = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllTextAsync(tempPath, content, new UTF8Encoding(false), cancellationToken);
            if (createBackup && File.Exists(fullPath))
            {
                File.Copy(fullPath, $"{fullPath}.bak", overwrite: true);
            }

            File.Move(tempPath, fullPath, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Ignorar error de limpieza temporal.
                }
            }

            throw;
        }
    }

    private static string SanitizeFileName(string name)
    {
        var normalized = name.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        var prevUnderscore = false;

        foreach (var ch in normalized)
        {
            var category = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == System.Globalization.UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if ((ch >= 'a' && ch <= 'z') ||
                (ch >= 'A' && ch <= 'Z') ||
                (ch >= '0' && ch <= '9') ||
                ch == '-' ||
                ch == '_')
            {
                sb.Append(char.ToLowerInvariant(ch));
                prevUnderscore = ch == '_';
            }
            else if (!prevUnderscore)
            {
                sb.Append('_');
                prevUnderscore = true;
            }
        }

        var cleaned = sb.ToString().Trim('_');
        return string.IsNullOrEmpty(cleaned) ? "imagen" : cleaned;
    }

    private static void CleanOrphanedMediaAndAudioFiles(string projectRoot, string installTarget)
    {
        foreach (var relativeAudio in new[]
                 {
                     Tf2AudioAssetService.HitsoundRelativePath,
                     Tf2AudioAssetService.KillsoundRelativePath,
                     Tf2AudioAssetService.ButtonHoverRelativePath,
                     Tf2AudioAssetService.ButtonClickRelativePath,
                     StartupAndMusicService.GameStartupMp3RelativePath,
                     StartupAndMusicService.GameStartupWavRelativePath,
                     StartupAndMusicService.StartupVidsRelativePath
                 })
        {
            var relOs = relativeAudio.Replace('/', Path.DirectorySeparatorChar);
            var projectFile = Path.Combine(projectRoot, relOs);
            var targetFile = Path.Combine(installTarget, relOs);

            if (!File.Exists(projectFile) && File.Exists(targetFile))
            {
                File.Delete(targetFile);
            }
        }

        DeleteOrphanedFilesInDirectory(projectRoot, installTarget, "media", "*.bik");
        DeleteOrphanedFilesInDirectory(projectRoot, installTarget, Path.Combine("sound", "ui"), "gamestartup*.mp3");
        DeleteOrphanedFilesInDirectory(projectRoot, installTarget, Path.Combine("sound", "ui"), "gamestartup*.wav");
        DeleteOrphanedFilesInDirectory(projectRoot, installTarget, Path.Combine("sound", "ui", "holiday"), "gamestartup*.mp3");
        DeleteOrphanedFilesInDirectory(projectRoot, installTarget, Path.Combine("sound", "ui", "holiday"), "gamestartup*.wav");
        DeleteOrphanedFilesInDirectory(projectRoot, installTarget, Path.Combine("materials", "console"), "background*.vtf");
        DeleteOrphanedFilesInDirectory(projectRoot, installTarget, Path.Combine("materials", "console"), "background*.vmt");

        DeleteDirectoryIfEmpty(Path.Combine(installTarget, "sound", "ui", "holiday"));
        DeleteDirectoryIfEmpty(Path.Combine(installTarget, "sound", "ui"));
        DeleteDirectoryIfEmpty(Path.Combine(installTarget, "sound"));
        DeleteDirectoryIfEmpty(Path.Combine(installTarget, "media"));
        DeleteDirectoryIfEmpty(Path.Combine(installTarget, "materials", "console"));
        DeleteDirectoryIfEmpty(Path.Combine(installTarget, "materials"));
    }

    private static void DeleteOrphanedFilesInDirectory(
        string projectRoot,
        string installTarget,
        string relativeDir,
        string searchPattern)
    {
        var targetSubDir = Path.Combine(installTarget, relativeDir);
        if (!Directory.Exists(targetSubDir))
        {
            return;
        }

        var sourceSubDir = Path.Combine(projectRoot, relativeDir);
        foreach (var targetFile in Directory.EnumerateFiles(targetSubDir, searchPattern, SearchOption.TopDirectoryOnly))
        {
            var fileName = Path.GetFileName(targetFile);
            var sourceFile = Path.Combine(sourceSubDir, fileName);
            if (!File.Exists(sourceFile))
            {
                File.Delete(targetFile);
            }
        }
    }

    private static void DeleteDirectoryIfEmpty(string directoryPath)
    {
        if (Directory.Exists(directoryPath) && !Directory.EnumerateFileSystemEntries(directoryPath).Any())
        {
            Directory.Delete(directoryPath);
        }
    }

    private static async Task MigrateLegacyCustomTexturesForSvPureAsync(
        string rootDirectory,
        CancellationToken cancellationToken)
    {
        var legacyDir = Path.Combine(rootDirectory, "materials", "vgui", "tf2studio");
        if (Directory.Exists(legacyDir))
        {
            var replayDir = Path.Combine(rootDirectory, "materials", "vgui", "replay", "thumbnails");
            Directory.CreateDirectory(replayDir);

            foreach (var file in Directory.EnumerateFiles(legacyDir, "*", SearchOption.AllDirectories))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var relative = Path.GetRelativePath(legacyDir, file);
                var dest = Path.Combine(replayDir, relative);
                var destParent = Path.GetDirectoryName(dest);
                if (!string.IsNullOrEmpty(destParent))
                {
                    Directory.CreateDirectory(destParent);
                }

                if (file.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase))
                {
                    var vmt = await File.ReadAllTextAsync(file, cancellationToken);
                    vmt = vmt.Replace("vgui/tf2studio/", "vgui/replay/thumbnails/", StringComparison.OrdinalIgnoreCase)
                             .Replace("vgui\\tf2studio\\", "vgui/replay/thumbnails/", StringComparison.OrdinalIgnoreCase);
                    await File.WriteAllTextAsync(dest, vmt, new UTF8Encoding(false), cancellationToken);
                    File.Delete(file);
                }
                else
                {
                    File.Move(file, dest, overwrite: true);
                }
            }

            try
            {
                Directory.Delete(legacyDir, recursive: true);
            }
            catch
            {
                // Ignorar si no se pudo eliminar la carpeta legacy vacía.
            }
        }

        foreach (var resFile in Directory.EnumerateFiles(rootDirectory, "*.res", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (IsInsideBackupsDirectory(rootDirectory, resFile))
            {
                continue;
            }

            var content = await File.ReadAllTextAsync(resFile, cancellationToken);
            if (!content.Contains("tf2studio/", StringComparison.OrdinalIgnoreCase) &&
                !content.Contains("tf2studio\\", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var updated = content
                .Replace("vgui/tf2studio/", "vgui/replay/thumbnails/", StringComparison.OrdinalIgnoreCase)
                .Replace("vgui\\tf2studio\\", "vgui/replay/thumbnails/", StringComparison.OrdinalIgnoreCase)
                .Replace("\"tf2studio/", "\"replay/thumbnails/", StringComparison.OrdinalIgnoreCase)
                .Replace("\"tf2studio\\", "\"replay/thumbnails/", StringComparison.OrdinalIgnoreCase);

            if (!string.Equals(content, updated, StringComparison.Ordinal))
            {
                await File.WriteAllTextAsync(resFile, updated, new UTF8Encoding(false), cancellationToken);
            }
        }
    }

    private static void TryCopyFromBundledTemplate(string relativePath, string destinationPath)
    {
        var templateRoot = ResolveDefaultTemplateDirectory();
        if (templateRoot is null)
        {
            return;
        }

        var sourceFile = Path.GetFullPath(Path.Combine(templateRoot, relativePath));
        if (!File.Exists(sourceFile))
        {
            return;
        }

        var destDir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(destDir))
        {
            Directory.CreateDirectory(destDir);
        }

        File.Copy(sourceFile, destinationPath, overwrite: false);
    }

    private static string? ResolveDefaultTemplateDirectory()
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

    private sealed record ResolvedScreenCandidate(string FullPath, string RelativePath, bool UsedEquivalent);

    private static ResolvedScreenCandidate? ResolveScreenCandidate(string projectRoot, HudScreenDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(projectRoot) || !Directory.Exists(projectRoot))
        {
            return null;
        }

        var fullRoot = Path.GetFullPath(projectRoot);
        var exactPath = Path.GetFullPath(Path.Combine(fullRoot, definition.RelativePath));
        if (File.Exists(exactPath))
        {
            return new ResolvedScreenCandidate(exactPath, definition.RelativePath, UsedEquivalent: false);
        }

        foreach (var altRel in GetKnownEquivalentRelativePaths(definition.Id))
        {
            var altFull = Path.GetFullPath(Path.Combine(fullRoot, altRel.Replace('/', Path.DirectorySeparatorChar)));
            if (File.Exists(altFull))
            {
                return new ResolvedScreenCandidate(altFull, altRel, UsedEquivalent: true);
            }
        }

        var targetFileName = Path.GetFileName(definition.RelativePath);
        if (string.IsNullOrWhiteSpace(targetFileName))
        {
            return null;
        }

        var matchingFiles = Directory
            .EnumerateFiles(fullRoot, targetFileName, SearchOption.AllDirectories)
            .Where(path => !IsInsideBackupsDirectory(fullRoot, path))
            .Select(path => (Full: path, Rel: Path.GetRelativePath(fullRoot, path).Replace('\\', '/')))
            .OrderBy(entry => GetEquivalentPathPriority(entry.Rel))
            .ThenBy(entry => entry.Rel.Count(c => c == '/'))
            .ThenBy(entry => entry.Rel, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (matchingFiles.Count > 0)
        {
            var best = matchingFiles[0];
            return new ResolvedScreenCandidate(best.Full, best.Rel, UsedEquivalent: true);
        }

        // Respaldo adicional: si algún .res comunitario incluye #base hacia esta pantalla
        var resourceDir = Path.Combine(fullRoot, "resource");
        if (Directory.Exists(resourceDir))
        {
            foreach (var resFile in Directory.EnumerateFiles(resourceDir, "*.res", SearchOption.AllDirectories)
                         .OrderBy(p => p.Length)
                         .ThenBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                if (IsInsideBackupsDirectory(fullRoot, resFile))
                {
                    continue;
                }

                try
                {
                    var headLines = File.ReadLines(resFile).Take(20);
                    foreach (var line in headLines)
                    {
                        if (line.TrimStart().StartsWith("#base", StringComparison.OrdinalIgnoreCase) &&
                            line.Contains(targetFileName, StringComparison.OrdinalIgnoreCase))
                        {
                            var rel = Path.GetRelativePath(fullRoot, resFile).Replace('\\', '/');
                            return new ResolvedScreenCandidate(resFile, rel, UsedEquivalent: true);
                        }
                    }
                }
                catch
                {
                    // Ignorar error de lectura individual.
                }
            }
        }

        return null;
    }

    private static IReadOnlyList<string> GetKnownEquivalentRelativePaths(string screenId) =>
        screenId.ToLowerInvariant() switch
        {
            "loading_dialog" => ["resource/ui/loadingdialog.res", "resource/loadingdialognobanner.res", "resource/ui/loadingdialognobanner.res"],
            "store" => ["resource/ui/econ/store/v1/storepanel.res", "resource/ui/econ/storepanel.res", "resource/ui/storepanel.res"],
            "inventory" => ["resource/ui/backpackpanel.res"],
            "in_game_chat" => ["resource/ui/hudchat.res"],
            "item_effect_meter" =>
            [
                "resource/ui/huditemeffectmeter_pyro.res",
                "resource/ui/huditemeffectmeter_demoman.res",
                "resource/ui/huditemeffectmeter_scout.res",
                "resource/ui/huditemeffectmeter_sniper.res"
            ],
            _ => []
        };

    private static int GetEquivalentPathPriority(string relPath)
    {
        if (relPath.StartsWith("resource/ui/", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (relPath.StartsWith("resource/", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        if (relPath.StartsWith("scripts/", StringComparison.OrdinalIgnoreCase))
        {
            return 2;
        }

        if (relPath.StartsWith("customizations/", StringComparison.OrdinalIgnoreCase))
        {
            return 3;
        }

        return 4;
    }
}

