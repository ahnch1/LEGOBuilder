using System.Numerics;
using LEGOBuilder.Core.Model;

namespace LEGOBuilder.Core.Tests;

public class StressModelTests
{
    [Fact]
    public void Creates_ExactCount_OnBaseplate_WithoutOverlap()
    {
        var db = TestData.BasicDb();
        var m = StressModel.Create(db, 5000);
        Assert.Equal(5000, m.Bricks.Count);

        var b = m.Bounds(db.Spec);
        Assert.True(b.Min.X >= -0.5f && b.Min.Z >= -0.5f && b.Max.X <= 63.5f && b.Max.Z <= 63.5f, $"{b}");

        // 같은 칸 · 같은 높이(플레이트 단위)를 두 블록이 차지하지 않음
        var used = new HashSet<(int, int, int)>();
        foreach (var brick in m.Bricks)
        {
            var pivot = brick.Pivot(db.Spec);
            for (var i = 0; i < brick.Part.W; i++)
                for (var j = 0; j < brick.Part.D; j++)
                {
                    var p = Placement.LocalToWorld(new Vector3(i, 0, j), pivot, brick.AngleDeg);
                    for (var h = 0; h < brick.Part.HPlates; h++)
                        Assert.True(used.Add(((int)MathF.Round(p.X), brick.Y + h, (int)MathF.Round(p.Z))), $"겹침 {brick}");
                }
        }
    }
}
