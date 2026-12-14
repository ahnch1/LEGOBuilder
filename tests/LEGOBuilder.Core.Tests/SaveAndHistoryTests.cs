using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Editing;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Tests;

public class SaveAndHistoryTests
{
    static readonly PartDb Db = TestData.BasicDb();
    static PartDef P(string id) => Db.TryGet(id, out var p) ? p : throw new KeyNotFoundException(id);
    static LegoColor C(string name) => Palette.TryResolve(name, out var c) ? c : throw new KeyNotFoundException(name);

    static BrickModel Sample() => ModelLoader.Parse(TestData.Read(Path.Combine("Models", "sample_house.json")), Db);

    static void AssertSame(BrickModel a, BrickModel b)
    {
        Assert.Equal(a.Name, b.Name);
        Assert.Equal(a.Baseplate, b.Baseplate);
        Assert.Equal(a.Bricks.Count, b.Bricks.Count);
        for (var i = 0; i < a.Bricks.Count; i++)
        {
            var (x, y) = (a.Bricks[i], b.Bricks[i]);
            Assert.Equal((x.Part.Id, x.X, x.Y, x.Z, x.R, x.Color.ToHex(), x.Color.Code), (y.Part.Id, y.X, y.Y, y.Z, y.R, y.Color.ToHex(), y.Color.Code));
            Assert.Equal(x.Color.A, y.Color.A, 3);
        }
    }

    [Fact]
    public void Writer_RoundTripsSample()
    {
        var model = Sample();
        var json = ModelWriter.ToJson(model);
        var back = ModelLoader.Parse(json, Db);
        Assert.Empty(back.Warnings);
        AssertSame(model, back);
        Assert.Contains("\"c\": \"trans_light_blue\"", json);
        Assert.DoesNotContain("\"a\"", json); // trans_* 본래 투명도는 생략
        Assert.Equal(model.Bricks.First(x => x.Color.IsTransparent).Color, back.Bricks.First(x => x.Color.IsTransparent).Color);
    }

    [Fact]
    public void Writer_KeepsDecimalsAlphaAndUnknownParts()
    {
        var model = new BrickModel { Name = "t" };
        model.Bricks.Add(new BrickInstance(P("plate_2x2"), 3.7071f, 3, 5.2929f, 1, C("red").WithAlpha(0.4f)));
        model.Bricks.Add(new BrickInstance(P("brick_1x1"), 2f, 0, 4f, 2, LegoColor.TryParseHex("#88CCFF", out var hex) ? hex : default));
        var json = ModelWriter.ToJson(model);
        Assert.Contains("\"x\": 3.7071", json);
        Assert.Contains("\"x\": 2,", json);
        Assert.Contains("\"a\": 0.4", json);
        Assert.Contains("\"c\": \"#88CCFF\"", json);
        var back = ModelLoader.Parse(json, Db);
        AssertSame(model, back);
        Assert.Null(back.Baseplate);

        // 모르는 부품은 자리표시로 읽혀도 원래 id 로 다시 저장됨
        var odd = ModelLoader.Parse("""{"format":"lego-model","version":1,"bricks":[{"p":"future_part","x":1,"y":0,"z":1,"r":0,"c":"red"}]}""", Db);
        Assert.Contains("\"p\": \"future_part\"", ModelWriter.ToJson(odd));
    }

    [Fact]
    public void UndoRedo_RestoresExactState()
    {
        var model = Sample();
        var before = ModelWriter.ToJson(model);
        var ed = new ModelEditor(model, Db.Spec);
        Assert.False(ed.CanUndo);

        var victim = model.Bricks[3];
        Assert.True(ed.Remove(victim));
        var painted = ed.Recolor(model.Bricks[0], C("blue"))!;
        Assert.True(ed.Raycast(new Vector3(14f, 50f, 8f), -Vector3.UnitY, out var hit));
        Assert.True(ed.Place(ed.Preview(P("brick_2x2"), 0, C("yellow"), hit)));
        Assert.True(ed.IsDirty);

        Assert.True(ed.Undo() && ed.Undo() && ed.Undo());
        Assert.False(ed.Undo());
        Assert.Equal(before, ModelWriter.ToJson(ed.Model));
        Assert.Same(victim, ed.Model.Bricks[3]);
        Assert.True(ed.Index.Contains(victim));

        Assert.True(ed.Redo() && ed.Redo());
        Assert.Same(painted, ed.Model.Bricks[0]);
        Assert.False(ed.Index.Contains(victim));
        Assert.True(ed.CanRedo);

        ed.Remove(painted); // 새 변경은 다시 하기 기록을 지움
        Assert.False(ed.CanRedo);
    }

    [Fact]
    public void Load_ClearsHistoryAndDirty()
    {
        var ed = new ModelEditor(Sample(), Db.Spec);
        ed.Remove(ed.Model.Bricks[0]);
        ed.LayerLimit = 3;
        ed.Load(Sample());
        Assert.False(ed.CanUndo || ed.IsDirty);
        Assert.Null(ed.LayerLimit);
        ed.Remove(ed.Model.Bricks[0]);
        ed.MarkSaved();
        Assert.False(ed.IsDirty);
    }

    [Fact]
    public void LayerLimit_HidesUpperBricksFromRaycast()
    {
        var m = new BrickModel { Name = "t", Baseplate = new Baseplate(16, 16, C("green")) };
        var low = new BrickInstance(P("brick_2x2"), 4, 0, 4, 0, C("red"));
        var high = new BrickInstance(P("brick_2x2"), 4, 3, 4, 0, C("blue"));
        m.Bricks.AddRange(new[] { low, high });
        var ed = new ModelEditor(m, Db.Spec);
        Assert.Equal(6, ed.TopLayer);

        var down = new Vector3(4.5f, 50f, 4.5f);
        Assert.True(ed.Raycast(down, -Vector3.UnitY, out var hit) && hit.Brick == high);
        ed.LayerLimit = 3;
        Assert.False(ed.IsVisible(high));
        Assert.True(ed.Raycast(down, -Vector3.UnitY, out hit) && hit.Brick == low);
        ed.LayerLimit = 0;
        Assert.True(ed.Raycast(down, -Vector3.UnitY, out hit) && hit.Brick == null);
    }

    [Fact]
    public void Store_SaveListLoadDelete()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lb-store-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new ModelStore(dir);
            Assert.Empty(store.List());
            var model = Sample();
            Assert.Equal("my_house_", store.Save("my/house?", model));
            store.Autosave(model);
            Assert.Equal(new[] { "my_house_" }, store.List()); // 자동 저장은 목록에 안 나옴
            AssertSame(model, store.Load("my_house_", Db)!);
            AssertSame(model, store.LoadAutosave(Db)!);
            Assert.False(File.Exists(store.PathFor("my_house_") + ".tmp"));
            Assert.True(store.Delete("my_house_"));
            Assert.Null(store.Load("my_house_", Db));
            Assert.Equal("모델", ModelStore.SafeName(" .. "));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
