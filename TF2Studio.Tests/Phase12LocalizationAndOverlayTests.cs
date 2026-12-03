using System.Text;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Localization;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Vdf;
using TF2Studio.Models.Parsing;

namespace TF2Studio.Tests;

public sealed class Phase12LocalizationAndOverlayTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase12LocalizationAndOverlayTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase12Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void Tf2LocalizationService_ReadsUtf16Le_SpanishPrimaryWithEnglishFallback_AndFormatsDisplay()
    {
        var resourceDir = Path.Combine(_tempRoot, "resource");
        Directory.CreateDirectory(resourceDir);

        var englishPath = Path.Combine(resourceDir, "tf_english.txt");
        var spanishPath = Path.Combine(resourceDir, "tf_spanish.txt");

        File.WriteAllText(englishPath, """
            "lang"
            {
                "Language" "English"
                "Tokens"
                {
                    "TF_SelectAClass"   "SELECT A CLASS"
                    "TF_EnglishOnly"    "&Accept\nNext Line"
                    "Store_Checkout"    "Checkout"
                }
            }
            """, Encoding.Unicode);

        File.WriteAllText(spanishPath, """
            "lang"
            {
                "Language" "spanish"
                "Tokens"
                {
                    // Comentario ignorado
                    "TF_SelectAClass"           "ELIGE UNA CLASE" [$WIN32]
                    "[english]TF_SelectAClass"  "SELECT A CLASS"
                    "TF_AcceptBtn"              "&Aceptar"
                    "TF_MultiLine"              "Línea 1\nLínea 2"
                    "TF_Ampersand"              "Salud & Armadura"
                    "TF_DoubleAmp"              "Mann Co. && Tienda"
                }
            }
            """, Encoding.Unicode);

        var service = new Tf2LocalizationService();
        service.LoadFromTf2Directory(_tempRoot);

        Assert.Equal("ELIGE UNA CLASE", service.ResolveText("#TF_SelectAClass"));
        Assert.Equal("Checkout", service.ResolveText("#Store_Checkout"));
        Assert.Equal("Aceptar", service.ResolveText("#TF_AcceptBtn"));
        Assert.Equal("Accept\nNext Line", service.ResolveText("#TF_EnglishOnly"));
        Assert.Equal("Línea 1\nLínea 2", service.ResolveText("#TF_MultiLine"));
        Assert.Equal("Salud & Armadura", service.ResolveText("#TF_Ampersand"));
        Assert.Equal("Mann Co. & Tienda", service.ResolveText("#TF_DoubleAmp"));

        // El diccionario conserva los aceleradores crudos intactos
        Assert.True(service.TryGetRawTokenValue("#TF_AcceptBtn", out var rawValue));
        Assert.Equal("&Aceptar", rawValue);

        // Texto plano o token desconocido no se alteran
        Assert.Equal("Texto Literal", service.ResolveText("Texto Literal"));
        Assert.Equal("#TF_NoExiste", service.ResolveText("#TF_NoExiste"));
    }

    [Fact]
    public void ResSerialization_PreservesOriginalHashToken_UnlessEditedManually()
    {
        var localization = new Tf2LocalizationService();
        var spanishBytes = Encoding.Unicode.GetBytes("""
            "lang"
            {
                "Tokens"
                {
                    "TF_SelectAClass" "ELIGE UNA CLASE"
                }
            }
            """);
        // Agregar BOM UTF-16 LE explícito
        var withBom = Encoding.Unicode.GetPreamble().Concat(spanishBytes).ToArray();
        localization.LoadFromBytes(null, withBom);

        var resPath = Path.Combine(_tempRoot, "classselection.res");
        File.WriteAllText(resPath, """
            "Resource/UI/ClassSelection.res"
            {
                "SelectClassLabel"
                {
                    "ControlName" "CExLabel"
                    "fieldName"   "SelectClassLabel"
                    "xpos"        "10"
                    "ypos"        "15"
                    "wide"        "220"
                    "tall"        "30"
                    "labelText"   "#TF_SelectAClass"
                }
            }
            """, Encoding.UTF8);

        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var serializer = new VdfSerializer();
        var def = new HudScreenDefinition("class_sel", "Class Selection", "Menú", "resource/ui/classselection.res");
        var doc = parser.ParseFile(def, resPath);

        var element = Assert.Single(doc.Elements);
        Assert.Equal("#TF_SelectAClass", element.LabelText);
        Assert.Equal("ELIGE UNA CLASE", localization.ResolveText(element.LabelText));

        // Editar solo tamaño sin modificar LabelText -> conserva #TF_SelectAClass en el .res
        element.WideRaw = "260";
        parser.SyncElementToVdf(doc, element);
        var savedWithoutLabelEdit = serializer.Serialize(doc.VdfDocument);
        Assert.Contains("#TF_SelectAClass", savedWithoutLabelEdit);
        Assert.DoesNotContain("ELIGE UNA CLASE", savedWithoutLabelEdit);

        // Si el usuario edita manualmente LabelText -> sí se guarda el nuevo texto
        element.LabelText = "Mi Título";
        parser.SyncElementToVdf(doc, element);
        var savedWithManualEdit = serializer.Serialize(doc.VdfDocument);
        Assert.Contains("Mi Título", savedWithManualEdit);
        Assert.DoesNotContain("#TF_SelectAClass", savedWithManualEdit);
    }

    [Fact]
    public void RealTf2Localization_ResolvesTokensFromDiskOrVpk_WhenGameInstalled()
    {
        const string tfDir = @"C:\Program Files (x86)\Steam\steamapps\common\Team Fortress 2\tf";
        if (!Directory.Exists(tfDir))
        {
            return;
        }

        var miscVpk = Path.Combine(tfDir, "tf2_misc_dir.vpk");
        var service = new Tf2LocalizationService();
        service.LoadFromTf2Directory(
            tfDir,
            rel => File.Exists(miscVpk) ? VpkDirectoryReader.ReadEntryBytes(miscVpk, rel) : null);

        if (service.TokenCount == 0)
        {
            return;
        }

        var selectClass = service.ResolveText("#TF_SelectAClass");
        var offense = service.ResolveText("#TF_Offense");
        var checkout = service.ResolveText("#Store_Checkout");

        Assert.False(selectClass.StartsWith('#'));
        Assert.False(offense.StartsWith('#'));
        Assert.False(checkout.StartsWith('#'));
    }
}

