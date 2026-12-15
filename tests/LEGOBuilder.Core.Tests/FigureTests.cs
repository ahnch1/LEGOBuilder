using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Figures;
using LEGOBuilder.Core.Geometry;
using LEGOBuilder.Core.LDraw;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.Taxonomy;
using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Tests;

public class FigureTests
{
    static FigureCatalog Catalog() => FigureCatalog.FromJson(TestData.Read(Path.Combine("Figures", "figure_parts.json")));

    static FigureGallery Presets() => new(TestData.Read(Path.Combine("Figures", "figure_presets.json")), null);

    [Fact]
    public void CatalogHasSixSlotsAndAllMeshesExist()
    {
        var catalog = Catalog();
        Assert.Equal(new[] { "hair", "face", "torso", "legs", "left", "right" }, catalog.Slots.Select(s => s.Id));
        Assert.True(catalog.Combinations > 100_000);
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Data", "Parts", "LDraw", "ldraw_minifig.bytes"));
        var lib = new MeshLibrary { PackLoader = name => name == "ldraw_minifig" ? bytes : null };
        foreach (var slot in catalog.Slots)
            foreach (var option in slot.Options)
                foreach (var piece in option.Pieces)
                    Assert.True(lib.TryGet(piece.Mesh, out _), $"{slot.Id}/{option.Id}: {piece.Mesh}");
        // 상체 = 몸통 + 팔 둘 + 손 둘, 얼굴 무늬 = 고정 색 조각
        Assert.Equal(new[] { "torso", "arms", "hands" }, catalog.Slot("torso").Find("973").Pieces.Select(p => p.Role).Distinct());
        Assert.Contains(catalog.Slot("face").Find("3626bp01").Pieces, p => p.Role == null && p.Color == 0);
    }

    [Fact]
    public void PresetsUseExistingOptions()
    {
        var catalog = Catalog();
        var gallery = Presets();
        Assert.Equal(4, gallery.Presets.Count);
        foreach (var f in gallery.Presets)
        {
            Assert.True(f.Preset);
            foreach (var slot in catalog.Slots) Assert.True(slot.IndexOf(f.Part(slot.Id)) >= 0, $"{f.Name}: {slot.Id}={f.Part(slot.Id)}");
            foreach (var role in FigureCatalog.AllRoles) Assert.True(Palette.TryResolve(f.Color(role), out _), $"{f.Name}: {role}={f.Color(role)}");
        }
    }

    [Fact]
    public void FigureBecomesTwoByOnePartWithSlotColors()
    {
        Palette.Install(ColorTable.FromJson(TestData.Read(Path.Combine("Colors", "colors.json"))));
        var catalog = Catalog();
        var knight = Presets().Find("preset_knight")!;
        var part = FigureBuilder.ToPart(knight, catalog, Spec.Default);
        Assert.Equal("fig_preset_knight", part.Id);
        Assert.Equal(("figure", "figure", 2, 1), (part.Type, PartCatalog.GroupOf(part), part.W, part.D));
        Assert.InRange(part.Height, 5f, 7f);
        Assert.Empty(part.AllStuds);
        Assert.Equal(new[] { "hair", "head", "torso", "arms", "hands", "hips", "legs", "left", "right" }, part.ColorSlots);
        Assert.Equal("피규어", PartCatalog.KindLabel(part));
        Assert.Equal("왕국 기사", PartCatalog.CardLabel(part));

        // 블록 색은 무시하고 피규어 색, 블록 슬롯 색이 있으면 그것
        Palette.TryResolve("red", out var red);
        var brick = new BrickInstance(part, 0, 0, 0, 0, red);
        Assert.Equal("light_bluish_grey", brick.SlotColor("hair").Name);
        Assert.Equal("yellow", brick.SlotColor("head").Name);
        Assert.Equal("black", brick.SlotColor("c0").Name); // 얼굴 무늬
        var painted = brick with { Slots = new Dictionary<string, LegoColor> { ["hair"] = red } };
        Assert.Equal("red", painted.SlotColor("hair").Name);

        var pieces = PartGeometry.Build(part, Spec.Default, null);
        Assert.Equal(part.Bodies[0].Meshes.Count, pieces.Count);
    }

