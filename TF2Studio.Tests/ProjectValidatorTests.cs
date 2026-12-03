using TF2Studio.Core.Validation;

namespace TF2Studio.Tests;

public sealed class ProjectValidatorTests
{
    [Theory]
    [InlineData("MIHUDTF2", "MIHUDTF2")]
    [InlineData("  Mi HUD 2026  ", "Mi HUD 2026")]
    public void ValidateProjectName_AcceptsValidNames(string input, string expected)
    {
        var result = ProjectValidator.ValidateProjectName(input);

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("CON")]
    [InlineData("nul")]
    [InlineData("hud.")]
    [InlineData("bad/name")]
    [InlineData("bad:name")]
    public void ValidateProjectName_RejectsInvalidNames(string input)
    {
        var result = ProjectValidator.ValidateProjectName(input);

        Assert.True(result.IsFailure);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public void ValidateParentDirectory_RejectsRelativePath()
    {
        var result = ProjectValidator.ValidateParentDirectory("relative/folder");

        Assert.True(result.IsFailure);
    }

    [Fact]
    public void ValidateParentDirectory_AcceptsRootedPath()
    {
        var tempRoot = Path.GetTempPath();
        var result = ProjectValidator.ValidateParentDirectory(tempRoot);

        Assert.True(result.IsSuccess);
        Assert.Equal(Path.GetFullPath(tempRoot), result.Value);
    }
}

