using LEGOBuilder.Core.LDraw;
using LEGOBuilder.Core.Taxonomy;

namespace LEGOBuilder.Core.Tests;

public class TaxonomyTests
{
    [Fact]
    public void CsvHandlesQuotes()
    {
        Assert.Equal(new[] { "1", "Sticker Sheet for Sets 618-1, 628-2", "58" }, Csv.Split("1,\"Sticker Sheet for Sets 618-1, 628-2\",58"));
        Assert.Equal(new[] { "a \"b\"", "" }, Csv.Split("\"a \"\"b\"\"\","));
        var rows = Csv.Read(new StringReader("﻿id,name\n1,Bricks\n\n2,Plates\n"), out var csv).ToList();
        Assert.Equal(1, csv["name"]);
        Assert.Equal(2, rows.Count);
    }

    [Theory]
    [InlineData(1958, PartEra.Basic)]
    [InlineData(1977, PartEra.Basic)]
    [InlineData(1978, PartEra.Transition)]
    [InlineData(1983, PartEra.Transition)]
    [InlineData(1984, PartEra.Specialized)]
    [InlineData(1999, PartEra.Specialized)]
    [InlineData(2000, PartEra.Modern)]
    [InlineData(0, PartEra.Unknown)]
    public void EraFromYear(int year, PartEra era) => Assert.Equal(era, EraRules.FromYear(year));

    [Fact]
    public void EraBasicByCategoryAndEarlyNumber()
    {
        Assert.Equal(PartEra.Basic, EraRules.Classify(1990, "Bricks", "3001"));
        Assert.Equal(PartEra.Basic, EraRules.Classify(null, "Tiles", "3068b"));
        Assert.Equal(PartEra.Specialized, EraRules.Classify(1990, "Bricks", "3700"));
        Assert.Equal(PartEra.Specialized, EraRules.Classify(1990, "Minifig Heads", "3626"));
        Assert.Equal(PartEra.Modern, EraRules.Classify(2010, "Bricks", "30414"));
        Assert.Equal(PartEra.Unknown, EraRules.Classify(null, "Animals / Creatures", "6176"));
    }

    [Theory]
    [InlineData("3001p01", "3001")]
    [InlineData("3626bpb12", "3626b")]
    [InlineData("3068bpx1", "3068b")]
    [InlineData("3001d01", "3001")]
    [InlineData("3001", null)]
    [InlineData("3062b", null)]
    [InlineData("73983c01", null)]
    public void BaseMold(string id, string? mold) => Assert.Equal(mold, LDrawIds.BaseMold(id));

    [Fact]
    public void ThemeUsageExclusiveAndCommon()
    {
        var pirates = ThemeUsage.From(new Dictionary<string, int> { ["Pirates"] = 9, ["Castle"] = 1 });
        Assert.Equal("Pirates", pirates.Exclusive);
        Assert.False(pirates.Common);
        var common = ThemeUsage.From(new Dictionary<string, int> { ["Town"] = 5, ["Space"] = 3, ["Castle"] = 2 });
        Assert.Null(common.Exclusive);
        Assert.True(common.Common);
        Assert.Equal(("Town", 0.5), common.Top[0]);
        Assert.Equal(ThemeUsage.None, ThemeUsage.From(new Dictionary<string, int>()));
    }

    [Fact]
    public void HeaderReadsTypeCategoryKeywords()
    {
        var h = LDrawHeader.Read("3001p01.dat", new StringReader(
            "0 Brick  2 x  4 with Pattern\n0 Name: 3001p01.dat\n0 !LDRAW_ORG Part UPDATE 2014-01\n0 !CATEGORY Brick\n" +
            "0 !KEYWORDS BrickLink 3001pb079, Rebrickable 3001pr0004\n1 16 0 0 0 1 0 0 0 1 0 0 0 1 3001.dat\n0 !CATEGORY Late\n"));
        Assert.True(h.Usable);
        Assert.Equal("Brick", h.Category);
        Assert.Equal(new[] { "3001pr0004" }, h.RebrickableIds);
        Assert.False(LDrawHeader.Read("x.dat", new StringReader("0 ~Moved to 3002\n0 !LDRAW_ORG Part_Alias\n")).Usable);
        Assert.False(LDrawHeader.Read("x.dat", new StringReader("0 ~Brick 2 x 4 Without Studs\n0 !LDRAW_ORG Part\n")).Usable);
        var shortcut = LDrawHeader.Read("73983c01.dat", new StringReader("0 Hinge Plate 1 x 4 Swivel (Complete)\n0 !LDRAW_ORG Shortcut\n"));
        Assert.True(shortcut.Usable && shortcut.IsShortcut);
        Assert.Equal("Hinge", shortcut.CategoryOrFirstWord);
    }

