using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase25SmartInspectorAndButtonsTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase25SmartInspectorAndButtonsTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase25Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static string ResolveTemplateFile(string relativePath)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Templates", "DefaultTF2", relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new FileNotFoundException($"No se encontró '{relativePath}' en Templates/DefaultTF2.");
    }

    private StudioProject CreateHudProject(string name)
    {
        var dir = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(dir);
        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = name,
            Type = ProjectType.Hud,
            RootDirectory = dir,
            ProjectFilePath = Path.Combine(dir, $"{name}.tf2studio.json")
        };
    }

    private static (HudScreenService Service, HudScreenParser Parser, VdfParser Vdf) CreatePipeline()
    {
        var vdfParser = new VdfParser();
        var parser = new HudScreenParser(vdfParser, new VguiLayoutResolver());
        var service = new HudScreenService(vdfParser, new VdfSerializer(), parser);
        return (service, parser, vdfParser);
    }

    [Fact]
    public void ControlCapabilityClassification_DistinguishesContainersButtonsLabelsImagesAndProgressBars()
    {
        var container = new HudVisualElement
        {
            Id = "Notifications_ShowButtonPanel",
            ControlName = "EditablePanel"
        };
        container.NestedChildren.Add(new HudVisualElement { Id = "SubImage", ControlName = "ImagePanel" });

        var containerCaps = HudControlCapabilityResolver.Resolve(container);
        Assert.Equal(HudControlCategory.CompositeContainer, containerCaps.Category);
        Assert.False(containerCaps.SupportsText);
        Assert.False(containerCaps.SupportsFont);
        Assert.False(containerCaps.SupportsImage);
        Assert.True(containerCaps.SupportsBackgroundColor);
        Assert.True(containerCaps.HasChildElements);

        var rankPanelCaps = HudControlCapabilityResolver.Resolve(new HudVisualElement
        {
            Id = "RankPanel",
            ControlName = "CPvPRankPanel"
        });
        Assert.Equal(HudControlCategory.CompositeContainer, rankPanelCaps.Category);
        Assert.False(rankPanelCaps.SupportsText);
        Assert.False(rankPanelCaps.SupportsFont);

        var textButtonCaps = HudControlCapabilityResolver.Resolve(new HudVisualElement
        {
            Id = "AcceptButton",
            ControlName = "CExButton",
            LabelText = "Aceptar"
        });
        Assert.Equal(HudControlCategory.TextButton, textButtonCaps.Category);
        Assert.True(textButtonCaps.SupportsText);
        Assert.True(textButtonCaps.SupportsFont);
        Assert.True(textButtonCaps.SupportsButtonStates);
        Assert.True(textButtonCaps.SupportsBorder);
        Assert.False(textButtonCaps.SupportsImage);

        var iconOnlyBtn = new HudVisualElement
        {
            Id = "SettingsButton",
            ControlName = "CExImageButton",
            LabelText = ""
        };
        iconOnlyBtn.NestedChildren.Add(new HudVisualElement { Id = "SubImage", ControlName = "ImagePanel" });
        var iconBtnCaps = HudControlCapabilityResolver.Resolve(iconOnlyBtn);
        Assert.Equal(HudControlCategory.ImageButton, iconBtnCaps.Category);
        Assert.True(iconBtnCaps.SupportsButtonStates);
        Assert.True(iconBtnCaps.SupportsButtonImageColors);
        Assert.True(iconBtnCaps.SupportsSubImage);
        Assert.False(iconBtnCaps.SupportsText);
        Assert.False(iconBtnCaps.SupportsFont);

        var textIconBtnCaps = HudControlCapabilityResolver.Resolve(new HudVisualElement
        {
            Id = "FindAGameButton",
            ControlName = "CExImageButton",
            LabelText = "#MMenu_Play"
        });
        Assert.Equal(HudControlCategory.ImageButton, textIconBtnCaps.Category);
        Assert.True(textIconBtnCaps.SupportsText);
        Assert.True(textIconBtnCaps.SupportsFont);

        var labelCaps = HudControlCapabilityResolver.Resolve(new HudVisualElement
        {
            Id = "Notifications_CountLabel",
            ControlName = "CExLabel",
            LabelText = "%noticount%"
        });
        Assert.Equal(HudControlCategory.Label, labelCaps.Category);
        Assert.True(labelCaps.SupportsText);
        Assert.True(labelCaps.SupportsFont);
        Assert.True(labelCaps.SupportsForegroundColor);
        Assert.False(labelCaps.SupportsButtonStates);
        Assert.False(labelCaps.SupportsImage);

        var imageCaps = HudControlCapabilityResolver.Resolve(new HudVisualElement
        {
            Id = "TFLogoImage",
            ControlName = "ImagePanel",
            Image = "../logo/new_tf2_logo"
        });
        Assert.Equal(HudControlCategory.Image, imageCaps.Category);
        Assert.True(imageCaps.SupportsImage);
        Assert.False(imageCaps.SupportsText);
        Assert.False(imageCaps.SupportsFont);
        Assert.False(imageCaps.SupportsButtonStates);

        var barCaps = HudControlCapabilityResolver.Resolve(new HudVisualElement
        {
            Id = "ProgressBar",
            ControlName = "ContinuousProgressBar"
        });
        Assert.Equal(HudControlCategory.ProgressBar, barCaps.Category);
        Assert.True(barCaps.SupportsForegroundColor);
        Assert.True(barCaps.SupportsBackgroundColor);
        Assert.False(barCaps.SupportsText);
        Assert.False(barCaps.SupportsFont);
    }

    [Fact]
    public async Task ButtonStateOverrides_ReadResolveClientSchemeAndWriteLosslessToVdf()
    {
        var project = CreateHudProject("ButtonStatesHud");
        var resourceDir = Path.Combine(project.RootDirectory, "resource");
        var uiDir = Path.Combine(resourceDir, "ui");
        Directory.CreateDirectory(uiDir);

        File.Copy(ResolveTemplateFile("resource/clientscheme.res"), Path.Combine(resourceDir, "clientscheme.res"), overwrite: true);

        var resPath = Path.Combine(uiDir, "mainmenuoverride.res");
        await File.WriteAllTextAsync(resPath, """
            // Comentario inicial conservado
            "Resource/UI/MainMenuOverride.res"
            {
                "PlayNowButton"
                {
                    "ControlName"               "CExImageButton"
                    "fieldName"                 "PlayNowButton"
                    "xpos"                      "c-100"
                    "ypos"                      "120"
                    "wide"                      "180"
                    "tall"                      "32"
                    "visible"                   "1"
                    "enabled"                   "1"
                    "labelText"                 "Jugar"
                    "font"                      "HudFontSmallBold"
                    "Command"                   "OpenServerBrowser"
                    "paintbackground"           "0"
                    "PaintBackgroundType"       "2"
                    "border_default"            "MainMenuButtonDefault"
                    "border_armed"              "MainMenuButtonArmed"
                    "defaultBgColor_override"   "46 43 42 255"
                    "armedBgColor_override"     "Orange"
                    "depressedBgColor_override" "TFDarkBrown"
                    "defaultFgColor_override"   "TanLight"
                    "armedFgColor_override"     "255 255 255 255"
                    "depressedFgColor_override" "235 226 202 255"
                    "image_drawcolor"           "TanLight"
                    "image_armedcolor"          "255 255 255 255"
                    "custom_flag"               "keep_me"

                    "SubImage"
                    {
                        "ControlName"   "ImagePanel"
                        "fieldName"     "SubImage"
                        "xpos"          "6"
                        "ypos"          "6"
                        "wide"          "14"
                        "tall"          "14"
                        "visible"       "1"
                        "image"         "glyph_play"
                        "scaleImage"    "1"
                    }
                }
            }
            """);

        var (hudService, _, vdfParser) = CreatePipeline();
        var schemeService = new ClientSchemeService();
        var schemeDoc = (await hudService.LoadClientSchemeAsync(project)).Value!;

        Assert.NotNull(schemeService.ResolveColor(schemeDoc, "TanLight"));
        Assert.NotNull(schemeService.ResolveColor(schemeDoc, "Orange"));
        var blank = schemeService.ResolveColor(schemeDoc, "Blank");
        Assert.NotNull(blank);
        Assert.Equal(0, blank!.Value.A);

        var def = HudScreenCatalog.FindById("main_menu")!;
        var screen = (await hudService.LoadScreenAsync(project, def)).Value!;
        var btn = Assert.Single(screen.Elements);

        Assert.Equal("46 43 42 255", btn.DefaultBgColorRaw);
        Assert.Equal("Orange", btn.ArmedBgColorRaw);
        Assert.Equal("TFDarkBrown", btn.DepressedBgColorRaw);
        Assert.Equal("TanLight", btn.DefaultFgColorRaw);
        Assert.Equal("255 255 255 255", btn.ArmedFgColorRaw);
        Assert.Equal("235 226 202 255", btn.DepressedFgColorRaw);
        Assert.Equal("TanLight", btn.ImageDrawColorRaw);
        Assert.Equal("255 255 255 255", btn.ImageArmedColorRaw);
        Assert.Equal("MainMenuButtonDefault", btn.BorderDefaultName);
        Assert.Equal("MainMenuButtonArmed", btn.BorderArmedName);
        Assert.Equal("2", btn.PaintBackgroundTypeRaw);
        Assert.Single(btn.NestedChildren);

        // Editar propiedades por estado
        btn.DefaultBgColorRaw = "24 24 27 255";
        btn.ArmedBgColorRaw = "250 250 250 255";
        btn.DepressedBgColorRaw = "9 9 11 255";
        btn.ArmedFgColorRaw = "9 9 11 255";
        btn.ImageArmedColorRaw = "9 9 11 255";
        btn.BorderArmedName = "NoBorder";
        btn.BorderModifiedByUser = true;
        btn.PaintBackgroundTypeRaw = "0";
        btn.ButtonStatesModifiedByUser = true;

        var saveResult = await hudService.SaveScreenAsync(screen);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var savedText = await File.ReadAllTextAsync(resPath);
        Assert.Contains("// Comentario inicial conservado", savedText);
        Assert.Contains("\"custom_flag\"", savedText);
        Assert.Contains("\"keep_me\"", savedText);

        var reparsed = vdfParser.Parse(savedText);
        var savedBtn = reparsed.FirstRootBlock!.FindBlock("PlayNowButton")!;
        Assert.Equal("1", savedBtn.GetPropertyValue("paintbackground"));
        Assert.Equal("0", savedBtn.GetPropertyValue("PaintBackgroundType"));
        Assert.Equal("24 24 27 255", savedBtn.GetPropertyValue("defaultBgColor_override"));
        Assert.Equal("250 250 250 255", savedBtn.GetPropertyValue("armedBgColor_override"));
        Assert.Equal("9 9 11 255", savedBtn.GetPropertyValue("depressedBgColor_override"));
        Assert.Equal("9 9 11 255", savedBtn.GetPropertyValue("armedFgColor_override"));
        Assert.Equal("9 9 11 255", savedBtn.GetPropertyValue("image_armedcolor"));
        Assert.Equal("MainMenuButtonDefault", savedBtn.GetPropertyValue("border_default"));
        Assert.Equal("NoBorder", savedBtn.GetPropertyValue("border_armed"));
        Assert.Single(savedBtn.Blocks, b => b.Key.Equals("SubImage", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CompoundPanelNestedChildren_EditAndSaveInsideParentWithoutDuplication()
    {
        var project = CreateHudProject("CompoundChildrenHud");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        File.Copy(ResolveTemplateFile("resource/ui/mainmenuoverride.res"), Path.Combine(uiDir, "mainmenuoverride.res"), overwrite: true);

        var (hudService, _, vdfParser) = CreatePipeline();
        var def = HudScreenCatalog.FindById("main_menu")!;
        var screen = (await hudService.LoadScreenAsync(project, def)).Value!;

        var notifPanel = screen.Elements.Single(e => e.Id.Equals("Notifications_ShowButtonPanel", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(3, notifPanel.NestedChildren.Count);

        var countLabel = notifPanel.NestedChildren.Single(c => c.Id.Equals("Notifications_CountLabel", StringComparison.OrdinalIgnoreCase));
        var subBtn = notifPanel.NestedChildren.Single(c => c.Id.Equals("Notifications_ShowButtonPanel_SB", StringComparison.OrdinalIgnoreCase));
        var btnSubImage = Assert.Single(subBtn.NestedChildren, c => c.Id.Equals("SubImage", StringComparison.OrdinalIgnoreCase));

        Assert.Same(notifPanel, subBtn.ParentContainerElement);
        Assert.Same(subBtn, btnSubImage.ParentContainerElement);

        // Editar hijo y nieto directamente
        countLabel.FgColorRaw = "18 18 21 255";
        countLabel.SpecialTextOrFontModifiedByUser = true;
        countLabel.BoundsModifiedByUser = true;
        subBtn.ArmedBgColorRaw = "250 250 250 255";
        subBtn.ButtonStatesModifiedByUser = true;
        btnSubImage.Image = "glyph_store";
        btnSubImage.ImageModifiedByUser = true;

        var saveResult = await hudService.SaveScreenAsync(screen);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var savedVdf = vdfParser.Parse(await File.ReadAllTextAsync(screen.FilePath));
        var root = savedVdf.FirstRootBlock!;
        Assert.Null(root.FindBlock("Notifications_ShowButtonPanel_SB"));
        Assert.Null(root.FindBlock("Notifications_CountLabel"));

        var savedNotif = root.FindBlock("Notifications_ShowButtonPanel")!;
        Assert.Equal("18 18 21 255", savedNotif.FindBlock("Notifications_CountLabel")!.GetPropertyValue("fgcolor_override"));
        var savedSb = savedNotif.FindBlock("Notifications_ShowButtonPanel_SB")!;
        Assert.Equal("250 250 250 255", savedSb.GetPropertyValue("armedBgColor_override"));
        Assert.Equal("glyph_store", savedSb.FindBlock("SubImage")!.GetPropertyValue("image"));
    }

    [Fact]
    public async Task MaterializeChildSubBlock_AddsSubImageWithoutDuplicationAndPersistsOnSave()
    {
        var project = CreateHudProject("MaterializeSubImageHud");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        var resPath = Path.Combine(uiDir, "mainmenuoverride.res");
        await File.WriteAllTextAsync(resPath, """
            "Resource/UI/MainMenuOverride.res"
            {
                "CustomIconButton"
                {
                    "ControlName"   "CExImageButton"
                    "fieldName"     "CustomIconButton"
                    "xpos"          "40"
                    "ypos"          "40"
                    "wide"          "32"
                    "tall"          "32"
                    "visible"       "1"
                    "enabled"       "1"
                    "labelText"     ""
                }
            }
            """);

        var (hudService, _, vdfParser) = CreatePipeline();
        var def = HudScreenCatalog.FindById("main_menu")!;
        var screen = (await hudService.LoadScreenAsync(project, def)).Value!;
        var btn = Assert.Single(screen.Elements);
        Assert.True(btn.CanMaterializeSubImage);

        var materialized = hudService.MaterializeChildSubBlock(screen, btn, "SubImage", "ImagePanel");
        Assert.NotNull(materialized);
        Assert.False(btn.CanMaterializeSubImage);

        materialized!.Image = "glyph_options";
        materialized.ImageDrawColorRaw = "255 255 255 255";
        materialized.ImageModifiedByUser = true;

        // Invocar de nuevo no debe duplicar SubImage
        var again = hudService.MaterializeChildSubBlock(screen, btn, "SubImage", "ImagePanel");
        Assert.NotNull(again);
        Assert.Single(btn.SourceBlock!.Blocks, b => b.Key.Equals("SubImage", StringComparison.OrdinalIgnoreCase));

        var saveResult = await hudService.SaveScreenAsync(screen);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var savedVdf = vdfParser.Parse(await File.ReadAllTextAsync(resPath));
        var savedBtn = savedVdf.FirstRootBlock!.FindBlock("CustomIconButton")!;
        var subImageBlocks = savedBtn.Blocks.Where(b => b.Key.Equals("SubImage", StringComparison.OrdinalIgnoreCase)).ToList();
        var savedSub = Assert.Single(subImageBlocks);
        Assert.Equal("glyph_options", savedSub.GetPropertyValue("image"));
        Assert.Equal("255 255 255 255", savedSub.GetPropertyValue("drawColor"));
    }

    [Fact]
    public async Task VdfColorNormalization_AppendsAlpha255_ToThreeComponentAndHexColors_WhilePreservingSchemeNames()
    {
        var project = CreateHudProject("ColorRgbaNormalizationHud");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        var resPath = Path.Combine(uiDir, "mainmenuoverride.res");
        await File.WriteAllTextAsync(resPath, """
            "Resource/UI/MainMenuOverride.res"
            {
                "ActionBtn"
                {
                    "ControlName"    "CExImageButton"
                    "fieldName"      "ActionBtn"
                    "xpos"           "20"
                    "ypos"           "20"
                    "wide"           "160"
                    "tall"           "30"
                    "visible"        "1"
                    "enabled"        "1"
                    "image_drawcolor" "255 255 255 255"
                }
                "TitleLabel"
                {
                    "ControlName"    "CExLabel"
                    "fieldName"      "TitleLabel"
                    "xpos"           "20"
                    "ypos"           "60"
                    "wide"           "160"
                    "tall"           "24"
                    "visible"        "1"
                    "enabled"        "1"
                    "fgcolor_override" "255 255 255 255"
                }
                "IconImage"
                {
                    "ControlName"    "ImagePanel"
                    "fieldName"      "IconImage"
                    "xpos"           "20"
                    "ypos"           "96"
                    "wide"           "24"
                    "tall"           "24"
                    "visible"        "1"
                    "enabled"        "1"
                    "image"          "glyph_options"
                    "drawColor"      "255 255 255 255"
                }
            }
            """);

        var (hudService, _, vdfParser) = CreatePipeline();
        var def = HudScreenCatalog.FindById("main_menu")!;
        var screen = (await hudService.LoadScreenAsync(project, def)).Value!;

        var btn = screen.Elements.Single(e => e.Id == "ActionBtn");
        btn.DefaultBgColorRaw = "24 24 27";
        btn.ArmedBgColorRaw = "#FAFAFA";
        btn.DepressedBgColorRaw = "TanLight";
        btn.DefaultFgColorRaw = "235 226 202";
        btn.ImageDrawColorRaw = "255 128 0";
        btn.ButtonStatesModifiedByUser = true;

        var label = screen.Elements.Single(e => e.Id == "TitleLabel");
        label.BgColorRaw = "15 23 42";
        label.FgColorRaw = "248 250 252";
        label.BgColorModifiedByUser = true;
        label.SpecialTextOrFontModifiedByUser = true;

        var img = screen.Elements.Single(e => e.Id == "IconImage");
        img.ImageDrawColorRaw = "220 38 38";
        img.ImageModifiedByUser = true;

        var saveResult = await hudService.SaveScreenAsync(screen);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var savedRoot = vdfParser.Parse(await File.ReadAllTextAsync(resPath)).FirstRootBlock!;
        var savedBtn = savedRoot.FindBlock("ActionBtn")!;
        Assert.Equal("24 24 27 255", savedBtn.GetPropertyValue("defaultBgColor_override"));
        Assert.Equal("24 24 27 255", savedBtn.GetPropertyValue("bgcolor_override"));
        Assert.Equal("250 250 250 255", savedBtn.GetPropertyValue("armedBgColor_override"));
        Assert.Equal("TanLight", savedBtn.GetPropertyValue("depressedBgColor_override"));
        Assert.Equal("235 226 202 255", savedBtn.GetPropertyValue("defaultFgColor_override"));
        Assert.Equal("255 128 0 255", savedBtn.GetPropertyValue("image_drawcolor"));

        var savedLabel = savedRoot.FindBlock("TitleLabel")!;
        Assert.Equal("15 23 42 255", savedLabel.GetPropertyValue("bgcolor_override"));
        Assert.Equal("248 250 252 255", savedLabel.GetPropertyValue("fgcolor_override"));
        Assert.Equal("1", savedLabel.GetPropertyValue("paintbackground"));

        var savedImg = savedRoot.FindBlock("IconImage")!;
        Assert.Equal("220 38 38 255", savedImg.GetPropertyValue("drawColor"));
    }

    [Fact]
    public async Task NotificationsShowButton_WithCustomBgAndStockBorders_EnablesBackgroundAndClearsCoveringBorder()
    {
        var project = CreateHudProject("NotificationsButtonBgHud");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        var resPath = Path.Combine(uiDir, "mainmenuoverride.res");
        await File.WriteAllTextAsync(resPath, """
            "Resource/UI/MainMenuOverride.res"
            {
                "MainMenuOverride"
                {
                    "ControlName"    "EditablePanel"
                    "fieldName"      "MainMenuOverride"
                    "xpos"           "0"
                    "ypos"           "0"
                    "wide"           "f0"
                    "tall"           "480"
                    "visible"        "1"
                    "Notifications_ShowButtonPanel"
                    {
                        "ControlName"    "EditablePanel"
                        "fieldName"      "Notifications_ShowButtonPanel"
                        "xpos"           "c148"
                        "ypos"           "28"
                        "wide"           "32"
                        "tall"           "32"
                        "visible"        "1"
                        "enabled"        "1"
                        "Notifications_ShowButtonPanel_SB"
                        {
                            "ControlName"    "CExImageButton"
                            "fieldName"      "Notifications_ShowButtonPanel_SB"
                            "xpos"           "0"
                            "ypos"           "0"
                            "wide"           "32"
                            "tall"           "32"
                            "visible"        "1"
                            "enabled"        "1"
                            "paintbackground" "0"
                            "border_default" "MainMenuButtonDefault"
                            "border_armed"   "MainMenuButtonArmed"
                            "image_drawcolor" "235 226 202 255"
                        }
                    }
                }
            }
            """);

        var (hudService, _, vdfParser) = CreatePipeline();
        var def = HudScreenCatalog.FindById("main_menu")!;
        var screen = (await hudService.LoadScreenAsync(project, def)).Value!;
        var panel = Assert.Single(screen.Elements);
        var sb = Assert.Single(panel.NestedChildren);

        // Usuario cambia solo defaultBgColor_override con 3 números y sin tocar borde explícito
        sb.DefaultBgColorRaw = "180 40 40";
        sb.ArmedBgColorRaw = "210 60 60";
        sb.ButtonStatesModifiedByUser = true;

        Assert.True((await hudService.SaveScreenAsync(screen)).IsSuccess);

        var savedRoot = vdfParser.Parse(await File.ReadAllTextAsync(resPath)).FirstRootBlock!.FindBlock("MainMenuOverride")!;
        var savedPanel = savedRoot.FindBlock("Notifications_ShowButtonPanel")!;
        var savedSb = savedPanel.FindBlock("Notifications_ShowButtonPanel_SB")!;

        Assert.Equal("1", savedSb.GetPropertyValue("paintbackground"));
        Assert.Equal("0", savedSb.GetPropertyValue("PaintBackgroundType"));
        Assert.Equal("180 40 40 255", savedSb.GetPropertyValue("defaultBgColor_override"));
        Assert.Equal("210 60 60 255", savedSb.GetPropertyValue("armedBgColor_override"));
        Assert.Equal("NoBorder", savedSb.GetPropertyValue("border_default"));
        Assert.Equal("NoBorder", savedSb.GetPropertyValue("border_armed"));
        Assert.Equal("0", savedSb.GetPropertyValue("paintborder"));
        Assert.Null(savedSb.GetPropertyValue("alpha"));
    }

    [Fact]
    public async Task EmptySubImage_IsNotWrittenOnSave_AndSubButtonGetsRequiredAttributes_AndRestoredButtonNeverKeepsAlpha0()
    {
        var project = CreateHudProject("ChildCompletenessAndAlphaHud");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        var resPath = Path.Combine(uiDir, "mainmenuoverride.res");
        await File.WriteAllTextAsync(resPath, """
            "Resource/UI/MainMenuOverride.res"
            {
                "HostButton"
                {
                    "ControlName"    "EditablePanel"
                    "fieldName"      "HostButton"
                    "xpos"           "40"
                    "ypos"           "80"
                    "wide"           "140"
                    "tall"           "28"
                    "visible"        "0"
                    "enabled"        "0"
                    "alpha"          "0"
                    "tf2studio_hidden" "1"
                }
            }
            """);

        var (hudService, _, vdfParser) = CreatePipeline();
        var def = HudScreenCatalog.FindById("main_menu")!;
        var screen = (await hudService.LoadScreenAsync(project, def)).Value!;
        var host = Assert.Single(screen.Elements);

        // Restaurar visibilidad desde oculto sin restore_bounds no debe dejar alpha "0"
        host.Visible = true;
        host.IsHiddenByUser = false;
        host.VisibleModifiedByUser = true;

        // Materializar SubImage sin ruta de imagen no debe persistir un SubImage vacío
        var emptySubImage = hudService.MaterializeChildSubBlock(screen, host, "SubImage", "ImagePanel");
        Assert.NotNull(emptySubImage);

        // Materializar SubButton debe incluir wide, tall, visible, enabled, paintbackground y paintborder
        var subButton = hudService.MaterializeChildSubBlock(screen, host, "SubButton", "CExImageButton");
        Assert.NotNull(subButton);
        subButton!.DefaultBgColorRaw = "39 39 42";
        subButton.ButtonStatesModifiedByUser = true;

        Assert.True((await hudService.SaveScreenAsync(screen)).IsSuccess);

        var savedHost = vdfParser.Parse(await File.ReadAllTextAsync(resPath)).FirstRootBlock!.FindBlock("HostButton")!;
        Assert.Equal("1", savedHost.GetPropertyValue("visible"));
        Assert.Equal("255", savedHost.GetPropertyValue("alpha"));
        Assert.Null(savedHost.FindBlock("SubImage"));

        var savedSubButton = savedHost.FindBlock("SubButton")!;
        Assert.Equal("140", savedSubButton.GetPropertyValue("wide"));
        Assert.Equal("28", savedSubButton.GetPropertyValue("tall"));
        Assert.Equal("1", savedSubButton.GetPropertyValue("visible"));
        Assert.Equal("1", savedSubButton.GetPropertyValue("enabled"));
        Assert.Equal("1", savedSubButton.GetPropertyValue("paintbackground"));
        Assert.NotNull(savedSubButton.GetPropertyValue("paintborder"));
        Assert.Equal("39 39 42 255", savedSubButton.GetPropertyValue("defaultBgColor_override"));
    }

    [Fact]
    public async Task HudOverlayGeometry_StatSummaryNestedClassBarLabel9A_ResolvesAccumulatedBoundsAndParentOutline()
    {
        var project = CreateHudProject("StatSummaryOverlayHud");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        File.Copy(ResolveTemplateFile("resource/ui/statsummary.res"), Path.Combine(uiDir, "statsummary.res"), overwrite: true);

        var (hudService, _, _) = CreatePipeline();
        var def = HudScreenCatalog.FindById("loading_stats")!;
        var screen = (await hudService.LoadScreenAsync(project, def)).Value!;

        var statData = screen.Elements.Single(e => e.Id.Equals("StatData", StringComparison.OrdinalIgnoreCase));
        var classBarLabel9A = statData.NestedChildren.Single(c => c.Id.Equals("ClassBarLabel9A", StringComparison.OrdinalIgnoreCase));

        var state = HudOverlayGeometry.BuildSelectionState(classBarLabel9A, canvasWidth: 854, canvasHeight: 480);

        Assert.True(state.HasSelection);
        Assert.Equal(classBarLabel9A.FriendlyName, state.Label);
        Assert.NotEqual("ClassBarLabel9A", state.Label);
        // c-282 en canvas 854 = 427 - 282 = 145, ypos = 372, wide = 100, tall = 20
        Assert.Equal(145.0, state.SelectionBounds.X);
        Assert.Equal(372.0, state.SelectionBounds.Y);
        Assert.Equal(100.0, state.SelectionBounds.Width);
        Assert.Equal(20.0, state.SelectionBounds.Height);
        Assert.True(state.LabelY < state.SelectionBounds.Y);

        // Debe mostrar contorno del contenedor padre (StatData)
        Assert.True(state.HasParentOutline);
        Assert.Equal(statData.CanvasX, state.ParentBounds.X);
        Assert.Equal(statData.CanvasY, state.ParentBounds.Y);
        Assert.Equal(statData.CanvasWidth, state.ParentBounds.Width);
        Assert.Equal(statData.CanvasHeight, state.ParentBounds.Height);
    }

    [Fact]
    public void HudOverlayGeometry_MultiLevelLiveMove_EdgeLabelFlip_AndHoverSuppression_WorkCorrectly()
    {
        var root = new HudVisualElement
        {
            Id = "RootPanel",
            FriendlyName = "RootPanel",
            CanvasX = 100,
            CanvasY = 50,
            CanvasWidth = 300,
            CanvasHeight = 200
        };
        var mid = new HudVisualElement
        {
            Id = "MidPanel",
            FriendlyName = "MidPanel",
            IsNestedChild = true,
            ParentContainerElement = root,
            ParentOffsetX = 100,
            ParentOffsetY = 50,
            CanvasX = 110,
            CanvasY = 70,
            CanvasWidth = 150,
            CanvasHeight = 80
        };
        var leaf = new HudVisualElement
        {
            Id = "LeafLabel",
            FriendlyName = "LeafLabel",
            IsNestedChild = true,
            ParentContainerElement = mid,
            ParentOffsetX = 110,
            ParentOffsetY = 70,
            CanvasX = 115,
            CanvasY = 74,
            CanvasWidth = 80,
            CanvasHeight = 16
        };

        // Simular arrastre en vivo del padre raíz (+40, -66 -> borde superior pegado al techo)
        var liveRects = new Dictionary<HudVisualElement, HudOverlayRect>(ReferenceEqualityComparer.Instance)
        {
            [root] = new HudOverlayRect(140, -16, 300, 200)
        };

        var state = HudOverlayGeometry.BuildSelectionState(
            leaf,
            canvasWidth: 854,
            canvasHeight: 480,
            el => liveRects.TryGetValue(el, out var r) ? r : null);

        // root (140, -16) + mid local (10, 20) + leaf local (5, 4) => (155, 8)
        Assert.Equal(155.0, state.SelectionBounds.X);
        Assert.Equal(8.0, state.SelectionBounds.Y);
        // Como Y=8 está cerca del borde superior, la etiqueta flotante debe pasar debajo del cuadro
        Assert.True(state.LabelY >= state.SelectionBounds.Y + state.SelectionBounds.Height);
        // Contorno del padre inmediato (mid) también desplazado en vivo: (150, 4)
        Assert.True(state.HasParentOutline);
        Assert.Equal(150.0, state.ParentBounds.X);
        Assert.Equal(4.0, state.ParentBounds.Y);

        // Hover sobre el mismo elemento seleccionado no debe duplicar recuadro
        var sameHover = HudOverlayGeometry.BuildHoverState(leaf, leaf, 854, 480);
        Assert.False(sameHover.HasHover);

        // Hover sobre mid sí muestra recuadro punteado y su nombre
        var otherHover = HudOverlayGeometry.BuildHoverState(
            mid,
            leaf,
            854,
            480,
            el => liveRects.TryGetValue(el, out var r) ? r : null);
        Assert.True(otherHover.HasHover);
        Assert.Equal("MidPanel", otherHover.Label);
        Assert.Equal(150.0, otherHover.HoverBounds.X);
        Assert.Equal(4.0, otherHover.HoverBounds.Y);
    }
}

