using System.Numerics;
using LEGOBuilder.Core.Model;

namespace LEGOBuilder.Core.Geometry;

/// <summary>
/// 엔진과 무관한 삼각형 메시 (Unity Mesh 로 그대로 옮김).
/// 좌표: y 위, Unity 와 같은 좌수계. 앞면 = cross(b − a, c − a) 가 바깥을 향하는 쪽 (Unity 의 시계 방향 앞면)
/// </summary>
public sealed class MeshData
{
    public List<Vector3> Positions { get; } = new();
    public List<Vector3> Normals { get; } = new();
    public List<int> Triangles { get; } = new();

    public int VertexCount => Positions.Count;
    public int TriangleCount => Triangles.Count / 3;

    public Bounds3 Bounds()
    {
        var b = Bounds3.Empty;
        foreach (var p in Positions) b = b.Encapsulate(p);
        return b;
    }

    /// <summary>평평한 사각형 (p0→p1→p2→p3 는 둘레 순서, 방향은 normal 에 맞춰 자동으로 뒤집음)</summary>
    public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal)
    {
        if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) < 0) (p1, p3) = (p3, p1);
        var i = AddVertex(p0, normal);
        AddVertex(p1, normal);
        AddVertex(p2, normal);
        AddVertex(p3, normal);
        AddTriangle(i, i + 1, i + 2);
        AddTriangle(i, i + 2, i + 3);
    }

    public int AddVertex(Vector3 p, Vector3 n)
    {
        Positions.Add(p);
        Normals.Add(n);
        return Positions.Count - 1;
    }

    /// <summary>삼각형 하나. 앞면 방향 = 세 정점 노멀의 평균 쪽 (반대면 뒤집음)</summary>
    public void AddTriangle(int a, int b, int c)
    {
        var face = Vector3.Cross(Positions[b] - Positions[a], Positions[c] - Positions[a]);
        var want = Normals[a] + Normals[b] + Normals[c];
        if (Vector3.Dot(face, want) < 0) (b, c) = (c, b);
        Triangles.Add(a);
        Triangles.Add(b);
        Triangles.Add(c);
    }

    /// <summary>다른 메시를 offset 만큼 옮겨 붙임</summary>
    public void Append(MeshData other, Vector3 offset)
    {
        var start = Positions.Count;
        for (var i = 0; i < other.Positions.Count; i++)
        {
            Positions.Add(other.Positions[i] + offset);
            Normals.Add(other.Normals[i]);
        }
        foreach (var t in other.Triangles) Triangles.Add(start + t);
    }

    /// <summary>부호 있는 부피 (닫힌 메시에서 앞면이 바깥이면 양수). 면 방향 검사용</summary>
    public float SignedVolume()
    {
        var v = 0f;
        for (var t = 0; t < Triangles.Count; t += 3)
        {
            var (a, b, c) = (Positions[Triangles[t]], Positions[Triangles[t + 1]], Positions[Triangles[t + 2]]);
            v += Vector3.Dot(a, Vector3.Cross(b, c));
        }
        return v / 6f;
    }
}
