using LEGOBuilder.Core.Model;

namespace LEGOBuilder.Core.Tests;

public class NewModelTests
{
    [Theory]
    [InlineData("32x16", 32, 16)]
    [InlineData("24×24", 24, 24)]
    [InlineData(" 48 * 32 ", 48, 32)]
    [InlineData("20", 20, 20)]
    [InlineData("2x500", NewModel.MinSize, NewModel.MaxSize)]
    public void ParsesSizes(string text, int w, int d)
    {
        Assert.True(NewModel.TryParse(text, out var pw, out var pd));
        Assert.Equal((w, d), (pw, pd));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0x16")]
    [InlineData("16x")]
    [InlineData("1x2x3")]
    [InlineData(null)]
    public void RejectsBadSizes(string? text) => Assert.False(NewModel.TryParse(text, out _, out _));

    [Fact]
    public void CreatesEmptyModelWithBaseplate()
    {
        var m = NewModel.Create(40, 12);
        Assert.Empty(m.Bricks);
        Assert.Equal(NewModel.DefaultName, m.Name);
        Assert.Equal((40, 12), (m.Baseplate!.W, m.Baseplate.D));
        Assert.Equal((NewModel.MaxSize, NewModel.MinSize), (NewModel.Create(1000, 1).Baseplate!.W, NewModel.Create(1000, 1).Baseplate!.D));
    }

    [Fact]
    public void PresetsAreInRange()
    {
        Assert.Contains((NewModel.DefaultSize, NewModel.DefaultSize), NewModel.Presets);
        Assert.All(NewModel.Presets, p => Assert.Equal((p.W, p.D), (NewModel.Clamp(p.W), NewModel.Clamp(p.D))));
    }
}
