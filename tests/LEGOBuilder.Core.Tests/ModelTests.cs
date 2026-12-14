using System.Numerics;
using LEGOBuilder.Core.Model;

namespace LEGOBuilder.Core.Tests;

public class ModelTests
{
    static BrickModel Parse(string json) => ModelLoader.Parse(json, TestData.BasicDb());

    [Fact]
    public void SampleHouse_LoadsWithoutWarnings()
    {
        var m = Parse(TestData.Read(Path.Combine("Models", "sample_house.json")));
        Assert.Empty(m.Warnings);
        Assert.Equal("Sample House", m.Name);
        Assert.Equal((16, 16, "green"), (m.Baseplate!.W, m.Baseplate.D, m.Baseplate.Color.Name));
        Assert.True(m.Bricks.Count > 20);
        Assert.Contains(m.Bricks, b => b.Color.IsTransparent);
    }

    [Fact]
    public void SampleHouse_StaysOnBaseplate()
    {
        var db = TestData.BasicDb();
        var m = Parse(TestData.Read(Path.Combine("Models", "sample_house.json")));
        var b = m.Bounds(db.Spec);
        Assert.True(b.Min.X >= -0.5f && b.Min.Z >= -0.5f && b.Max.X <= 15.5f && b.Max.Z <= 15.5f, $"{b}");
        Assert.Equal(0f, b.Min.Y, 4);
    }

    [Fact]
    public void Unknowns_WarnButContinue()
    {
        var m = Parse("""
        {"format":"lego-model","version":1,"bricks":[
          {"p":"no_such_part","x":0,"y":0,"z":0},
          {"p":"brick_1x1","x":1,"y":0,"z":0,"c":"purple-ish"},
          {"p":"brick_1x1","x":2,"y":0,"z":0,"c":"red","a":0.5}]}
        """);
        Assert.Equal(3, m.Bricks.Count);
        Assert.True(m.Bricks[0].IsPlaceholder);
        Assert.Equal(2, m.Warnings.Count);
        Assert.True(m.Bricks[2].Color.IsTransparent);
    }

    [Fact]
    public void Rotation_MatchesUnityEulerY()
    {
        // Unity: Quaternion.Euler(0, 90, 0) * (0,0,1) = (1,0,0)
        var v = Placement.RotateY(new Vector3(0, 0, 1), 90f);
        Assert.Equal(1f, v.X, 5);
        Assert.Equal(0f, v.Z, 5);
    }

    [Fact]
    public void Brick1x4_Rotated90_ExtendsAlongX()
    {
        var db = TestData.BasicDb();
        db.TryGet("brick_1x4", out var part);
        var b = new BrickInstance(part, 2, 0, 2, 2, default).WorldBounds(db.Spec);
        Assert.Equal(1.5f, b.Min.X, 4);
        Assert.Equal(5.5f, b.Max.X, 4);
        Assert.Equal(1.5f, b.Min.Z, 4);
        Assert.Equal(2.5f, b.Max.Z, 4);
        Assert.Equal(1.4f, b.Max.Y, 4); // 브릭 1.2 + 스터드 0.2
    }

    [Fact]
    public void Brick2x2_Rotated45_HasDiagonalFootprint()
    {
        var db = TestData.BasicDb();
        db.TryGet("brick_2x2", out var part);
        var b = new BrickInstance(part, 0, 0, 0, 1, default).WorldBounds(db.Spec);
        Assert.Equal(2f * MathF.Sqrt(2f), b.Size.X, 3); // 한 변 2 인 정사각형을 45° 돌린 폭
    }
}
