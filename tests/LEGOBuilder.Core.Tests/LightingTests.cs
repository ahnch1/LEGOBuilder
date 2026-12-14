using LEGOBuilder.Core.View;

namespace LEGOBuilder.Core.Tests;

public class LightingTests
{
    [Fact]
    public void Presets_AreDistinctAndSane()
    {
        Assert.Equal(3, LightingPreset.All.Select(p => p.Id).Distinct().Count());
        foreach (var p in LightingPreset.All)
        {
            Assert.InRange(p.SunPitch, 5f, 90f);   // 해는 지평선 위
            Assert.InRange(p.SunIntensity, 0.3f, 3f);
            foreach (var c in new[] { p.SunColor, p.Sky, p.Equator, p.Ground, p.Background })
                Assert.True(c.R is >= 0 and <= 1 && c.G is >= 0 and <= 1 && c.B is >= 0 and <= 1);
        }
        Assert.Same(LightingPreset.Studio, LightingPreset.Find("STUDIO"));
        Assert.Null(LightingPreset.Find("night"));
        Assert.Equal(new Rgb(1f, 0f, 128 / 255f), Rgb.Hex("#FF0080"));
    }

    [Fact]
    public void ShadowTiers_GrowWithQuality()
    {
        Assert.False(ShadowSettings.For(ShadowLevel.Off).Enabled);
        var low = ShadowSettings.For(ShadowLevel.Low);
        var high = ShadowSettings.For(ShadowLevel.High);
        Assert.False(low.Soft);
        Assert.True(high.Soft && high.Resolution > low.Resolution && high.Cascades > low.Cascades);
        Assert.Equal("보통", ShadowSettings.Label(ShadowLevel.Medium));
    }

    [Fact]
    public void ScreenshotName_IsSafe()
    {
        var t = new DateTime(2026, 12, 14, 15, 30, 12);
        Assert.Equal("LEGOBuilder_My_House_20261214_153012.png", ScreenshotName.For("My House", t));
        Assert.Equal("LEGOBuilder_a_b_20261214_153012.png", ScreenshotName.For("a/b?", t));
        Assert.Equal("LEGOBuilder_20261214_153012.png", ScreenshotName.For("  ", t));
    }
}
