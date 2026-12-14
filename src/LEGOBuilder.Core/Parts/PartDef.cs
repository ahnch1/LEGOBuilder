namespace LEGOBuilder.Core.Parts;

/// <summary>
/// 부품 하나 (parts_*.json 의 parts 항목).
/// 로컬 좌표: 원점 = 기준 스터드 (0,0) 중심, 본체 x∈[−0.5, W−0.5], z∈[−0.5, D−0.5], y∈[0, Height]
/// 기본 블록(brick · plate · tile)은 Geom 없음 = box_studs. 특수 부품(M6)은 Geom 또는 Bodies + Joints.
/// </summary>
public sealed record PartDef
{
    public string Id { get; init; } = "";
    public string Type { get; init; } = "";       // brick · plate · tile · special · placeholder
    public string Family { get; init; } = "";     // slope · inverted_slope · hinge · turntable · wheel · pole …
    public string Pack { get; init; } = "";
    public string Name { get; init; } = "";
    public int W { get; init; }                     // x 방향 칸 수 (회전 전)
    public int D { get; init; }                     // z 방향 칸 수 (회전 전)
    public int HPlates { get; init; }               // 높이 (플레이트 단위)
    public float Height { get; init; }              // 높이 (월드 단위)
    public IReadOnlyList<(int I, int J)> Studs { get; init; } = Array.Empty<(int, int)>();
    public IReadOnlyList<(int I, int J)> Sockets { get; init; } = Array.Empty<(int, int)>();
    public GeomDef? Geom { get; init; }
    public IReadOnlyList<BodyDef> Bodies { get; init; } = Array.Empty<BodyDef>();
    public IReadOnlyList<JointDef> Joints { get; init; } = Array.Empty<JointDef>();
    public IReadOnlyList<CollisionShape> Collision { get; init; } = Array.Empty<CollisionShape>();
    public IReadOnlyList<string> ColorSlots { get; init; } = Array.Empty<string>();
    public string? LDraw { get; init; }
    public string Status { get; init; } = "";

    public const string MainBody = "main";

    /// <summary>기본 블록 (box_studs 한 덩어리)</summary>
    public bool IsBasic => Bodies.Count == 0 && (Geom == null || Geom.Gen == "box_studs");

    /// <summary>본체 목록 (관절 없는 부품은 Geom · Studs · Sockets 로 만든 "main" 하나)</summary>
    public IReadOnlyList<BodyDef> AllBodies => Bodies.Count > 0 ? Bodies : new[]
    {
        new BodyDef(MainBody, Geom, Array.Empty<MeshRef>(), Studs, Sockets, ColorSlots.Count > 0 ? ColorSlots[0] : "body"),
    };

    /// <summary>모든 본체의 스터드 (쌓기 판정 · 표시용)</summary>
    public IEnumerable<(int I, int J)> AllStuds => Bodies.Count > 0 ? Bodies.SelectMany(b => b.Studs) : Studs;

    /// <summary>스터드 꼭대기까지 포함한 높이</summary>
    public float TopWithStuds(Spec spec) => AllStuds.Any() ? Height + spec.StudH : Height;
}
