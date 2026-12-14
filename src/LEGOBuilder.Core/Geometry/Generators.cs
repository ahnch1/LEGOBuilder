using System.Numerics;
using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Geometry;

/// <summary>생성기가 받는 것: 지오메트리 정의 · 부품 · 규격 · 메시 모음</summary>
public readonly record struct GenContext(GeomDef Geom, PartDef Part, Spec Spec, MeshLibrary? Meshes);

/// <summary>
/// 지오메트리 생성기 레지스트리 (계획서 6-3 ②): 이름 → 함수. 새 생성기는 Register 한 줄.
/// 기본: box_studs(본체 상자, 스터드는 PartGeometry 가 붙임) · box · profile_extrude · cylinder · mesh · composite.
/// 생성기가 없거나 실패하면 null → PartGeometry 가 부품 크기 상자로 대신함 (경고).
/// </summary>
public static class GeometryRegistry
{
    static readonly Dictionary<string, Func<GenContext, MeshData?>> generators = new(StringComparer.Ordinal)
    {
        ["box_studs"] = c => Box(new Vector3(-0.5f, 0f, -0.5f) + Inset(c), new Vector3(c.Part.W - 0.5f, c.Part.Height, c.Part.D - 0.5f) - Inset(c)),
        ["box"] = c => Box(c.Geom.Min, c.Geom.Max),
        ["profile_extrude"] = c => ProfileExtrude(c.Geom.Profile, c.Geom.XRange.X + c.Spec.RenderInset, c.Geom.XRange.Y - c.Spec.RenderInset),
        ["cylinder"] = c => Cylinder(c.Geom.Center, c.Geom.Axis, c.Geom.Radius, c.Geom.Length, 24),
        ["mesh"] = c => c.Geom.Mesh != null && c.Meshes != null && c.Meshes.TryGet(c.Geom.Mesh, out var m) ? m : null,
        ["composite"] = Composite,
    };

    public static void Register(string name, Func<GenContext, MeshData?> generator) => generators[name] = generator;
    public static bool Has(string name) => generators.ContainsKey(name);

    public static MeshData? Generate(GenContext c) => generators.TryGetValue(c.Geom.Gen, out var g) ? g(c) : null;

    static Vector3 Inset(GenContext c) => new(c.Spec.RenderInset, 0f, c.Spec.RenderInset);

    public static MeshData Box(Vector3 min, Vector3 max)
    {
        var m = new MeshData();
        BoxStudsGenerator.AddBox(m, min, max);
        return m;
    }

    static MeshData? Composite(GenContext c)
    {
        var mesh = new MeshData();
        foreach (var child in c.Geom.Children)
        {
            var part = Generate(c with { Geom = child });
            if (part == null) return null;
            mesh.Append(part, Vector3.Zero);
        }
        return mesh;
    }

    /// <summary>
    /// 측면 윤곽 (z, y) 다각형을 x ∈ [x0, x1] 로 압출 (슬로프: 경사면 · 앞 립 · 뒤 수직면).
    /// 옆 뚜껑은 귀 자르기로 삼각형화 (오목한 윤곽도 됨), 둘레는 변마다 평평한 사각형.
    /// </summary>
    public static MeshData ProfileExtrude(IReadOnlyList<Vector2> profile, float x0, float x1)
    {
        var mesh = new MeshData();
        if (profile.Count < 3) return mesh;
        var area = 0f;
        for (var i = 0; i < profile.Count; i++)
        {
            var (a, b) = (profile[i], profile[(i + 1) % profile.Count]);
            area += a.X * b.Y - b.X * a.Y;
        }
        // 윤곽 평면 (z, y) 에서 반시계(area > 0)면 변의 바깥 노멀 = (dy, −dz) … 를 3D 로: (0, −dz, dy)
        var sign = area > 0 ? 1f : -1f;
        for (var i = 0; i < profile.Count; i++)
        {
            var (a, b) = (profile[i], profile[(i + 1) % profile.Count]);
            var d = b - a;
            if (d.LengthSquared() < 1e-10f) continue;
            var n = Vector3.Normalize(new Vector3(0f, -d.X, d.Y) * sign);
            mesh.AddQuad(new Vector3(x0, a.Y, a.X), new Vector3(x1, a.Y, a.X), new Vector3(x1, b.Y, b.X), new Vector3(x0, b.Y, b.X), n);
        }
        foreach (var (x, n) in new[] { (x0, -Vector3.UnitX), (x1, Vector3.UnitX) })
        {
            var start = mesh.VertexCount;
            foreach (var p in profile) mesh.AddVertex(new Vector3(x, p.Y, p.X), n);
            foreach (var (a, b, c) in Polygon.Triangulate(profile)) mesh.AddTriangle(start + a, start + b, start + c);
        }
        return mesh;
    }

