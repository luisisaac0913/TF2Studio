using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase44InspectorInputAndFontSizingTests
{
    private const string SampleScheme = """
        "Scheme"
        {
        	"Colors"
        	{
        		"TanLight"	"235 226 202 255"
        	}
        	"Fonts"
        	{
        		"HudFontMediumBold"
        		{
        			"1"
        			{
        				"name"		"Verdana"
        				"tall"		"24"
        				"weight"	"700"
        				"additive"	"0"
        				"antialias"	"1"
        				"dropshadow" "1"
        			}
        		}
        		"Default"
        		{
        			"1"
        			{
        				"name"		"Verdana"
        				"tall"		"16"
        				"weight"	"500"
        				"additive"	"0"
        				"antialias"	"1"
        			}
        		}
        	}
        }
        """;

    [Fact]
    public void PerElementFontSizeVariant_CreatesDedicatedEntries_WithoutMutatingSharedBase_AndPreservesGlobalFamily()
    {
        var parser = new VdfParser();
        var schemeDoc = parser.Parse(SampleScheme);
        var schemeService = new ClientSchemeService();

        var elem1Font = "HudFontMediumBold";
        var elem2Font = "HudFontMediumBold";
        var elem3Font = "HudFontMediumBold";

        var selector1 = new CustomFontSelectorState(
            FontPickerTargetMode.SchemeStyleKey,
            schemeService,
            () => schemeDoc,
            () => elem1Font,
            next => elem1Font = next);
        var selector2 = new CustomFontSelectorState(
            FontPickerTargetMode.SchemeStyleKey,
            schemeService,
            () => schemeDoc,
            () => elem2Font,
            next => elem2Font = next);
        var selector3 = new CustomFontSelectorState(
            FontPickerTargetMode.SchemeStyleKey,
            schemeService,
            () => schemeDoc,
            () => elem3Font,
            next => elem3Font = next);

        selector1.SyncFromUnderlying(elem1Font, schemeDoc);
        selector2.SyncFromUnderlying(elem2Font, schemeDoc);
        selector3.SyncFromUnderlying(elem3Font, schemeDoc);

        // Elemento 2 cambia a tamaño 12; Elemento 3 cambia a tamaño 8
        selector2.CustomFontSizeText = "12";
        selector3.CustomFontSizeText = "8";

        Assert.Equal("HudFontMediumBold", elem1Font);
        Assert.Equal("HudFontMediumBold_12", elem2Font);
        Assert.Equal("HudFontMediumBold_8", elem3Font);

        Assert.Equal(24, schemeService.ResolveFontTall(schemeDoc, elem1Font));
        Assert.Equal(12, schemeService.ResolveFontTall(schemeDoc, elem2Font));
        Assert.Equal(8, schemeService.ResolveFontTall(schemeDoc, elem3Font));

        // La variante conserva antialias y dropshadow de la fuente base
        var variant12Block = schemeDoc.FirstRootBlock!.FindBlock("Fonts")!.FindBlock("HudFontMediumBold_12")!.FindBlock("1")!;
        Assert.Equal("1", variant12Block.GetPropertyValue("antialias"));
        Assert.Equal("1", variant12Block.GetPropertyValue("dropshadow"));

        // Aplicar fuente global ("Arial") cambia la familia manteniendo los tamaños 24, 12 y 8 intactos
        schemeService.ApplyGlobalSettings(schemeDoc, globalFontColorRgba: null, globalFontFamily: "Arial");

        Assert.Equal("Arial", schemeService.ResolveFontMetadata(schemeDoc, elem1Font).FamilyName);
        Assert.Equal("Arial", schemeService.ResolveFontMetadata(schemeDoc, elem2Font).FamilyName);
        Assert.Equal("Arial", schemeService.ResolveFontMetadata(schemeDoc, elem3Font).FamilyName);

        Assert.Equal(24, schemeService.ResolveFontTall(schemeDoc, elem1Font));
        Assert.Equal(12, schemeService.ResolveFontTall(schemeDoc, elem2Font));
        Assert.Equal(8, schemeService.ResolveFontTall(schemeDoc, elem3Font));
    }

    [Fact]
    public void CustomFontSizeText_AllowsTypingTwoOrMoreDigits_AndClampsMinimumSixOnlyOnCommit()
    {
        var parser = new VdfParser();
        var schemeDoc = parser.Parse(SampleScheme);
        var schemeService = new ClientSchemeService();
        var elemFont = "HudFontMediumBold";

        var selector = new CustomFontSelectorState(
            FontPickerTargetMode.SchemeStyleKey,
            schemeService,
            () => schemeDoc,
            () => elemFont,
            next => elemFont = next);

        selector.SyncFromUnderlying(elemFont, schemeDoc);
        Assert.Equal("24", selector.CustomFontSizeText);

        // Escribir el primer dígito "1" de "12" NO debe saltar a "6"
        selector.CustomFontSizeText = "1";
        Assert.Equal("1", selector.CustomFontSizeText);
        Assert.Equal(24, selector.CustomFontSize);

        // Completar "12" sí aplica 12 inmediatamente
        selector.CustomFontSizeText = "12";
        Assert.Equal("12", selector.CustomFontSizeText);
        Assert.Equal(12, selector.CustomFontSize);
        Assert.Equal(12, schemeService.ResolveFontTall(schemeDoc, elemFont));

        // Escribir "3" no salta en caliente; al confirmar (LostFocus / Enter) ajusta a mínimo 6
        selector.CustomFontSizeText = "3";
        Assert.Equal("3", selector.CustomFontSizeText);
        selector.CommitCustomFontSizeText();
        Assert.Equal(6, selector.CustomFontSize);
        Assert.Equal("6", selector.CustomFontSizeText);
        Assert.Equal(6, schemeService.ResolveFontTall(schemeDoc, elemFont));
    }
}