    static RebrickableIndex Index()
    {
        var rb = new RebrickableIndex();
        rb.AddCategory(11, "Bricks");
        rb.AddCategory(28, "Animals / Creatures");
        rb.AddPart("3001", "Brick 2 x 4", 11);
        rb.AddPart("3001pr0004", "Brick 2 x 4 with Pattern", 11);
        rb.AddPart("6176", "Horse", 28);
        rb.AddPart("2586pr0001", "Minifig Shield", 28);
        rb.AddLDrawMapping("2586pr0001", "2586p4b.dat", true);
        rb.AddPrint("3001pr0004", "3001");
        rb.AddTheme(186, "Castle", null);
        rb.AddTheme(189, "Classic Castle", 186);
        rb.AddTheme(50, "Town", null);
        rb.AddTheme(52, "City", null);
        rb.AddSet("375-2", 1978, 189);
        rb.AddSet("6067-1", 1986, 189);
        rb.AddSet("600-1", 1958, 50);
        rb.AddSet("60000-1", 2013, 52);
        rb.AddInventory(1, "375-2");
        rb.AddInventory(2, "6067-1");
        rb.AddInventory(3, "600-1");
        rb.AddInventory(4, "60000-1");
        rb.AddInventory(9, "fig-000001");
        rb.AddInventoryMinifig(2, "fig-000001");
        rb.AddInventoryPart(1, "3001");
        rb.AddInventoryPart(3, "3001pr0004");
        rb.AddInventoryPart(4, "3001");
        rb.AddInventoryPart(1, "6176");
        rb.AddInventoryPart(2, "6176");
        rb.AddInventoryPart(9, "2586pr0001"); // 미니피규어 인벤토리 → 6067-1 로 셈
        return rb;
    }

    static LDrawHeader Header(string id, string desc, string? category = null, string type = "Part", params string[] keywords) =>
        new(id + ".dat", desc, type, category, keywords);

    [Fact]
    public void ClassifiesBaseMoldWithPrintsAndThemes()
    {
        var rb = Index();
        var e = PartTaxonomy.Classify(Header("3001", "Brick  2 x  4"), rb);
        Assert.Equal(("3001", "same", "Bricks"), (e.Rebrickable, e.Match, e.Category));
        Assert.Equal(1958, e.Year); // 프린트 3001pr0004 의 1958 세트도 몰드에 셈
        Assert.Equal(PartEra.Basic, e.Era);
        Assert.Equal(PartGroups.Brick, e.Group);
        Assert.Equal(3, e.Themes.Sets);
        Assert.True(e.Themes.Common);
        Assert.Equal(new[] { "Castle", "Town" }, e.Series);
    }

    [Fact]
    public void MatchesByKeywordBaseMoldAndMapping()
    {
        var rb = Index();
        var kw = PartTaxonomy.Classify(Header("3001p01", "Brick 2 x 4 Pattern", keywords: "Rebrickable 3001pr0004"), rb);
        Assert.Equal(("3001pr0004", "keyword", "3001"), (kw.Rebrickable, kw.Match, kw.PatternOf));
        var baseMold = PartTaxonomy.Classify(Header("3001p99", "Brick 2 x 4 Other Pattern"), rb);
        Assert.Equal(("3001", "base"), (baseMold.Rebrickable, baseMold.Match));
        var mapped = PartTaxonomy.Classify(Header("2586p4b", "Minifig Shield"), rb);
        Assert.Equal(("2586pr0001", "mapping", 1986), (mapped.Rebrickable, mapped.Match, mapped.Year));
        Assert.Equal("Castle", mapped.Themes.Exclusive);
    }

    [Fact]
    public void MoldVariantsShareFirstYear()
    {
        var rb = Index();
        rb.AddPart("3001a", "Brick 2 x 4 without Cross Supports", 11);
        rb.AddMoldVariant("3001a", "3001");
        rb.AddSet("200-1", 1955, 50);
        rb.AddInventory(5, "200-1");
        rb.AddInventoryPart(5, "3001a");
        Assert.Equal("3001", rb.Family("3001a"));
        Assert.Equal(1955, PartTaxonomy.Classify(Header("3001", "Brick 2 x 4"), rb).Year);
        Assert.Equal(1955, PartTaxonomy.Classify(Header("3001a", "Brick 2 x 4 old"), rb).Year);
        Assert.Equal(1955, PartTaxonomy.Classify(Header("3001p01", "Brick 2 x 4 Pattern", keywords: "Rebrickable 3001pr0004"), rb).Year);
    }

    [Fact]
    public void ExclusiveThemeAndLDrawFallback()
    {
        var rb = Index();
        var horse = PartTaxonomy.Classify(Header("6176", "Horse"), rb);
        Assert.Equal(("Castle", PartEra.Transition), (horse.Themes.Exclusive, horse.Era));
        Assert.Equal(PartGroups.Nature, horse.Group);
        var unknown = PartTaxonomy.Classify(Header("99999", "Sticker 1 x 2 Something", "Sticker"), rb);
        Assert.Equal(("none", "Stickers", "ldraw"), (unknown.Match, unknown.Category, unknown.CategorySource));
        Assert.False(unknown.Group.Build);
        Assert.Equal(PartEra.Unknown, unknown.Era);
        var all = PartTaxonomy.Build(new[] { Header("3001", "Brick 2 x 4"), Header("x", "~Moved to 3001") }, rb);
        Assert.Single(all);
        Assert.Contains("\"parts\": [", TaxonomyFiles.ToJson(all, "test"));
    }
}
