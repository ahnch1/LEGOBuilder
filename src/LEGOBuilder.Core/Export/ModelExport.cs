using System.Numerics;
using System.Text;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Geometry;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Export;

/// <summary>
/// 모델 → 3D 파일 (M8): glTF 2.0 (.gltf, 버퍼를 data URI 로 넣은 파일 하나, 색마다 재질) · STL (바이너리, 색 없음, 3D 프린트용).
/// 블록 모양은 화면과 같음 (PartGeometry 조각 × 관절 자세 × 블록 위치).
/// 좌표: 앱은 Unity 와 같은 좌수계 (y 위) →
///   glTF 우수계 y 위: (x, y, −z), 단위 m (스터드 간격 8 mm)
///   STL 우수계 z 위: (x, z, y), 단위 mm
/// 둘 다 거울상이 되므로 삼각형 순서를 뒤집어 앞면(반시계)을 유지.
/// </summary>
public static class ModelExport
{
    /// <summary>스터드 간격 (실물 mm)</summary>
    public const float StudMm = 8f;

    /// <summary>색 하나의 삼각형 묶음 (월드 좌표, 앱 좌표계)</summary>
    public sealed class Group
    {
        public LegoColor Color { get; init; }
        public MeshData Mesh { get; } = new();
    }

    /// <summary>모델의 모든 블록 (+ 바닥판) 을 색별로 모음</summary>
    public static List<Group> Collect(BrickModel model, Spec spec, MeshLibrary? meshes, bool baseplate = true, ICollection<string>? warnings = null)
    {
        var groups = new Dictionary<LegoColor, Group>();
        var cache = new Dictionary<string, IReadOnlyList<PartPiece>>(StringComparer.Ordinal);
        Group For(LegoColor c) => groups.TryGetValue(c, out var g) ? g : groups[c] = new Group { Color = c };

        if (baseplate && model.Baseplate is { } bp)
            For(bp.Color).Mesh.Append(BoxStudsGenerator.Baseplate(bp.W, bp.D, spec), Vector3.Zero);

        foreach (var b in model.Bricks)
        {
            if (!cache.TryGetValue(b.Part.Id, out var pieces))
                cache[b.Part.Id] = pieces = PartGeometry.Build(b.Part, spec, meshes, warnings);
            var pose = b.Part.Joints.Count > 0 ? JointPose.BodyTransforms(b.Part, b.Joints) : null;
            var brick = Matrix4x4.CreateRotationY(b.AngleDeg * MathF.PI / 180f) * Matrix4x4.CreateTranslation(b.Pivot(spec));
            foreach (var piece in pieces)
            {
                var body = pose != null && pose.TryGetValue(piece.Body, out var m) ? m : Matrix4x4.Identity;
                var world = Matrix4x4.CreateTranslation(piece.At) * body * brick;
                Append(For(b.SlotColor(piece.Slot)).Mesh, piece.Mesh, world);
            }
        }
        return groups.Values.Where(g => g.Mesh.TriangleCount > 0).ToList();
    }

    /// <summary>조각 메시를 world 행렬(행 벡터)로 옮겨 붙임. CreateRotationY 는 Placement.RotateY (Unity Euler) 와 같은 방향</summary>
    static void Append(MeshData into, MeshData mesh, Matrix4x4 world)
    {
        var start = into.VertexCount;
        for (var i = 0; i < mesh.VertexCount; i++)
            into.AddVertex(Vector3.Transform(mesh.Positions[i], world), Vector3.Normalize(Vector3.TransformNormal(mesh.Normals[i], world)));
        for (var t = 0; t < mesh.Triangles.Count; t += 3)
            into.AddTriangle(start + mesh.Triangles[t], start + mesh.Triangles[t + 1], start + mesh.Triangles[t + 2]);
    }

    // ---- STL ----

    public static byte[] ToStl(IReadOnlyList<Group> groups, string name)
    {
        var count = groups.Sum(g => g.Mesh.TriangleCount);
        using var ms = new MemoryStream(84 + count * 50);
        using var w = new BinaryWriter(ms);
        var header = new byte[80];
        Encoding.ASCII.GetBytes(("LEGOBuilder " + name).PadRight(80).Substring(0, 80)).CopyTo(header, 0);
        w.Write(header);
        w.Write((uint)count);
        foreach (var g in groups)
        {
            var m = g.Mesh;
            for (var t = 0; t < m.Triangles.Count; t += 3)
            {
                // 거울상 → 순서 뒤집기 (a, c, b)
                var (a, b, c) = (Stl(m.Positions[m.Triangles[t]]), Stl(m.Positions[m.Triangles[t + 2]]), Stl(m.Positions[m.Triangles[t + 1]]));
                var n = Vector3.Cross(b - a, c - a);
                n = n.LengthSquared() > 0f ? Vector3.Normalize(n) : Vector3.Zero;
                foreach (var v in new[] { n, a, b, c }) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
                w.Write((ushort)0);
            }
        }
        w.Flush();
        return ms.ToArray();
    }

