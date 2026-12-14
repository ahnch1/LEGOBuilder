using System.Numerics;
using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Geometry;

/// <summary>
/// 부품 메시 한 조각: 어느 본체에 붙는지 · 어느 색 슬롯인지 · 메시 · 본체 안 위치 (At).
/// 렌더러는 (부품, 조각 번호, 색) 마다 인스턴싱하고 행렬 = 블록 × 본체 자세(관절) × At 이동.
/// Fallback = 생성기 · 메시가 없어서 부품 크기 상자로 대신한 조각.
/// </summary>
public sealed record PartPiece(string Body, string Slot, MeshData Mesh, Vector3 At, bool Fallback);

/// <summary>부품 → 조각 목록 (계획서 6-3: 본체마다 지오메트리 + 메시들 + 스터드)</summary>
public static class PartGeometry
{
    public static IReadOnlyList<PartPiece> Build(PartDef part, Spec spec, MeshLibrary? meshes, ICollection<string>? warnings = null)
    {
        if (part.IsBasic)
            return new[] { new PartPiece(PartDef.MainBody, SlotOf(part), BoxStudsGenerator.ForPart(part, spec), Vector3.Zero, false) };

        var pieces = new List<PartPiece>();
        var stud = BoxStudsGenerator.Stud(spec);
        foreach (var body in part.AllBodies)
        {
            if (body.Geom != null || body.Studs.Count > 0)
            {
                MeshData? mesh = null;
                if (body.Geom != null)
                {
                    mesh = GeometryRegistry.Generate(new GenContext(body.Geom, part, spec, meshes));
                    if (mesh == null) warnings?.Add($"{part.Id}/{body.Id}: 생성기 '{body.Geom.Gen}'{(body.Geom.Mesh != null ? $" (메시 {body.Geom.Mesh})" : "")} 없음 → 상자");
                }
                var fallback = body.Geom != null && mesh == null;
                var combined = new MeshData();
                if (mesh != null) combined.Append(mesh, Vector3.Zero);
                else if (fallback) combined.Append(FallbackBox(part, spec), Vector3.Zero);
                foreach (var (i, j) in body.Studs) combined.Append(stud, new Vector3(i, part.Height, j));
                pieces.Add(new PartPiece(body.Id, body.Slot, combined, Vector3.Zero, fallback));
            }
            foreach (var m in body.Meshes)
            {
                if (meshes != null && meshes.TryGet(m.Mesh, out var data))
                    pieces.Add(new PartPiece(body.Id, m.Slot, data, m.At, false));
                else
                {
                    warnings?.Add($"{part.Id}/{body.Id}: 메시 '{m.Mesh}' 없음 → 상자");
                    pieces.Add(new PartPiece(body.Id, m.Slot, GeometryRegistry.Box(new Vector3(-0.3f), new Vector3(0.3f)), m.At, true));
                }
            }
        }
        if (pieces.Count == 0) pieces.Add(new PartPiece(PartDef.MainBody, SlotOf(part), FallbackBox(part, spec), Vector3.Zero, true));
        return pieces;
    }

    static string SlotOf(PartDef part) => part.ColorSlots.Count > 0 ? part.ColorSlots[0] : "body";

    static MeshData FallbackBox(PartDef part, Spec spec) => GeometryRegistry.Box(
        new Vector3(-0.5f + spec.RenderInset, 0f, -0.5f + spec.RenderInset),
        new Vector3(part.W - 0.5f - spec.RenderInset, part.Height, part.D - 0.5f - spec.RenderInset));
}

/// <summary>
/// 관절 상태 → 본체별 변환 (계획서 6-3 ④, M7). 부모 본체 기준으로 자식을 Origin 을 지나는 Axis 둘레로 각도만큼 돌림.
/// System.Numerics 행렬 (행 벡터: v' = v × M). 각도 생략 = 관절의 Default.
/// </summary>
public static class JointPose
{
    /// <param name="spin">감상용 움직이기 (M7): 무한 회전 관절(바퀴 · 턴테이블)에 더할 각도. 저장 데이터와는 무관</param>
    public static Dictionary<string, Matrix4x4> BodyTransforms(PartDef part, IReadOnlyDictionary<string, float>? angles, float spin = 0f)
    {
        var result = new Dictionary<string, Matrix4x4>(StringComparer.Ordinal);
        foreach (var b in part.AllBodies) result[b.Id] = Matrix4x4.Identity;
        // 부모가 먼저 정해지도록 관절을 몇 번 훑음 (관절 수가 적어 충분)
        for (var pass = 0; pass < part.Joints.Count; pass++)
            foreach (var j in part.Joints)
            {
                if (!result.TryGetValue(j.Parent, out var parent) || !result.ContainsKey(j.Child)) continue;
                var deg = j.Clamp(angles != null && angles.TryGetValue(j.Id, out var a) ? a : j.Default) + (j.IsContinuous ? spin : 0f);
                result[j.Child] = Local(j, deg) * parent;
            }
        return result;
    }

    /// <summary>관절 하나의 자식 변환 (부모 좌표계): Origin 으로 옮겨 돌리고 되돌림</summary>
    public static Matrix4x4 Local(JointDef j, float deg)
    {
        if (deg == 0f || j.Axis.LengthSquared() < 1e-8f) return Matrix4x4.Identity;
        var rot = Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(j.Axis), deg * MathF.PI / 180f);
        return Matrix4x4.CreateTranslation(-j.Origin) * rot * Matrix4x4.CreateTranslation(j.Origin);
    }
}
