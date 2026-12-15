using System.Numerics;
using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Geometry;

/// <summary>
/// box_studs 생성기 (LOD0): 직사각형 본체 + 윗면 스터드(원기둥, 옆면 + 윗면).
/// 같은 (부품, LOD) 의 메시는 한 번만 만들어 인스턴싱으로 그린다.
/// </summary>
public static class BoxStudsGenerator
{
    public const int DefaultSegments = 16;

    /// <summary>DB 부품의 메시: 본체 x∈[−0.5, W−0.5], z∈[−0.5, D−0.5], y∈[0, Height] (renderInset 만큼 안쪽)</summary>
    public static MeshData ForPart(PartDef part, Spec spec, int segments = DefaultSegments)
    {
        var mesh = new MeshData();
        var inset = spec.RenderInset;
        AddBox(mesh, new Vector3(-0.5f + inset, 0f, -0.5f + inset),
                     new Vector3(part.W - 0.5f - inset, part.Height, part.D - 0.5f - inset));
        var stud = Stud(spec, segments);
        foreach (var (i, j) in part.Studs) mesh.Append(stud, new Vector3(i, part.Height, j));
        return mesh;
    }

    /// <summary>스터드 없는 본체만 (가려진 스터드 제거용: 보이는 스터드는 <see cref="Stud"/> 를 따로 그림)</summary>
    public static MeshData Body(PartDef part, Spec spec)
    {
        var mesh = new MeshData();
        var inset = spec.RenderInset;
        AddBox(mesh, new Vector3(-0.5f + inset, 0f, -0.5f + inset), new Vector3(part.W - 0.5f - inset, part.Height, part.D - 0.5f - inset));
        return mesh;
    }

    /// <summary>바닥판: W×D 모든 칸에 스터드, 윗면이 y = 0 (본체는 y∈[−BaseplateH, 0])</summary>
    public static MeshData Baseplate(int w, int d, Spec spec, int segments = DefaultSegments)
    {
        var mesh = new MeshData();
        AddBox(mesh, new Vector3(-0.5f, -spec.BaseplateH, -0.5f), new Vector3(w - 0.5f, 0f, d - 0.5f));
        var stud = Stud(spec, segments);
        for (var i = 0; i < w; i++)
            for (var j = 0; j < d; j++)
                mesh.Append(stud, new Vector3(i, 0f, j));
        return mesh;
    }

    /// <summary>축 정렬 상자 6면 (면마다 정점을 따로 둬서 모서리가 각지게 보임)</summary>
    public static void AddBox(MeshData mesh, Vector3 min, Vector3 max)
    {
        var (x0, y0, z0, x1, y1, z1) = (min.X, min.Y, min.Z, max.X, max.Y, max.Z);
        mesh.AddQuad(new(x0, y1, z0), new(x1, y1, z0), new(x1, y1, z1), new(x0, y1, z1), Vector3.UnitY);   // 위
        mesh.AddQuad(new(x0, y0, z0), new(x1, y0, z0), new(x1, y0, z1), new(x0, y0, z1), -Vector3.UnitY);  // 아래
        mesh.AddQuad(new(x1, y0, z0), new(x1, y1, z0), new(x1, y1, z1), new(x1, y0, z1), Vector3.UnitX);   // +x
        mesh.AddQuad(new(x0, y0, z0), new(x0, y1, z0), new(x0, y1, z1), new(x0, y0, z1), -Vector3.UnitX);  // −x
        mesh.AddQuad(new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1), Vector3.UnitZ);   // +z
        mesh.AddQuad(new(x0, y0, z0), new(x1, y0, z0), new(x1, y1, z0), new(x0, y1, z0), -Vector3.UnitZ);  // −z
    }

    /// <summary>스터드 하나 (중심 (0,0,0) 에 바닥, 위로 StudH). 아랫면은 본체 윗면에 가려 만들지 않음</summary>
    public static MeshData Stud(Spec spec, int segments = DefaultSegments)
    {
        var mesh = new MeshData();
        var (r, h) = (spec.StudR, spec.StudH);
        var ring = new Vector3[segments + 1];
        for (var s = 0; s <= segments; s++)
        {
            var a = 2f * MathF.PI * s / segments;
            ring[s] = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a));
        }

        // 옆면: 부드러운 노멀 (정점마다 바깥 방향)
        var side = mesh.VertexCount;
        for (var s = 0; s <= segments; s++)
        {
            mesh.AddVertex(ring[s] * r, ring[s]);
            mesh.AddVertex(ring[s] * r + new Vector3(0, h, 0), ring[s]);
        }
        for (var s = 0; s < segments; s++)
        {
            var (b0, t0, b1, t1) = (side + 2 * s, side + 2 * s + 1, side + 2 * s + 2, side + 2 * s + 3);
            mesh.AddTriangle(b0, t0, t1);
            mesh.AddTriangle(b0, t1, b1);
        }

        // 윗면: 부채꼴
        var center = mesh.AddVertex(new Vector3(0, h, 0), Vector3.UnitY);
        var cap = mesh.VertexCount;
        for (var s = 0; s <= segments; s++) mesh.AddVertex(ring[s] * r + new Vector3(0, h, 0), Vector3.UnitY);
        for (var s = 0; s < segments; s++) mesh.AddTriangle(center, cap + s, cap + s + 1);
        return mesh;
    }
}
