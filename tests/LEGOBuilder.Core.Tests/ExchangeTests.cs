using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Export;
using LEGOBuilder.Core.Geometry;
using LEGOBuilder.Core.LDraw;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Tests;

/// <summary>M8: LDraw 모델 가져오기 · 내보내기, glTF · STL 내보내기</summary>
public class ExchangeTests
{
    static string Pack(string name) => TestData.Read(Path.Combine("Parts", name));
    static PartDb Db() => PartDb.FromJson(Pack("parts_basic.json"), Pack("parts_special.json"));
    static MeshLibrary Meshes() => MeshLibrary.FromJson(Pack("meshes_special.json"));
    static LegoColor C(string name) => Palette.TryResolve(name, out var c) ? c : throw new KeyNotFoundException(name);
    static PartDef P(PartDb db, string id) => db.TryGet(id, out var p) ? p : throw new KeyNotFoundException(id);

    [Fact]
    public void Export_Brick2x4_MatchesLDrawConvention()
    {
        var db = Db();
        var b = new BrickInstance(P(db, "brick_2x4"), 0f, 0, 0f, 0, C("red"));
        var (pos, yaw) = LDrawModelFile.ToLDraw(b, db.Spec);
        // 칸 (0..1, 0..3) 의 가운데 (0.5, 1.5), 윗면 높이 1.2 → LDU (10, −24, 30), 앱 2×4 는 긴 변이 z → LDraw (긴 변 x) 를 −90°
        Assert.Equal(new Vector3(10f, -24f, 30f), pos);
        Assert.Equal(-90f, yaw);

        var model = new BrickModel { Name = "one" };
        model.Bricks.Add(b);
        var line = LDrawModelFile.Export(model, db.Spec).Split('\n').Single(l => l.StartsWith("1 "));
        Assert.Equal("1 4 10 -24 30 0 0 -1 0 1 0 1 0 0 3001.dat", line);
    }

    [Fact]
    public void LDraw_RoundTrip_KeepsBricks()
    {
        var db = Db();
        var model = ModelLoader.Parse(TestData.Read(Path.Combine("Models", "sample_house.json")), db);
        var warnings = new List<string>();
        var text = LDrawModelFile.Export(model, db.Spec, warnings);
        Assert.Empty(warnings);

        var back = LDrawModelFile.Import(text, db, "house");
        Assert.Empty(back.Warnings);
        Assert.Equal(model.Bricks.Count, back.Bricks.Count);
        // 바닥판 위치로 옮겨지므로 같은 만큼 밀린 것끼리 비교
        var d0 = new Vector3(back.Bricks[0].X - model.Bricks[0].X, back.Bricks[0].Y - model.Bricks[0].Y, back.Bricks[0].Z - model.Bricks[0].Z);
        for (var i = 0; i < model.Bricks.Count; i++)
        {
            var (a, b) = (model.Bricks[i], back.Bricks[i]);
            Assert.Equal(a.Part, b.Part);
            Assert.Equal(a.Color.Code, b.Color.Code);
            Assert.Equal(Footprint(a, db.Spec, d0), Footprint(b, db.Spec, Vector3.Zero));
        }
    }

    static (Vector3, Vector3) Footprint(BrickInstance b, Spec spec, Vector3 shift)
    {
        var w = b.WorldBounds(spec);
        var s = shift with { Y = shift.Y * spec.PlateH };
        return (Round(w.Min + s), Round(w.Max + s));
    }

    static Vector3 Round(Vector3 v) => new(MathF.Round(v.X, 3), MathF.Round(v.Y, 3), MathF.Round(v.Z, 3));

