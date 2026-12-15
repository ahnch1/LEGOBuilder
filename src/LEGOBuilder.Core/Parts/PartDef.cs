namespace LEGOBuilder.Core.Parts;

/// <summary>
/// 부품 하나 (parts_*.json 의 parts 항목).
/// 로컬 좌표: 원점 = 기준 스터드 (0,0) 중심, 본체 x∈[−0.5, W−0.5], z∈[−0.5, D−0.5], y∈[0, Height]
/// 기본 블록(brick · plate · tile)은 Geom 없음 = box_studs. 특수 부품(M6)은 Geom 또는 Bodies + Joints.
/// </summary>
public sealed record PartDef
{
    public string Id { get; init; } = "";
    public string Type { get; init; } = "";       // brick · plate · tile · special · ldraw · figure · placeholder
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

    /// <summary>슬롯의 기본 색 (피규어: 부위 색 · 무늬 색). 블록에 슬롯 색이 없으면 이 색, 이것도 없으면 블록 색</summary>
    public IReadOnlyDictionary<string, Colors.LegoColor>? SlotDefaults { get; init; }

    /// <summary>피규어 부품이면 그 정의 (lego-figures 의 항목 하나, JSON 한 줄). 모델 파일에 함께 저장해 갤러리 없이도 열 수 있게 함</summary>
    public string? Figure { get; init; }

    /// <summary>Status 값: 부품 패널에 내놓지 않음 (갤러리에서 지운 피규어 · 모델 파일에만 있던 피규어)</summary>
    public const string Unlisted = "unlisted";

    // ---- 분류 (data/ldraw_taxonomy.json → parts_ldraw.json, doc/Lego_Category.md) ----

    /// <summary>앱 묶음 (PartGroups: brick · slope · plate · tile · technic …). 비면 Type · Family 로 정함 (PartCatalog.GroupOf)</summary>
    public string Group { get; init; } = "";
    /// <summary>시대: basic · transition · specialized · modern · unknown (비면 모름)</summary>
    public string Era { get; init; } = "";
    /// <summary>처음 나온 해 (Rebrickable 세트 기준, 0 = 모름)</summary>
    public int Year { get; init; }
    /// <summary>나온 클래식 시리즈 (1999년까지): Castle · Pirates · Space · Town</summary>
    public IReadOnlyList<string> Series { get; init; } = Array.Empty<string>();
    /// <summary>한 대분류 테마 전용이면 그 테마 이름 (80% 이상)</summary>
    public string? Exclusive { get; init; }
    /// <summary>LDraw 부품 원점의 로컬 위치 (모델 .ldr 가져오기 · 내보내기). null = 본체 윗면 가운데 (기본 블록 규약)</summary>
    public System.Numerics.Vector3? LDrawOrigin { get; init; }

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
