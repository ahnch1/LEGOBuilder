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

    static List<PartDef> Filter(PartFilter f, ICollection<string>? fav = null, IReadOnlyDictionary<string, int>? usage = null) =>
        PartCatalog.Filter(Db().Parts, f, fav ?? new HashSet<string>(), usage ?? NoUsage);

    [Fact]
    public void Matches_SpecialByKoreanKind()
    {
        var slopes = Db().Parts.Where(p => PartCatalog.Matches(p, "슬로프")).ToList();
        Assert.NotEmpty(slopes);
        Assert.All(slopes, p => Assert.Equal("slope", PartCatalog.GroupOf(p)));
    }

    [Fact]
    public void GroupsOfBuiltInParts()
    {
        Assert.Equal("brick", PartCatalog.GroupOf(Part("brick_2x4")));
        Assert.Equal("plate", PartCatalog.GroupOf(Part("plate_1x2")));
        Assert.Equal("hinge", PartCatalog.GroupOf(Part("turntable_2x2")));
        Assert.Equal("wheel", PartCatalog.GroupOf(Part("wheelplate_2x2")));
        Assert.Equal("decor", PartCatalog.GroupOf(Part("flagpole_1x1_4h")));
        Assert.Equal("슬로프45° 1x2", PartCatalog.CardLabel(Part("slope45_1x2")));
    }

    [Fact]
    public void Filter_Category_OnlyThatKind_SortedBySize()
    {
        var plates = Filter(new PartFilter(Category: "plate"));
        Assert.Equal(20, plates.Count);
        Assert.All(plates, p => Assert.Equal("plate", p.Type));
        Assert.Equal("plate_1x1", plates[0].Id);
        var areas = plates.Select(p => p.W * p.D).ToList();
        Assert.Equal(areas.OrderBy(a => a), areas);

        var desc = Filter(new PartFilter(Category: "plate", Sort: PartSort.SizeDescending));
        Assert.Equal(plates.Last().Id, desc.First().Id);
    }

    [Fact]
    public void Filter_All_GroupsSectionsInOrder()
    {
        var all = Filter(new PartFilter(Sort: PartSort.SizeDescending));
        var sections = all.Select(p => PartCatalog.Sections.ToList().IndexOf(PartCatalog.GroupOf(p))).ToList();
        Assert.Equal(sections.OrderBy(i => i), sections);
        Assert.DoesNotContain(-1, sections);
        Assert.DoesNotContain(all, p => p.Type == "placeholder");
    }

    [Fact]
    public void Filter_FavoritesAndUsage()
    {
        var fav = new HashSet<string> { "brick_2x4", "plate_1x2" };
        Assert.Equal(new[] { "brick_2x4", "plate_1x2" }, Filter(new PartFilter(Category: PartCatalog.Favorite), fav).Select(p => p.Id));

        var usage = new Dictionary<string, int> { ["brick_2x2"] = 5, ["brick_1x8"] = 9 };
        var bricks = Filter(new PartFilter(Category: "brick", Sort: PartSort.Usage), fav, usage);
        Assert.Equal(new[] { "brick_1x8", "brick_2x2" }, bricks.Take(2).Select(p => p.Id));
    }

    [Fact]
    public void Filter_EraSeriesAndLDrawParts()
    {
        var ldraw = "{\"pack\":\"ldraw\",\"parts\":[" +
            "{\"id\":\"brick_2x4\",\"patch\":true,\"era\":\"basic\",\"series\":[\"Castle\",\"Town\"]}," +
            "{\"id\":\"ld_30414\",\"type\":\"ldraw\",\"name\":\"Brick 1 x 4 with Studs on Side\",\"group\":\"brick\",\"w\":4,\"d\":1,\"hPlates\":3," +
            "\"geom\":{\"gen\":\"mesh\",\"mesh\":\"ldraw_brick/30414\"},\"era\":\"modern\"}," +
            "{\"id\":\"ld_2527\",\"type\":\"ldraw\",\"name\":\"Minifig Cannon 2 x 4 Base\",\"group\":\"decor\",\"w\":4,\"d\":4,\"hPlates\":5," +
            "\"geom\":{\"gen\":\"mesh\",\"mesh\":\"ldraw_decor/2527\"},\"era\":\"specialized\",\"series\":[\"Pirates\"]}]}";
        var db = PartDb.FromJson(TestData.Read(Path.Combine("Parts", "parts_basic.json")), TestData.Read(Path.Combine("Parts", "parts_special.json")), ldraw);
        List<PartDef> F(PartFilter f) => PartCatalog.Filter(db.Parts, f, new HashSet<string>(), NoUsage);

        Assert.Equal(new[] { "brick_2x4" }, F(new PartFilter(Era: "basic")).Select(p => p.Id));
        Assert.Equal(new[] { "ld_2527" }, F(new PartFilter(Series: "Pirates")).Select(p => p.Id));
        Assert.Equal(new[] { "brick_2x4" }, F(new PartFilter(Series: "Castle")).Select(p => p.Id));
        Assert.Contains(F(new PartFilter(Era: "unknown")), p => p.Id == "brick_1x1");
        Assert.Equal(new[] { "ld_30414" }, F(new PartFilter("studs on side")).Select(p => p.Id));

        db.TryGet("ld_30414", out var snot);
        Assert.Equal("1x4 with Studs on Side", PartCatalog.CardLabel(snot));
        Assert.Equal("Brick 1 x 4 with Studs on Side", PartCatalog.Label(snot));
        Assert.True(PartCatalog.Matches(snot, "브릭 1x4"));
        Assert.Equal("1x1x3", PartCatalog.Normalize("1 X 1 × 3"));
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
