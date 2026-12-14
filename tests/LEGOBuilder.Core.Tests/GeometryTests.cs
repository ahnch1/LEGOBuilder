using System.Numerics;
using LEGOBuilder.Core.Geometry;

namespace LEGOBuilder.Core.Tests;

public class GeometryTests
{
    [Fact]
    public void Box_IsClosedAndOutward()
    {
        var m = new MeshData();
        BoxStudsGenerator.AddBox(m, Vector3.Zero, new Vector3(2, 1, 3));
        Assert.Equal(12, m.TriangleCount);
        Assert.Equal(6f, m.SignedVolume(), 4);
    }

    [Fact]
    public void AllTriangles_FaceTheirNormals()
    {
        var db = TestData.BasicDb();
        foreach (var part in db.Parts)
        {
            var m = BoxStudsGenerator.ForPart(part, db.Spec);
            for (var t = 0; t < m.Triangles.Count; t += 3)
            {
                var (a, b, c) = (m.Triangles[t], m.Triangles[t + 1], m.Triangles[t + 2]);
                var face = Vector3.Cross(m.Positions[b] - m.Positions[a], m.Positions[c] - m.Positions[a]);
                Assert.True(Vector3.Dot(face, m.Normals[a] + m.Normals[b] + m.Normals[c]) > 0, $"{part.Id} tri {t / 3}");
            }
        }
    }

    [Fact]
    public void Brick2x4_BoundsAndStudCount()
    {
        var db = TestData.BasicDb();
        db.TryGet("brick_2x4", out var part);
        var m = BoxStudsGenerator.ForPart(part, db.Spec, segments: 16);
        var b = m.Bounds();
        Assert.Equal(-0.495f, b.Min.X, 4);   // renderInset 0.005
        Assert.Equal(1.495f, b.Max.X, 4);
        Assert.Equal(3.495f, b.Max.Z, 4);
        Assert.Equal(1.4f, b.Max.Y, 4);
        var studTris = BoxStudsGenerator.Stud(db.Spec, 16).TriangleCount;
        Assert.Equal(12 + 8 * studTris, m.TriangleCount);
        Assert.True(m.SignedVolume() > 0);
    }

    [Fact]
    public void Tile_HasNoStuds()
    {
        var db = TestData.BasicDb();
        db.TryGet("tile_2x2", out var part);
        Assert.Equal(12, BoxStudsGenerator.ForPart(part, db.Spec).TriangleCount);
    }

    [Fact]
    public void Baseplate_TopAtZero()
    {
        var m = BoxStudsGenerator.Baseplate(4, 4, Core.Spec.Default);
        var b = m.Bounds();
        Assert.Equal(-0.2f, b.Min.Y, 4);
        Assert.Equal(0.2f, b.Max.Y, 4);   // 스터드 꼭대기
        Assert.Equal(3.5f, b.Max.X, 4);
    }
}