    [Fact]
    public void Import_Mpd_ExpandsSubmodelsAndWarns()
    {
        var db = Db();
        const string mpd = """
            0 FILE main.ldr
            1 4 0 0 0 1 0 0 0 1 0 0 0 1 wall.ldr
            1 15 0 -24 0 1 0 0 0 1 0 0 0 1 3001.dat
            1 15 0 -48 0 1 0 0 0 0 -1 0 1 0 3001.dat
            1 15 0 -48 0 1 0 0 0 1 0 0 0 1 9999.dat
            0 NOFILE
            0 FILE wall.ldr
            1 16 40 0 0 1 0 0 0 1 0 0 0 1 3003.dat
            1 16 80 0 0 0.7071 0 0.7071 0 1 0 -0.7071 0 0.7071 3003.dat
            0 NOFILE
            """;
        var model = LDrawModelFile.Import(mpd, db, "m");
        Assert.Equal(3, model.Bricks.Count);
        Assert.Equal(new[] { "brick_2x2", "brick_2x2", "brick_2x4" }, model.Bricks.Select(b => b.Part.Id));
        Assert.Equal(C("red"), model.Bricks[0].Color); // 16 = 부모 색 (4 빨강)
        Assert.Equal(1, model.Bricks[1].R);            // 45°
        Assert.Equal(3, model.Bricks[2].Y);            // 브릭 하나 위 (3 플레이트)
        Assert.Contains(model.Warnings, w => w.Contains("9999.dat"));
        Assert.Contains(model.Warnings, w => w.Contains("기울인"));
        Assert.NotNull(model.Baseplate);
        Assert.True(model.Bricks.All(b => b.Y >= 0 && b.X >= 0 && b.Z >= 0));
    }

    [Fact]
    public void Gltf_HasMaterialPerColor_AndValidBuffer()
    {
        var db = Db();
        var model = new BrickModel { Name = "g", Baseplate = new Baseplate(8, 8, C("green")) };
        model.Bricks.Add(new BrickInstance(P(db, "brick_2x4"), 1f, 0, 1f, 0, C("red")));
        model.Bricks.Add(new BrickInstance(P(db, "wheelplate_2x2"), 4f, 0, 1f, 0, C("light_bluish_grey"))
            { Slots = new Dictionary<string, LegoColor> { ["body"] = C("light_bluish_grey"), ["tire"] = C("black"), ["hub"] = C("white") } });
        var groups = ModelExport.Collect(model, db.Spec, Meshes());
        Assert.Equal(5, groups.Count); // green · red · grey · black · white

        var root = JObject.Parse(ModelExport.ToGltf(groups, "g"));
        Assert.Equal("2.0", (string?)root["asset"]!["version"]);
        Assert.Equal(5, ((JArray)root["materials"]!).Count);
        var uri = (string)root["buffers"]![0]!["uri"]!;
        var bytes = Convert.FromBase64String(uri[(uri.IndexOf(',') + 1)..]);
        Assert.Equal((long)root["buffers"]![0]!["byteLength"]!, bytes.Length);
        foreach (var v in (JArray)root["bufferViews"]!)
            Assert.True((int)v["byteOffset"]! + (int)v["byteLength"]! <= bytes.Length);
    }

    [Fact]
    public void Stl_TriangleCountAndOutwardNormals()
    {
        var db = Db();
        var model = new BrickModel { Name = "s" };
        model.Bricks.Add(new BrickInstance(P(db, "brick_2x2"), 0f, 0, 0f, 0, C("red")));
        var groups = ModelExport.Collect(model, db.Spec, null);
        var stl = ModelExport.ToStl(groups, "s");
        var count = BitConverter.ToUInt32(stl, 80);
        Assert.Equal((uint)groups.Sum(g => g.Mesh.TriangleCount), count);
        Assert.Equal(84 + count * 50, (uint)stl.Length);

        // 닫힌 메시의 부피 (우수계, 반시계 = 바깥) 가 양수 → 면 방향이 바깥
        var vol = 0.0;
        for (var t = 0; t < count; t++)
        {
            var o = 84 + t * 50 + 12;
            Vector3 V(int k) => new(BitConverter.ToSingle(stl, o + k * 12), BitConverter.ToSingle(stl, o + k * 12 + 4), BitConverter.ToSingle(stl, o + k * 12 + 8));
            vol += Vector3.Dot(V(0), Vector3.Cross(V(1), V(2))) / 6.0;
        }
        Assert.True(vol > 0, $"부피 {vol}");
    }
}
