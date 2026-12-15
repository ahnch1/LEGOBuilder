using System.Numerics;
using LEGOBuilder.Core.Geometry;
using LEGOBuilder.Core.LDraw;
using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Tests;

public class LDrawPackTests
{
    [Fact]
    public void MeshPackRoundTrip()
    {
        var v = new List<Vector3> { new(-0.5f, 0f, -0.5f), new(1.5f, 1.2f, -0.5f), new(1.5f, 0f, 3.5f), new(0.25f, 0.6f, 0.125f) };
        var f = new List<(int, int, int)> { (0, 1, 2), (2, 3, 0), (3, 1, 0) };
        var bytes = MeshPack.Write(new[] { ("b", (IReadOnlyList<Vector3>)v, (IReadOnlyList<(int, int, int)>)f), ("a", Array.Empty<Vector3>(), Array.Empty<(int, int, int)>()) });
        var pack = MeshPack.Read(bytes);
        Assert.Equal(new[] { "a", "b" }, pack.Names.OrderBy(n => n));
        Assert.True(pack.TryRead("b", out var rv, out var rf));
        Assert.Equal(f, rf);
        for (var i = 0; i < v.Count; i++) Assert.True(Vector3.Distance(v[i], rv[i]) < 1e-3f, $"{v[i]} ≠ {rv[i]}");
        Assert.True(pack.TryRead("a", out var ev, out _));
        Assert.Empty(ev);
        Assert.False(pack.TryRead("c", out _, out _));
    }

    [Fact]
    public void MeshLibraryLoadsPackOnFirstUse()
    {
        var v = new List<Vector3> { new(0, 0, 0), new(1, 0, 0), new(0, 0, 1) };
        var bytes = MeshPack.Write(new[] { ("3001", (IReadOnlyList<Vector3>)v, (IReadOnlyList<(int, int, int)>)new List<(int, int, int)> { (0, 2, 1) }) });
        var loads = 0;
        var lib = new MeshLibrary { PackLoader = name => { loads++; return name == "ldraw_brick" ? bytes : null; } };
        Assert.True(lib.TryGet("ldraw_brick/3001", out var mesh));
        Assert.Equal(3, mesh.Triangles.Count);
        Assert.True(lib.TryGet("ldraw_brick/3001", out _));
        Assert.False(lib.TryGet("ldraw_brick/9999", out _));
        Assert.False(lib.TryGet("ldraw_none/1", out _));
        Assert.Equal(2, loads); // 묶음마다 한 번
    }

    // 2×1 판: 본체 x∈[−20, 20] LDU · y∈[0, −8] (위), 위쪽 스터드 2개 (−10, −8, 0) · (10, −8, 0), 옆 스터드 하나
    static readonly Dictionary<string, string> Files = new(StringComparer.OrdinalIgnoreCase)
    {
        ["test.dat"] = "0 Test Plate\n0 BFC CERTIFY CCW\n" +
            "4 16 -20 -8 -10 20 -8 -10 20 -8 10 -20 -8 10\n" +
            "4 16 -20 0 10 20 0 10 20 0 -10 -20 0 -10\n" +
            "1 16 -10 -8 0 1 0 0 0 1 0 0 0 1 stud.dat\n" +
            "1 16 10 -8 0 1 0 0 0 1 0 0 0 1 stud.dat\n" +
            "1 16 20 -4 0 0 1 0 -1 0 0 0 0 1 stud.dat\n",
        ["stud.dat"] = "0 Stud\n0 BFC CERTIFY CCW\n3 16 0 0 0 6 -4 0 0 -4 6\n",
    };

    [Fact]
    public void ConvertsPlateWithTopStudsOnGrid()
    {
        var c = LDrawPartImport.Convert(n => Files.TryGetValue(n, out var t) ? t : null, "test.dat", 0.4f)!;
        Assert.Equal((2, 1, 1), (c.W, c.D, c.HPlates));
        Assert.Equal(0.4f, c.Height, 3);
        Assert.Equal(new[] { (0, 0), (1, 0) }, c.Studs);
        Assert.Equal(0.5f, c.Origin.X, 3); // LDraw 원점 = 두 스터드 (0, 1) 가운데
        Assert.Equal(-0.5f, c.Vertices.Min(v => v.X), 3);
        Assert.Equal(0f, c.Vertices.Min(v => v.Y), 3);
        Assert.Equal(4 + 1, c.Faces.Count); // 판 위아래 (사각형 2 → 삼각형 4) + 옆 스터드 삼각형 1 (윗면 스터드 2개는 빠짐)
    }

    [Fact]
    public void PartDbPatchAndAllStuds()
    {
        var basic = "{\"pack\":\"basic\",\"parts\":[{\"id\":\"brick_2x4\",\"type\":\"brick\",\"w\":2,\"d\":4,\"hPlates\":3,\"studs\":[[0,0]],\"ldraw\":\"3001.dat\"}]}";
        var ldraw = "{\"pack\":\"ldraw\",\"parts\":[" +
            "{\"id\":\"brick_2x4\",\"patch\":true,\"group\":\"brick\",\"era\":\"basic\",\"year\":1949,\"series\":[\"Castle\"]}," +
            "{\"id\":\"ld_3005\",\"type\":\"ldraw\",\"name\":\"Brick 1 x 1\",\"group\":\"brick\",\"w\":3,\"d\":2,\"hPlates\":3,\"height\":1.2,\"studs\":\"all\"," +
            "\"geom\":{\"gen\":\"mesh\",\"mesh\":\"ldraw_brick/3005\"},\"ldraw\":\"3005.dat\",\"ldrawOrigin\":[0,1.2,0],\"era\":\"basic\",\"exclusive\":\"Town\"}]}";
        var db = PartDb.FromJson(basic, ldraw);
        Assert.True(db.TryGet("brick_2x4", out var b));
        Assert.Equal(("brick", "basic", 1949, "Castle"), (b.Group, b.Era, b.Year, b.Series.Single()));
        Assert.Single(b.Studs);
        Assert.Same(b, db.Parts[0]);
        Assert.True(db.TryGet("ld_3005", out var l));
        Assert.Equal(6, l.Studs.Count);
        Assert.Equal(new Vector3(0f, 1.2f, 0f), l.LDrawOrigin);
        Assert.Equal("Town", l.Exclusive);
        Assert.False(l.IsBasic);
        Assert.Empty(db.Warnings);
    }
}