    static Vector3 Stl(Vector3 p) => new(p.X * StudMm, p.Z * StudMm, p.Y * StudMm);

    // ---- glTF ----

    public static string ToGltf(IReadOnlyList<Group> groups, string name)
    {
        const float scale = StudMm / 1000f;
        var buffer = new MemoryStream();
        var bw = new BinaryWriter(buffer);
        var views = new JArray();
        var accessors = new JArray();
        var materials = new JArray();
        var primitives = new JArray();

        foreach (var g in groups)
        {
            var m = g.Mesh;
            var posOffset = (int)buffer.Length;
            var min = new Vector3(float.MaxValue);
            var max = new Vector3(float.MinValue);
            foreach (var p in m.Positions)
            {
                var q = new Vector3(p.X, p.Y, -p.Z) * scale;
                min = Vector3.Min(min, q);
                max = Vector3.Max(max, q);
                bw.Write(q.X); bw.Write(q.Y); bw.Write(q.Z);
            }
            var nrmOffset = (int)buffer.Length;
            foreach (var n in m.Normals) { bw.Write(n.X); bw.Write(n.Y); bw.Write(-n.Z); }
            var idxOffset = (int)buffer.Length;
            for (var t = 0; t < m.Triangles.Count; t += 3)
            {
                bw.Write((uint)m.Triangles[t]); bw.Write((uint)m.Triangles[t + 2]); bw.Write((uint)m.Triangles[t + 1]);
            }
            var vc = m.VertexCount;
            var v0 = views.Count;
            views.Add(new JObject { ["buffer"] = 0, ["byteOffset"] = posOffset, ["byteLength"] = vc * 12, ["target"] = 34962 });
            views.Add(new JObject { ["buffer"] = 0, ["byteOffset"] = nrmOffset, ["byteLength"] = vc * 12, ["target"] = 34962 });
            views.Add(new JObject { ["buffer"] = 0, ["byteOffset"] = idxOffset, ["byteLength"] = m.Triangles.Count * 4, ["target"] = 34963 });
            var a0 = accessors.Count;
            accessors.Add(new JObject { ["bufferView"] = v0, ["componentType"] = 5126, ["count"] = vc, ["type"] = "VEC3",
                ["min"] = new JArray(min.X, min.Y, min.Z), ["max"] = new JArray(max.X, max.Y, max.Z) });
            accessors.Add(new JObject { ["bufferView"] = v0 + 1, ["componentType"] = 5126, ["count"] = vc, ["type"] = "VEC3" });
            accessors.Add(new JObject { ["bufferView"] = v0 + 2, ["componentType"] = 5125, ["count"] = m.Triangles.Count, ["type"] = "SCALAR" });
            materials.Add(Material(g.Color));
            primitives.Add(new JObject
            {
                ["attributes"] = new JObject { ["POSITION"] = a0, ["NORMAL"] = a0 + 1 },
                ["indices"] = a0 + 2,
                ["material"] = materials.Count - 1,
            });
        }
        bw.Flush();
        var root = new JObject
        {
            ["asset"] = new JObject { ["version"] = "2.0", ["generator"] = AppInfo.Title },
            ["scene"] = 0,
            ["scenes"] = new JArray(new JObject { ["name"] = name, ["nodes"] = new JArray(0) }),
            ["nodes"] = new JArray(new JObject { ["name"] = name, ["mesh"] = 0 }),
            ["meshes"] = new JArray(new JObject { ["name"] = name, ["primitives"] = primitives }),
            ["materials"] = materials,
            ["accessors"] = accessors,
            ["bufferViews"] = views,
            ["buffers"] = new JArray(new JObject
            {
                ["byteLength"] = buffer.Length,
                ["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(buffer.ToArray()),
            }),
        };
        return root.ToString(Newtonsoft.Json.Formatting.None);
    }

    static JObject Material(LegoColor c)
    {
        var (metal, rough) = c.Finish switch
        {
            ColorFinish.Chrome => (1f, 0.1f),
            ColorFinish.Metal => (0.8f, 0.35f),
            ColorFinish.Pearl => (0.4f, 0.3f),
            ColorFinish.Rubber => (0f, 0.9f),
            _ => (0f, 0.35f),
        };
        var mat = new JObject
        {
            ["name"] = c.Name,
            ["pbrMetallicRoughness"] = new JObject
            {
                ["baseColorFactor"] = new JArray(Linear(c.R), Linear(c.G), Linear(c.B), c.A),
                ["metallicFactor"] = metal,
                ["roughnessFactor"] = rough,
            },
        };
        if (c.A < 1f) mat["alphaMode"] = "BLEND";
        return mat;
    }

    /// <summary>sRGB → 선형 (glTF baseColorFactor 는 선형)</summary>
    static float Linear(float s) => s <= 0.04045f ? s / 12.92f : MathF.Pow((s + 0.055f) / 1.055f, 2.4f);
}
