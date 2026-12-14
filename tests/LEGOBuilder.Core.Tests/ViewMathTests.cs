using LEGOBuilder.Core.View;

namespace LEGOBuilder.Core.Tests;

public class ViewMathTests
{
    [Theory]
    [InlineData(190f, -170f)]
    [InlineData(-190f, 170f)]
    [InlineData(180f, 180f)]
    [InlineData(-180f, 180f)]
    [InlineData(720f, 0f)]
    public void WrapYaw(float input, float expected) => Assert.Equal(expected, ViewMath.WrapYaw(input), 4);

    [Fact]
    public void DeltaYaw_TakesShortWay() => Assert.Equal(20f, ViewMath.DeltaYaw(170f, -170f), 4);

    [Fact]
    public void Presets_Distinct()
    {
        var angles = Enum.GetValues<ViewPreset>().Select(ViewMath.Angles).ToList();
        Assert.Equal(angles.Count, angles.Distinct().Count());
        Assert.Equal(90f, ViewMath.Angles(ViewPreset.Top).Pitch);
    }

    [Fact]
    public void FitDistance_GrowsWithRadiusAndNarrowScreen()
    {
        var wide = ViewMath.FitDistance(10f, 60f, 16f / 9f);
        Assert.Equal(10f * 1.1f / MathF.Sin(MathF.PI / 6f), wide, 3);              // 가로 화면: 세로 시야각이 결정
        Assert.True(ViewMath.FitDistance(10f, 60f, 9f / 16f) > wide);              // 세로 화면(폰): 더 멀리
        Assert.True(ViewMath.FitDistance(20f, 60f, 16f / 9f) > wide);
    }

    [Fact]
    public void OrthoSize_MatchesPerspectiveAtDistance() =>
        Assert.Equal(MathF.Tan(MathF.PI / 6f) * 10f, ViewMath.OrthoSizeForDistance(10f, 60f), 4);
}
