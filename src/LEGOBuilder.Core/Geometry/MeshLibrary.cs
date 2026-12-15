using System.Numerics;
using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Geometry;

/// <summary>
/// 삼각형 메시 모음 (format "lego-meshes", meshes_special.json: LDraw 부품을 변환한 실물 모양).
/// 파일: 이름 → { v: [[x,y,z]…], f: [[a,b,c]…] } (좌수계, 시계 방향 = 앞면). 스터드는 빠져 있음 (엔진이 붙임).
/// 노멀: 면 노멀을 꺾임각 <see cref="CreaseDeg"/> 안의 이웃 면끼리만 평균 (원기둥은 매끈하게, 모서리는 각지게).
/// </summary>
public sealed class MeshLibrary
{
    public const string Format = "lego-meshes";
    public const float CreaseDeg = 35f;

    readonly Dictionary<string, MeshData> meshes = new(StringComparer.Ordinal);

    public string Source { get; private set; } = "";
    public IReadOnlyCollection<string> Names => meshes.Keys;

    /// <summary>
    /// 묶음 파일 읽기 (앱이 정함): 묶음 이름 → 바이트 (없으면 null). "묶음/메시" 이름을 처음 찾을 때 그 묶음을 열고
    /// 메시 하나만 풀어 노멀을 만들어 둠 (LDraw 부품 수천 개를 시작할 때 다 풀지 않음).
    /// </summary>
    public Func<string, byte[]?>? PackLoader { get; set; }

    readonly Dictionary<string, MeshPack?> packs = new(StringComparer.Ordinal);

    /// <summary>풀어 둔 메시 수 (묶음에서 꺼낸 것 포함)</summary>
    public int LoadedCount => meshes.Count;

    /// <summary>묶음에서 꺼낸 메시를 내려놓음 (다시 찾으면 다시 풂). 파일에서 읽은 메시는 그대로</summary>
    public void Forget(string name)
    {
        if (name.IndexOf('/') > 0) meshes.Remove(name);
    }

    public bool TryGet(string name, out MeshData mesh)
    {
        if (meshes.TryGetValue(name, out mesh!)) return true;
        var slash = name.IndexOf('/');
        if (slash <= 0 || PackLoader == null) return false;
        var packName = name.Substring(0, slash);
        if (!packs.TryGetValue(packName, out var pack))
        {
            var bytes = PackLoader(packName);
            packs[packName] = pack = bytes != null ? MeshPack.Read(bytes) : null;
        }
        if (pack == null || !pack.TryRead(name.Substring(slash + 1), out var v, out var f)) return false;
        meshes[name] = mesh = Build(v, f);
        return true;
    }

    public static MeshLibrary FromJson(string json)
    {
        var lib = new MeshLibrary();
        lib.Add(json);
        return lib;
    }

    public void Add(string json)
    {
        var root = JObject.Parse(json);
        Source = (string?)root["source"] ?? Source;
        if (root["meshes"] is not JObject list) return;
        foreach (var p in list.Properties())
        {
            if (p.Value is not JObject m) continue;
            var v = (m["v"] as JArray ?? new JArray()).Select(t => new Vector3((float)t[0]!, (float)t[1]!, (float)t[2]!)).ToList();
            var f = (m["f"] as JArray ?? new JArray()).Select(t => ((int)t[0]!, (int)t[1]!, (int)t[2]!)).ToList();
            meshes[p.Name] = Build(v, f);
        }
    }

    /// <summary>정점 · 면 목록 → 노멀 있는 MeshData (꺾임각 기준으로 정점을 나눔)</summary>
    public static MeshData Build(IReadOnlyList<Vector3> v, IReadOnlyList<(int A, int B, int C)> faces)
    {
        var normals = new Vector3[faces.Count];
        var incident = new List<int>[v.Count];
        for (var i = 0; i < v.Count; i++) incident[i] = new List<int>();
        for (var f = 0; f < faces.Count; f++)
        {
            var (a, b, c) = faces[f];
            var n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            normals[f] = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.UnitY;
            incident[a].Add(f);
            incident[b].Add(f);
            incident[c].Add(f);
        }

        var cos = MathF.Cos(CreaseDeg * MathF.PI / 180f);
        var mesh = new MeshData();
        var cache = new Dictionary<(int Vertex, Vector3 Normal), int>();
        foreach (var (f, face) in faces.Select((x, i) => (i, x)))
        {
            var idx = new int[3];
            var corners = new[] { face.A, face.B, face.C };
            for (var k = 0; k < 3; k++)
            {
                var vi = corners[k];
                var sum = Vector3.Zero;
                foreach (var g in incident[vi])
                    if (Vector3.Dot(normals[g], normals[f]) >= cos) sum += normals[g];
                var n = sum.LengthSquared() > 1e-12f ? Vector3.Normalize(sum) : normals[f];
                var key = (vi, Round(n));
                if (!cache.TryGetValue(key, out var index)) cache[key] = index = mesh.AddVertex(v[vi], n);
                idx[k] = index;
            }
            // 파일의 감김 순서 그대로 (AddTriangle 의 자동 뒤집기를 거치지 않음)
            mesh.Triangles.Add(idx[0]);
            mesh.Triangles.Add(idx[1]);
            mesh.Triangles.Add(idx[2]);
        }
        return mesh;
    }

    static Vector3 Round(Vector3 n) => new(MathF.Round(n.X, 3), MathF.Round(n.Y, 3), MathF.Round(n.Z, 3));
}
