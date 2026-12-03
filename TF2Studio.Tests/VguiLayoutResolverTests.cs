using TF2Studio.HUD.Layout;

namespace TF2Studio.Tests;

public sealed class VguiLayoutResolverTests
{
    private readonly VguiLayoutResolver _resolver = new(854.0, 480.0);

    [Fact]
    public void ResolveElement_TranslatesAbsoluteCenterRightAndFillCoordinates()
    {
        var abs = _resolver.ResolveElement("120", "40", "200", "60");
        Assert.Equal(120, abs.X);
        Assert.Equal(40, abs.Y);
        Assert.Equal(200, abs.Width);
        Assert.Equal(60, abs.Height);

        var centered = _resolver.ResolveElement("c-100", "c-20", "200", "40");
        Assert.Equal(327, centered.X);
        Assert.Equal(220, centered.Y);

        var rightAligned = _resolver.ResolveElement("r50", "r120", "40", "30");
        Assert.Equal(804, rightAligned.X);
        Assert.Equal(360, rightAligned.Y);

        var fullSize = _resolver.ResolveElement("0", "0", "f0", "f-3");
        Assert.Equal(854, fullSize.Width);
        Assert.Equal(483, fullSize.Height);

        var csCentered = _resolver.ResolveElement("cs-0.5", "cs-0.5", "100", "50");
        Assert.Equal(377, csCentered.X);
        Assert.Equal(215, csCentered.Y);
    }

    [Fact]
    public void ResolvePinnedElement_UsesSiblingCorner()
    {
        var sibling = new ResolvedRect(100, 200, 120, 30);
        var pinned = _resolver.ResolvePinnedElement("10", "0", "80", "30", sibling, "1", "0");

        Assert.Equal(230, pinned.X);
        Assert.Equal(200, pinned.Y);
    }

    [Fact]
    public void ToVguiCoordinate_PreservesCenterAndRightAnchors()
    {
        Assert.Equal("c-80", _resolver.ToVguiCoordinate(347, 854, 160, "c-100"));
        Assert.Equal("r100", _resolver.ToVguiCoordinate(754, 854, 50, "r120"));
        Assert.Equal("150", _resolver.ToVguiCoordinate(150, 854, 50, "120"));
        Assert.Equal("f14", _resolver.ToVguiSize(840, 854, "f0"));
    }
}