    /// <summary>원기둥 (옆면 + 양 끝 뚜껑). Center = 가운데, Axis 방향으로 Length</summary>
    public static MeshData Cylinder(Vector3 center, Vector3 axis, float radius, float length, int segments)
    {
        var mesh = new MeshData();
        if (radius <= 0f || length <= 0f) return mesh;
        var ax = Vector3.Normalize(axis);
        var u = Vector3.Normalize(Vector3.Cross(ax, MathF.Abs(ax.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
        var v = Vector3.Cross(ax, u);
        var (bottom, top) = (center - ax * (length / 2f), center + ax * (length / 2f));
        var side = mesh.VertexCount;
        for (var s = 0; s <= segments; s++)
        {
            var a = 2f * MathF.PI * s / segments;
            var dir = u * MathF.Cos(a) + v * MathF.Sin(a);
            mesh.AddVertex(bottom + dir * radius, dir);
            mesh.AddVertex(top + dir * radius, dir);
        }
        for (var s = 0; s < segments; s++)
        {
            var (b0, t0, b1, t1) = (side + 2 * s, side + 2 * s + 1, side + 2 * s + 2, side + 2 * s + 3);
            mesh.AddTriangle(b0, t0, t1);
            mesh.AddTriangle(b0, t1, b1);
        }
        foreach (var (p, n) in new[] { (bottom, -ax), (top, ax) })
        {
            var c = mesh.AddVertex(p, n);
            var ring = mesh.VertexCount;
            for (var s = 0; s <= segments; s++)
            {
                var a = 2f * MathF.PI * s / segments;
                mesh.AddVertex(p + (u * MathF.Cos(a) + v * MathF.Sin(a)) * radius, n);
            }
            for (var s = 0; s < segments; s++) mesh.AddTriangle(c, ring + s, ring + s + 1);
        }
        return mesh;
    }
}

/// <summary>단순 다각형 삼각형화 (귀 자르기, O(n²) — 윤곽은 점 몇 개뿐)</summary>
public static class Polygon
{
    public static List<(int, int, int)> Triangulate(IReadOnlyList<Vector2> pts)
    {
        var result = new List<(int, int, int)>();
        var idx = Enumerable.Range(0, pts.Count).ToList();
        var area = 0f;
        for (var i = 0; i < pts.Count; i++) area += Cross(pts[i], pts[(i + 1) % pts.Count]);
        var ccw = area > 0;
        var guard = 0;
        while (idx.Count > 3 && guard++ < 1000)
        {
            var clipped = false;
            for (var k = 0; k < idx.Count; k++)
            {
                var (ia, ib, ic) = (idx[(k + idx.Count - 1) % idx.Count], idx[k], idx[(k + 1) % idx.Count]);
                var (a, b, c) = (pts[ia], pts[ib], pts[ic]);
                var turn = Cross(b - a, c - b);
                if (ccw ? turn <= 1e-9f : turn >= -1e-9f) continue; // 오목한 꼭짓점
                if (idx.Any(j => j != ia && j != ib && j != ic && Inside(pts[j], a, b, c))) continue;
                result.Add((ia, ib, ic));
                idx.RemoveAt(k);
                clipped = true;
                break;
            }
            if (!clipped) break; // 이상한 윤곽: 남은 것은 부채꼴로
        }
        for (var k = 1; k + 1 < idx.Count; k++) result.Add((idx[0], idx[k], idx[k + 1]));
        return result;
    }

    static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        var (d1, d2, d3) = (Cross(b - a, p - a), Cross(c - b, p - b), Cross(a - c, p - c));
        var neg = d1 < 0 || d2 < 0 || d3 < 0;
        var pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }
}