    [Fact]
    public void ModelFileCarriesFigureDefinitions()
    {
        var catalog = Catalog();
        var spec = Spec.Default;
        var agent = Presets().Find("preset_agent")!;
        var db = TestData.BasicDb();
        db.AddPart(FigureBuilder.ToPart(agent, catalog, spec));
        db.TryGet("fig_preset_agent", out var part);
        var model = new BrickModel { Name = "fig" };
        model.Bricks.Add(new BrickInstance(part, 3, 1, 2, 2, Palette.Fallback));
        var json = ModelWriter.ToJson(model);
        Assert.Equal("시크릿 요원", (string?)JObject.Parse(json)["figures"]?["fig_preset_agent"]?["name"]);

        // 갤러리가 없는 DB: 모델 파일의 정의로 부품을 만들고, 부품 패널에는 내놓지 않음
        var other = TestData.BasicDb();
        other.FigureFactory = j => FigureBuilder.FromJson(j, catalog, spec);
        var loaded = ModelLoader.Parse(json, other);
        Assert.Empty(loaded.Warnings);
        var b = Assert.Single(loaded.Bricks);
        Assert.False(b.IsPlaceholder);
        Assert.Equal(("figure", PartDef.Unlisted, 3f, 1, 2), (b.Part.Type, b.Part.Status, b.X, b.Y, b.R));
        Assert.DoesNotContain(PartCatalog.Filter(other.Parts, new PartFilter(Category: "figure"), new HashSet<string>(), new Dictionary<string, int>()), p => p.Id == b.Part.Id);
        Assert.Contains(PartCatalog.Filter(db.Parts, new PartFilter(Category: "figure"), new HashSet<string>(), new Dictionary<string, int>()), p => p.Id == "fig_preset_agent");

        // 팩토리가 없으면 자리표시
        var none = ModelLoader.Parse(json, TestData.BasicDb());
        Assert.True(none.Bricks[0].IsPlaceholder);
    }

    [Fact]
    public void GallerySavesAndRemovesOwnFigures()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lb_fig_" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(dir, "figures.json");
        try
        {
            var gallery = new FigureGallery(TestData.Read(Path.Combine("Figures", "figure_presets.json")), file);
            var changes = 0;
            gallery.Changed += () => changes++;
            var space = gallery.Find("preset_space")!;
            var saved = gallery.Add(space.WithColor("torso", "white"), "  내 우주인 ");
            Assert.Equal(("내 우주인", false), (saved.Name, saved.Preset));
            Assert.NotEqual(space.Id, saved.Id);
            var unnamed = gallery.Add(space, "");
            Assert.Equal("피규어 2", unnamed.Name);

            var reread = new FigureGallery(null, file);
            Assert.Equal(new[] { saved.Id, unnamed.Id }, reread.Mine.Select(f => f.Id));
            Assert.Equal("white", reread.Find(saved.Id)!.Color("torso"));
            Assert.Equal("3842b", reread.Find(saved.Id)!.Part("hair"));

            Assert.False(gallery.Remove("preset_space"));
            Assert.True(gallery.Remove(saved.Id));
            Assert.Single(new FigureGallery(null, file).Mine);
            Assert.Equal(3, changes);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void RandomAndChooseUseOptionColors()
    {
        var catalog = Catalog();
        var f = new FigureDef { Id = "x", Name = "x" };
        var hat = catalog.Slot("hair").Find("3624");
        f = f.Choose(catalog.Slot("hair"), hat);
        Assert.Equal(("3624", "black"), (f.Part("hair"), f.Color("hair")));
        Assert.Equal("yellow", f.Color("head")); // 적지 않은 부위 = 기본색

        var rng = new Random(7);
        for (var i = 0; i < 20; i++)
        {
            var r = FigureBuilder.Random(f, catalog, rng);
            Assert.Equal("x", r.Id);
            foreach (var slot in catalog.Slots) Assert.True(slot.IndexOf(r.Part(slot.Id)) >= 0);
        }
    }

    [Theory]
    [InlineData("Duplo Brick  2 x  2", "Duplo, Quatro and Primo", "duplo")]
    [InlineData("Duplo Car Base  2 x  4", "Transportation - Land", "duplo")]
    [InlineData("~Duplo Baseplate 16 x 24", "Baseplates", "duplo")]
    [InlineData("Quatro Brick  2 x  2", "Duplo, Quatro and Primo", "excluded")]
    [InlineData("Brick  2 x  4", "Bricks", "brick")]
    public void DuploIsItsOwnGroup(string name, string category, string group)
    {
        Assert.Equal(group, PartGroups.For(category, name).Id);
        Assert.True(PartGroups.Duplo.Build);
        Assert.Contains("duplo", PartCatalog.Sections);
        Assert.Contains("figure", PartCatalog.Sections);
    }

    [Fact]
    public void ReaderKeepsLDrawColorsPerFace()
    {
        var files = new Dictionary<string, string>
        {
            ["root.dat"] = "0 BFC CERTIFY CCW\n1 16 0 0 0 1 0 0 0 1 0 0 0 1 sub.dat\n1 4 0 0 0 1 0 0 0 1 0 0 0 1 sub.dat\n3 0 0 0 0 1 0 0 0 0 1\n",
            ["sub.dat"] = "0 BFC CERTIFY CCW\n3 16 0 0 0 1 0 0 0 1 1\n3 24 0 0 0 0 1 0 1 1 0\n3 15 0 0 0 0 0 1 1 0 1\n",
        };
        var mesh = new LDrawPartReader(n => files.TryGetValue(n, out var t) ? t : null).Read("root.dat");
        Assert.Equal(mesh.Faces.Count, mesh.FaceColors.Count);
        Assert.Equal(new[] { 16, 16, 15, 4, 4, 15, 0 }, mesh.FaceColors);
    }
}
