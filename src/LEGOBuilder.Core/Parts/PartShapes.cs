using System.Numerics;

namespace LEGOBuilder.Core.Parts;

/// <summary>
/// 지오메트리 정의 (계획서 6-3 ②, parts_*.json 의 "geom"). Gen = 생성기 이름 (GeometryRegistry).
///   box_studs: 기본 블록 · box: Min~Max 상자 · profile_extrude: (z, y) 윤곽을 x 로 XRange 만큼 압출 (슬로프)
///   cylinder: Center · Axis · Radius · Length · mesh: meshes_*.json 의 Mesh · composite: Children 묶음
/// </summary>
public sealed record GeomDef
{
    public string Gen { get; init; } = "box_studs";
    public IReadOnlyList<Vector2> Profile { get; init; } = Array.Empty<Vector2>(); // (z, y)
    public Vector2 XRange { get; init; }
    public string? Mesh { get; init; }
    public Vector3 Min { get; init; }
    public Vector3 Max { get; init; }
    public Vector3 Center { get; init; }
    public Vector3 Axis { get; init; } = Vector3.UnitY;
    public float Radius { get; init; }
    public float Length { get; init; }
    public IReadOnlyList<GeomDef> Children { get; init; } = Array.Empty<GeomDef>();
}

/// <summary>본체에 붙는 메시 하나 (바퀴 = 림 + 타이어처럼 슬롯이 다른 여러 메시), At = 놓을 위치</summary>
public sealed record MeshRef(string Mesh, string Slot, Vector3 At);

/// <summary>
/// 본체 (계획서 6-3 ④): 관절로 움직이는 단위. 지오메트리 · 메시들 · 스터드/소켓 · 색 슬롯.
/// 관절 없는 부품은 본체 하나 ("main").
/// </summary>
public sealed record BodyDef(string Id, GeomDef? Geom, IReadOnlyList<MeshRef> Meshes,
    IReadOnlyList<(int I, int J)> Studs, IReadOnlyList<(int I, int J)> Sockets, string Slot);

/// <summary>관절: revolute (Min~Max 도) · continuous (무한) · fixed. Parent 본체 기준으로 Child 를 Origin 을 지나는 Axis 둘레로 돌림</summary>
public sealed record JointDef(string Id, string Type, string Parent, string Child, Vector3 Origin, Vector3 Axis,
    float Min, float Max, float Default)
{
    public bool IsContinuous => Type == "continuous";
    public bool IsFixed => Type == "fixed";

    /// <summary>범위 안으로 (continuous 는 −180~180 으로 감음)</summary>
    public float Clamp(float deg) => IsFixed ? Default
        : IsContinuous ? ((deg % 360f) + 540f) % 360f - 180f
        : Math.Max(Min, Math.Min(Max, deg));
}

/// <summary>충돌 도형 (1차: 부품 바운딩 상자로 보수적 판정, 계획서 6-3 ⑤)</summary>
public sealed record CollisionShape(string Shape, Vector3 Min, Vector3 Max, string? Body, bool IgnoreForStacking);
