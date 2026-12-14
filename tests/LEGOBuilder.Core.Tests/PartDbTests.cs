using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Tests;

public class PartDbTests
{
    [Fact]
    public void BasicPack_Has43PartsWithSpec()
    {
        var db = TestData.BasicDb();
        Assert.Equal(43, db.Parts.Count);
        Assert.Empty(db.Warnings);
        Assert.Equal("basic", Assert.Single(db.Packs));
        Assert.Equal(0.4f, db.Spec.PlateH, 4);
        Assert.Equal(0.3f, db.Spec.StudR, 4);
    }

    [Theory]
    [InlineData("brick_2x4", "brick", 2, 4, 3, 1.2f, 8)]
    [InlineData("plate_1x1", "plate", 1, 1, 1, 0.4f, 1)]
    [InlineData("tile_2x2", "tile", 2, 2, 1, 0.4f, 0)]
    public void Part_SizeHeightAndStuds(string id, string type, int w, int d, int hp, float height, int studs)
    {
        Assert.True(TestData.BasicDb().TryGet(id, out var p));
        Assert.Equal((type, w, d, hp, studs), (p.Type, p.W, p.D, p.HPlates, p.Studs.Count));
        Assert.Equal(height, p.Height, 4);
    }

    [Fact]
    public void AllStuds_InsideFootprint()
    {
        foreach (var p in TestData.BasicDb().Parts)
            Assert.All(p.Studs, s => Assert.True(s.I >= 0 && s.I < p.W && s.J >= 0 && s.J < p.D, $"{p.Id} {s}"));
    }

    [Fact]
    public void SecondPack_DuplicateIdWarnsAndOverrides()
    {
        var db = TestData.BasicDb();
        db.AddPack("""{"pack":"extra","parts":[{"id":"brick_1x1","type":"brick","w":1,"d":1,"hPlates":3,"name":"X"}]}""");
        Assert.Contains(db.Warnings, w => w.Contains("brick_1x1"));
        Assert.True(db.TryGet("brick_1x1", out var p));
        Assert.Equal("X", p.Name);
    }
}
