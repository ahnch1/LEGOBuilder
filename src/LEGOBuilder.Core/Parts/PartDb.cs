using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Parts;

/// <summary>
/// 부품 DB: 팩 파일(parts_basic.json 등)을 읽어 id → 부품.
/// 여러 팩을 차례로 <see cref="AddPack"/> 할 수 있고, 같은 id 는 뒤 팩이 이김 (경고).
/// </summary>
public sealed class PartDb
{
    readonly Dictionary<string, PartDef> parts = new(StringComparer.Ordinal);
    readonly List<string> packs = new();
    readonly List<string> warnings = new();

    /// <summary>치수 상수 (첫 팩의 constants, 없으면 기본값)</summary>
    public Spec Spec { get; private set; } = Spec.Default;

    public IReadOnlyCollection<PartDef> Parts => parts.Values;
    public IReadOnlyList<string> Packs => packs;
    public IReadOnlyList<string> Warnings => warnings;

    public static PartDb FromJson(string json)
    {
        var db = new PartDb();
        db.AddPack(json);
        return db;
    }

    public bool TryGet(string id, out PartDef part) => parts.TryGetValue(id, out part!);

    public void AddPack(string json)
    {
        var root = JObject.Parse(json);
        var pack = (string?)root["pack"] ?? $"pack{packs.Count + 1}";
        packs.Add(pack);

        if (packs.Count == 1 && root["constants"] is JObject c) Spec = ReadSpec(c);

        if (root["parts"] is not JArray list) { warnings.Add($"{pack}: parts 없음"); return; }
        foreach (var token in list.OfType<JObject>())
        {
            var part = ReadPart(token);
            if (part.Id.Length == 0) { warnings.Add($"{pack}: id 없는 부품"); continue; }
            if (parts.ContainsKey(part.Id)) warnings.Add($"{pack}: id 중복 {part.Id} (뒤 것을 씀)");
            parts[part.Id] = part;
        }
    }

    static PartDef ReadPart(JObject o)
    {
        var studs = new List<(int, int)>();
        if (o["studs"] is JArray arr)
            foreach (var s in arr.OfType<JArray>())
                if (s.Count >= 2) studs.Add(((int)s[0], (int)s[1]));

        return new PartDef
        {
            Id = (string?)o["id"] ?? "",
            Type = (string?)o["type"] ?? "",
            Name = (string?)o["name"] ?? "",
            W = (int?)o["w"] ?? 1,
            D = (int?)o["d"] ?? 1,
            HPlates = (int?)o["hPlates"] ?? 1,
            Height = (float?)o["height"] ?? ((int?)o["hPlates"] ?? 1) * Spec.Default.PlateH,
            Studs = studs,
            LDraw = (string?)o["ldraw"],
        };
    }

    static Spec ReadSpec(JObject c)
    {
        var d = Spec.Default;
        return d with
        {
            PlateH = (float?)c["plateH"] ?? d.PlateH,
            BrickH = (float?)c["brickH"] ?? d.BrickH,
            StudR = (float?)c["studR"] ?? d.StudR,
            StudH = (float?)c["studH"] ?? d.StudH,
            Wall = (float?)c["wall"] ?? d.Wall,
            TopThickness = (float?)c["topThickness"] ?? d.TopThickness,
            RenderInset = (float?)c["renderInset"] ?? d.RenderInset,
        };
    }
}
