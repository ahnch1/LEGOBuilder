using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Tests;

public class PartCatalogTests
{
    static PartDb Db() => PartDb.FromJson(TestData.Read(Path.Combine("Parts", "parts_basic.json")), TestData.Read(Path.Combine("Parts", "parts_special.json")));

    static PartDef Part(string id) => Db().TryGet(id, out var p) ? p : throw new InvalidOperationException(id);

    static readonly Dictionary<string, int> NoUsage = new();

    [Theory]
    [InlineData("brick_2x4", "브릭 2×4", "2x4")]
    [InlineData("plate_1x2", "플레이트 1×2", "1x2")]
    [InlineData("tile_2x2", "타일 2×2", "2x2")]
    public void Labels(string id, string label, string card)
    {
        var p = Part(id);
        Assert.Equal(label, PartCatalog.Label(p));
        Assert.Equal(card, PartCatalog.CardLabel(p));
    }

    [Theory]
    [InlineData("2x4", true)]
    [InlineData("2 x 4", true)]
    [InlineData("2×4", true)]
    [InlineData("브릭", true)]
    [InlineData("브릭 2x4", true)]
    [InlineData("BRICK", true)]
    [InlineData("플레이트", false)]
    [InlineData("4x2", false)]
    [InlineData("", true)]
    public void Matches_Brick2x4(string query, bool expected) =>
        Assert.Equal(expected, PartCatalog.Matches(Part("brick_2x4"), query));

    [Fact]
    public void Matches_SpecialByKoreanKind()
    {
        var db = Db();
        var slopes = db.Parts.Where(p => PartCatalog.Matches(p, "슬로프")).ToList();
        Assert.NotEmpty(slopes);
        Assert.All(slopes, p => Assert.Equal(PartCategory.Special, PartCatalog.CategoryOf(p)));
    }

    [Fact]
    public void Filter_Category_OnlyThatKind_SortedBySize()
    {
        var plates = PartCatalog.Filter(Db().Parts, "", PartCategory.Plate, PartSort.SizeAscending, new HashSet<string>(), NoUsage);
        Assert.Equal(20, plates.Count);
        Assert.All(plates, p => Assert.Equal("plate", p.Type));
        Assert.Equal("plate_1x1", plates[0].Id);
        var areas = plates.Select(p => p.W * p.D).ToList();
        Assert.Equal(areas.OrderBy(a => a), areas);

        var desc = PartCatalog.Filter(Db().Parts, "", PartCategory.Plate, PartSort.SizeDescending, new HashSet<string>(), NoUsage);
        Assert.Equal(plates.Last().Id, desc.First().Id);
    }

    [Fact]
    public void Filter_All_GroupsSectionsInOrder()
    {
        var all = PartCatalog.Filter(Db().Parts, null, PartCategory.All, PartSort.SizeDescending, new HashSet<string>(), NoUsage);
        var sections = all.Select(PartCatalog.CategoryOf).ToList();
        Assert.Equal(sections.OrderBy(c => (int)c), sections);
        Assert.DoesNotContain(all, p => p.Type == "placeholder");
    }

    [Fact]
    public void Filter_FavoritesAndUsage()
    {
        var fav = new HashSet<string> { "brick_2x4", "plate_1x2" };
        var favs = PartCatalog.Filter(Db().Parts, "", PartCategory.Favorite, PartSort.SizeAscending, fav, NoUsage);
        Assert.Equal(new[] { "brick_2x4", "plate_1x2" }, favs.Select(p => p.Id));

        var usage = new Dictionary<string, int> { ["brick_2x2"] = 5, ["brick_1x8"] = 9 };
        var bricks = PartCatalog.Filter(Db().Parts, "", PartCategory.Brick, PartSort.Usage, fav, usage);
        Assert.Equal(new[] { "brick_1x8", "brick_2x2" }, bricks.Take(2).Select(p => p.Id));
    }

    [Fact]
    public void Prefs_RoundTrip()
    {
        var ids = PartCatalog.ParseIds(PartCatalog.FormatIds(new[] { "brick_2x4", "plate_1x1" }));
        Assert.Equal(new HashSet<string> { "brick_2x4", "plate_1x1" }, ids);
        Assert.Empty(PartCatalog.ParseIds(null));

        var usage = PartCatalog.ParseUsage(PartCatalog.FormatUsage(new Dictionary<string, int> { ["a"] = 3, ["b"] = 0, ["c:d"] = 2 }));
        Assert.Equal(new Dictionary<string, int> { ["a"] = 3, ["c:d"] = 2 }, usage);
        Assert.Empty(PartCatalog.ParseUsage("x;y:z;:3;q:-1"));
    }
}
