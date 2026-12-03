using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class VdfParserTests
{
    private static string ResolveTemplateFile(string relativePath)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Templates", "DefaultTF2", relativePath);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new FileNotFoundException($"No se encontró '{relativePath}' en Templates/DefaultTF2.");
    }

    [Theory]
    [InlineData("resource/ui/hudplayerhealth.res")]
    [InlineData("resource/ui/scoreboard.res")]
    [InlineData("resource/ui/huditemeffectmeter_pyro.res")]
    [InlineData("resource/clientscheme.res")]
    public void ParseAndSerialize_RealTemplateFile_IsLosslessWhenUntouched(string relativePath)
    {
        var raw = File.ReadAllText(ResolveTemplateFile(relativePath));
        var parser = new VdfParser();
        var serializer = new VdfSerializer();

        var doc = parser.Parse(raw);
        var roundTrip = serializer.Serialize(doc);

        Assert.Equal(raw, roundTrip);
    }

    [Fact]
    public void ModifyProperty_InRealHudPlayerHealth_PreservesConditionalsCommentsAndOtherProperties()
    {
        var raw = File.ReadAllText(ResolveTemplateFile("resource/ui/hudplayerhealth.res"));
        var parser = new VdfParser();
        var serializer = new VdfSerializer();

        var doc = parser.Parse(raw);
        var root = doc.FirstRootBlock;
        Assert.NotNull(root);

        var healthBlock = root!.FindBlock("HudPlayerHealth");
        Assert.NotNull(healthBlock);

        healthBlock!.SetProperty("xpos", "42");
        var serialized = serializer.Serialize(doc);

        Assert.Contains("\"xpos\"\t\t\"42\"", serialized);
        Assert.Contains("[$WIN32]", serialized);
        Assert.Contains("[$X360]", serialized);
        Assert.Contains("// player health data", serialized);
        Assert.Contains("\"PlayerStatusHealthValue\"", serialized);
    }

    [Fact]
    public void ModifyProperty_InRealFileWithBaseDirective_PreservesBaseDirectiveAndIfMvm()
    {
        var pyroRaw = File.ReadAllText(ResolveTemplateFile("resource/ui/huditemeffectmeter_pyro.res"));
        var scoreboardRaw = File.ReadAllText(ResolveTemplateFile("resource/ui/scoreboard.res"));
        var parser = new VdfParser();
        var serializer = new VdfSerializer();

        var pyroDoc = parser.Parse(pyroRaw);
        var pyroRoot = pyroDoc.FirstRootBlock!;
        var meterBlock = pyroRoot.FindBlock("HudItemEffectMeter")!;
        meterBlock.SetProperty("xpos", "r120");
        var pyroOut = serializer.Serialize(pyroDoc);

        Assert.Contains("#base \"HudItemEffectMeter.res\"", pyroOut);
        Assert.Contains("\"xpos\"\t\t\"r120\"", pyroOut);

        var scoreDoc = parser.Parse(scoreboardRaw);
        var scoresBlock = scoreDoc.FirstRootBlock!.FindBlock("scores")!;
        scoresBlock.SetProperty("ypos", "45");
        var scoreOut = serializer.Serialize(scoreDoc);

        Assert.Contains("if_mvm", scoreOut);
        Assert.Contains("\"ypos\"\t\t\"45\"", scoreOut);
        Assert.Contains("\"BlueScoreBG\"", scoreOut);
    }

    [Fact]
    public void ClientSchemeService_ApplyGlobalSettings_PreservesBaseSettingsAndBorders()
    {
        var raw = File.ReadAllText(ResolveTemplateFile("resource/clientscheme.res"));
        var parser = new VdfParser();
        var serializer = new VdfSerializer();
        var service = new ClientSchemeService();

        var doc = parser.Parse(raw);
        service.ApplyGlobalSettings(doc, "100 220 255 255", "TF2 Build");
        var output = serializer.Serialize(doc);

        var reparsed = parser.Parse(output);
        Assert.Equal("100 220 255 255", reparsed.FirstRootBlock!.FindBlock("Colors")!.GetPropertyValue("TanLight"));
        Assert.Equal(
            "TF2 Build",
            reparsed.FirstRootBlock!.FindBlock("Fonts")!.FindBlock("HudFontMediumBold")!.Blocks.First().GetPropertyValue("name"));
        Assert.NotNull(reparsed.FirstRootBlock!.FindBlock("BaseSettings"));
        Assert.NotNull(reparsed.FirstRootBlock!.FindBlock("Borders"));
    }
}

