using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Figures;

/// <summary>피규어 조각 메시 하나: Role 이 있으면 그 부위 색 (피규어마다 고름), 없으면 LDraw 색 Color 로 고정 (얼굴 · 옷 무늬)</summary>
public sealed record FigurePiece(string Mesh, string? Role, int Color)
{
    /// <summary>부품 색 슬롯 이름: 부위 이름, 고정 색이면 "c번호"</summary>
    public string Slot => Role ?? $"c{Color}";
}

/// <summary>부위 선택지 하나 (머리 모양 · 얼굴 · 상체 무늬 …): 메시 조각들 · 맨 위 높이 · 고를 때 쓰는 부위 기본 색</summary>
public sealed record FigureOption(string Id, string Name, float Top, IReadOnlyList<FigurePiece> Pieces, IReadOnlyDictionary<string, string> Colors)
{
    public bool IsEmpty => Pieces.Count == 0;
}

/// <summary>부위 (갤러리 왼쪽의 한 줄): 머리 · 얼굴 · 상체 · 하체 · 왼손 · 오른손. Roles = 이 부위에서 고르는 색 (상체 = 몸통 · 팔 · 손)</summary>
public sealed record FigureSlot(string Id, string Label, IReadOnlyList<string> Roles, IReadOnlyList<FigureOption> Options)
{
    public int IndexOf(string? optionId)
    {
        for (var i = 0; i < Options.Count; i++) if (Options[i].Id == optionId) return i;
        return -1;
    }

    /// <summary>id 로 찾기, 없으면 첫 선택지</summary>
    public FigureOption Find(string? optionId) => IndexOf(optionId) is var i and >= 0 ? Options[i] : Options[0];
}

/// <summary>
/// 피규어 부품 목록 (format "lego-figure-parts", Resources/Figures/figure_parts.json, 도구 figure-pack 이 data/figure_options.json 으로 만듦).
/// 메시는 LDraw 미니피규어 부품을 표준 조립 위치에 놓고 변환한 것 (LDraw/ldraw_minifig.bytes): 피규어 로컬 좌표 그대로라 조각 위치는 모두 0.
/// 피규어 로컬 좌표: 발바닥 y = 0, 두 다리 구멍 = 스터드 (0, 0) · (1, 0) → 2×1 칸, 앞 = −z.
/// </summary>
public sealed class FigureCatalog
{
    public const string Format = "lego-figure-parts";

    /// <summary>부위 순서 (doc/Figure gallery.md 3.1: 머리 · 얼굴 · 상체 · 하체 · 왼손 · 오른손)</summary>
    public static readonly IReadOnlyList<(string Id, string Label, string[] Roles)> SlotDefs = new[]
    {
        ("hair", "머리", new[] { "hair" }),
        ("face", "얼굴", new[] { "head" }),
        ("torso", "상체", new[] { "torso", "arms", "hands" }),
        ("legs", "하체", new[] { "hips", "legs" }),
        ("left", "왼손", new[] { "left" }),
        ("right", "오른손", new[] { "right" }),
    };

    /// <summary>부위 색의 기본값 (클래식 미니피규어: 노란 피부 · 빨간 상의 · 파란 바지)</summary>
    static readonly Dictionary<string, string> DefaultColors = new(StringComparer.Ordinal)
    {
        ["hair"] = "reddish_brown", ["head"] = "yellow", ["torso"] = "red", ["arms"] = "red", ["hands"] = "yellow",
        ["hips"] = "blue", ["legs"] = "blue", ["left"] = "light_bluish_grey", ["right"] = "light_bluish_grey",
    };

    static readonly Dictionary<string, string> RoleLabels = new(StringComparer.Ordinal)
    {
        ["hair"] = "머리 · 모자", ["head"] = "피부", ["torso"] = "몸통", ["arms"] = "팔", ["hands"] = "손",
        ["hips"] = "엉덩이", ["legs"] = "다리", ["left"] = "왼손 물건", ["right"] = "오른손 물건",
    };

    public IReadOnlyList<FigureSlot> Slots { get; }
    public string Attribution { get; }

