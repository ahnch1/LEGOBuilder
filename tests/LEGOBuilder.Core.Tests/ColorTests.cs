using LEGOBuilder.Core.Colors;

namespace LEGOBuilder.Core.Tests;

public class ColorTests
{
    [Theory]
    [InlineData("red", 4, "#B40000")]
    [InlineData("Light Bluish Grey", 71, "#969696")]
    [InlineData("light-bluish-grey", 71, "#969696")]
    [InlineData("15", 15, "#F4F4F4")]
    public void Resolve_NameOrCode(string text, int code, string hex)
    {
        Assert.True(Palette.TryResolve(text, out var c));
        Assert.Equal((code, hex), (c.Code, c.ToHex()));
        Assert.False(c.IsTransparent);
    }

    [Fact]
    public void Resolve_HexWithAlpha()
    {
        Assert.True(Palette.TryResolve("#88CCFF80", out var c));
        Assert.Equal("#88CCFF", c.ToHex());
        Assert.True(c.IsTransparent);
        Assert.Equal(128 / 255f, c.A, 3);
    }

    [Fact]
    public void TransColors_AreTransparent() =>
        Assert.True(Palette.TryResolve("trans_light_blue", out var c) && c.IsTransparent);

    [Theory]
    [InlineData("nope")]
    [InlineData("#12345")]
    [InlineData("")]
    public void Unknown_FallsBackToGrey(string text)
    {
        Assert.False(Palette.TryResolve(text, out var c));
        Assert.Equal(Palette.Fallback, c);
    }
}