    FigureCatalog(IReadOnlyList<FigureSlot> slots, string attribution) => (Slots, Attribution) = (slots, attribution);

    public FigureSlot Slot(string id) => Slots.First(s => s.Id == id);

    /// <summary>조합 가능한 수 (부위별 선택지 수의 곱)</summary>
    public long Combinations => Slots.Aggregate(1L, (n, s) => n * Math.Max(1, s.Options.Count));

    public static string DefaultColor(string role) => DefaultColors.TryGetValue(role, out var c) ? c : "light_bluish_grey";

    public static string RoleLabel(string role) => RoleLabels.TryGetValue(role, out var l) ? l : role;

    /// <summary>모든 부위 색 이름 (SlotDefs 순서)</summary>
    public static IEnumerable<string> AllRoles => SlotDefs.SelectMany(s => s.Roles);

    public static FigureCatalog FromJson(string json)
    {
        var root = JObject.Parse(json);
        var slots = root["slots"] as JObject ?? new JObject();
        var list = new List<FigureSlot>();
        foreach (var (id, label, roles) in SlotDefs)
        {
            var options = (slots[id] as JArray ?? new JArray()).OfType<JObject>().Select(ReadOption).ToList();
            if (options.Count == 0) options.Add(new FigureOption("none", "없음", 0f, Array.Empty<FigurePiece>(), new Dictionary<string, string>()));
            list.Add(new FigureSlot(id, label, roles, options));
        }
        return new FigureCatalog(list, (string?)root["attribution"] ?? "");
    }

    static FigureOption ReadOption(JObject o) => new(
        (string?)o["id"] ?? "",
        (string?)o["name"] ?? (string?)o["id"] ?? "",
        (float?)o["top"] ?? 0f,
        (o["pieces"] as JArray ?? new JArray()).OfType<JObject>()
            .Select(p => new FigurePiece((string?)p["mesh"] ?? "", (string?)p["role"], (int?)p["color"] ?? 16)).ToList(),
        (o["colors"] as JObject)?.Properties().ToDictionary(p => p.Name, p => p.Value.ToString(), StringComparer.Ordinal)
            ?? new Dictionary<string, string>(StringComparer.Ordinal));

    /// <summary>파일 쓰기 (도구 figure-pack): 선택지 한 줄에 하나</summary>
    public static string ToJson(IEnumerable<(string Slot, FigureOption Option)> options, string attribution)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("{\n  \"format\": \"").Append(Format).Append("\",\n  \"version\": 1,\n");
        sb.Append("  \"attribution\": ").Append(Newtonsoft.Json.JsonConvert.ToString(attribution)).Append(",\n");
        sb.Append("  \"note\": \"LEGOBuilder.Tools figure-pack 로 만든 파일 (손으로 고치지 않음, 고칠 곳은 data/figure_options.json). 메시 = Resources/Parts/LDraw/ldraw_minifig.bytes\",\n");
        sb.Append("  \"slots\": {\n");
        var groups = options.GroupBy(o => o.Slot).ToList();
        for (var g = 0; g < groups.Count; g++)
        {
            sb.Append("    \"").Append(groups[g].Key).Append("\": [\n");
            var items = groups[g].ToList();
            for (var i = 0; i < items.Count; i++)
            {
                var o = items[i].Option;
                var json = new JObject
                {
                    ["id"] = o.Id,
                    ["name"] = o.Name,
                    ["top"] = Math.Round(o.Top, 3),
                    ["pieces"] = new JArray(o.Pieces.Select(p => p.Role != null
                        ? new JObject { ["mesh"] = p.Mesh, ["role"] = p.Role }
                        : new JObject { ["mesh"] = p.Mesh, ["color"] = p.Color })),
                };
                if (o.Colors.Count > 0) json["colors"] = new JObject(o.Colors.Select(c => new JProperty(c.Key, c.Value)));
                sb.Append("      ").Append(json.ToString(Newtonsoft.Json.Formatting.None)).Append(i + 1 < items.Count ? ",\n" : "\n");
            }
            sb.Append("    ]").Append(g + 1 < groups.Count ? ",\n" : "\n");
        }
        sb.Append("  }\n}\n");
        return sb.ToString();
    }
}
