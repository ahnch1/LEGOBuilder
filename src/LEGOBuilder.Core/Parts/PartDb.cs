using System.Numerics;
using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Parts;

/// <summary>
/// 부품 DB: 팩 파일(parts_basic.json · parts_special.json …)을 읽어 id → 부품 (계획서 6-3 ①).
/// 여러 팩을 차례로 <see cref="AddPack"/> 할 수 있고, 같은 id 는 뒤 팩이 이김 (경고). requires 의 팩이 먼저 없으면 경고.
/// </summary>
public sealed class PartDb
{
    readonly Dictionary<string, PartDef> parts = new(StringComparer.Ordinal);
    readonly List<PartDef> order = new();
    readonly List<string> packs = new();
    readonly List<string> warnings = new();
    readonly Dictionary<string, string> attributions = new();

    /// <summary>치수 상수 (첫 팩의 constants, 없으면 기본값)</summary>
    public Spec Spec { get; private set; } = Spec.Default;

    /// <summary>부품 (팩 · 파일 순서)</summary>
    public IReadOnlyList<PartDef> Parts => order;
    public IReadOnlyList<string> Packs => packs;
    public IReadOnlyList<string> Warnings => warnings;

    /// <summary>팩 → 저작자 표시 (크레딧 화면용)</summary>
    public IReadOnlyDictionary<string, string> Attributions => attributions;

    public static PartDb FromJson(params string[] packJsons)
    {
        var db = new PartDb();
        foreach (var json in packJsons) db.AddPack(json);
        return db;
    }

    public bool TryGet(string id, out PartDef part) => parts.TryGetValue(id, out part!);

    /// <summary>
    /// 앱이 만든 부품 넣기 · 바꾸기 (갤러리 피규어). 같은 id 가 있으면 그 자리에서 바꿈.
    /// </summary>
    public void AddPart(PartDef part)
    {
        if (parts.TryGetValue(part.Id, out var old)) order[order.IndexOf(old)] = part;
        else order.Add(part);
        parts[part.Id] = part;
    }

    /// <summary>모델 파일에 함께 저장된 피규어 정의 (JSON) → 부품. 앱이 정함 (없으면 모델의 피규어는 자리표시)</summary>
    public Func<string, PartDef?>? FigureFactory { get; set; }

    public void AddPack(string json)
    {
        var root = JObject.Parse(json);
        var pack = (string?)root["pack"] ?? $"pack{packs.Count + 1}";
        foreach (var req in (root["requires"] as JArray ?? new JArray()).Select(t => (string?)t))
            if (req != null && !packs.Contains(req)) warnings.Add($"{pack}: 필요한 팩 '{req}' 이 먼저 없음");
        packs.Add(pack);
        if ((string?)root["attribution"] is { Length: > 0 } attr) attributions[pack] = attr;

        if (packs.Count == 1 && root["constants"] is JObject c) Spec = ReadSpec(c);

        if (root["parts"] is not JArray list) { warnings.Add($"{pack}: parts 없음"); return; }
        foreach (var token in list.OfType<JObject>())
        {
            if ((bool?)token["patch"] == true) { Patch(token, pack); continue; }
            var part = ReadPart(token, pack, Spec);
            if (part.Id.Length == 0) { warnings.Add($"{pack}: id 없는 부품"); continue; }
            if (parts.TryGetValue(part.Id, out var old))
            {
                warnings.Add($"{pack}: id 중복 {part.Id} (뒤 것을 씀)");
                order.Remove(old);
            }
            parts[part.Id] = part;
            order.Add(part);
        }
    }

    /// <summary>"patch": true 항목 = 앞 팩의 같은 id 부품에 분류 정보만 덧씀 (모양은 그대로)</summary>
    void Patch(JObject o, string pack)
    {
        var id = (string?)o["id"] ?? "";
        if (!parts.TryGetValue(id, out var old)) { warnings.Add($"{pack}: 덧쓸 부품 {id} 없음"); return; }
        var updated = old with
        {
            Group = (string?)o["group"] ?? old.Group,
            Era = (string?)o["era"] ?? old.Era,
            Year = (int?)o["year"] ?? old.Year,
            Series = (o["series"] as JArray)?.Select(t => (string)t!).ToList() ?? old.Series,
            Exclusive = (string?)o["exclusive"] ?? old.Exclusive,
        };
        parts[id] = updated;
        order[order.IndexOf(old)] = updated;
    }

    static PartDef ReadPart(JObject o, string pack, Spec spec)
    {
        var hPlates = (int?)o["hPlates"] ?? 1;
        var bodies = (o["bodies"] as JArray)?.OfType<JObject>().Select(ReadBody).ToList() ?? new List<BodyDef>();
        var (w, d) = ((int?)o["w"] ?? 1, (int?)o["d"] ?? 1);
        return new PartDef
        {
            Id = (string?)o["id"] ?? "",
            Type = (string?)o["type"] ?? "",
            Family = (string?)o["family"] ?? "",
            Pack = (string?)o["pack"] ?? pack,
            Name = (string?)o["name"] ?? "",
            W = w,
            D = d,
            HPlates = hPlates,
            Height = (float?)o["height"] ?? hPlates * spec.PlateH,
            Studs = (string?)(o["studs"] as JValue) == "all" ? AllCells(w, d) : Cells(o["studs"]),
            Sockets = Cells(o["sockets"]),
            Geom = o["geom"] is JObject g ? ReadGeom(g) : null,
            Bodies = bodies,
            Joints = (o["joints"] as JArray)?.OfType<JObject>().Select(ReadJoint).ToList() ?? new List<JointDef>(),
            Collision = (o["collision"] as JArray)?.OfType<JObject>().Select(ReadCollision).ToList() ?? new List<CollisionShape>(),
            ColorSlots = (o["colorSlots"] as JArray)?.Select(t => (string)t!).ToList() ?? new List<string>(),
            LDraw = (string?)o["ldraw"],
            Status = (string?)o["status"] ?? "",
            Group = (string?)o["group"] ?? "",
            Era = (string?)o["era"] ?? "",
            Year = (int?)o["year"] ?? 0,
            Series = (o["series"] as JArray)?.Select(t => (string)t!).ToList() ?? new List<string>(),
            Exclusive = (string?)o["exclusive"],
            LDrawOrigin = o["ldrawOrigin"] is JArray ? Vec3(o["ldrawOrigin"]) : null,
        };
    }

    static List<(int, int)> AllCells(int w, int d)
    {
        var list = new List<(int, int)>(w * d);
        for (var i = 0; i < w; i++)
            for (var j = 0; j < d; j++) list.Add((i, j));
        return list;
    }

    static BodyDef ReadBody(JObject o) => new(
        (string?)o["id"] ?? PartDef.MainBody,
        o["geom"] is JObject g ? ReadGeom(g) : null,
        (o["meshes"] as JArray)?.OfType<JObject>()
            .Select(m => new MeshRef((string?)m["mesh"] ?? "", (string?)m["slot"] ?? "body", Vec3(m["at"]))).ToList()
            ?? new List<MeshRef>(),
        Cells(o["studs"]), Cells(o["sockets"]),
        (string?)o["colorSlot"] ?? "body");

    static GeomDef ReadGeom(JObject g)
    {
        var range = Vec2(g["xRange"]);
        return new GeomDef
        {
            Gen = (string?)g["gen"] ?? "box_studs",
            Profile = (g["profile"] as JArray)?.Select(p => Vec2(p)).ToList() ?? new List<Vector2>(),
            XRange = range,
            Mesh = (string?)g["mesh"],
            Min = Vec3(g["min"]),
            Max = Vec3(g["max"]),
            Center = Vec3(g["center"]),
            Axis = g["axis"] != null ? Vec3(g["axis"]) : Vector3.UnitY,
            Radius = (float?)g["radius"] ?? 0f,
            Length = (float?)g["length"] ?? 0f,
            Children = (g["parts"] as JArray)?.OfType<JObject>().Select(ReadGeom).ToList() ?? new List<GeomDef>(),
        };
    }

    static JointDef ReadJoint(JObject j)
    {
        var range = j["range"] is JArray r && r.Count >= 2 ? new Vector2((float)r[0], (float)r[1]) : new Vector2(-180f, 180f);
        return new JointDef((string?)j["id"] ?? "", (string?)j["type"] ?? "revolute", (string?)j["parent"] ?? "",
            (string?)j["child"] ?? "", Vec3(j["origin"]), Vec3(j["axis"]), range.X, range.Y, (float?)j["default"] ?? 0f);
    }

    static CollisionShape ReadCollision(JObject c) => new(
        (string?)c["shape"] ?? "box", Vec3(c["min"]), Vec3(c["max"]), (string?)c["body"], (bool?)c["ignoreForStacking"] ?? false);

    static List<(int, int)> Cells(JToken? token)
    {
        var list = new List<(int, int)>();
        if (token is JArray arr)
            foreach (var s in arr.OfType<JArray>())
                if (s.Count >= 2) list.Add(((int)s[0], (int)s[1]));
        return list;
    }

    static Vector2 Vec2(JToken? t) => t is JArray a && a.Count >= 2 ? new Vector2((float)a[0], (float)a[1]) : Vector2.Zero;
    static Vector3 Vec3(JToken? t) => t is JArray a && a.Count >= 3 ? new Vector3((float)a[0], (float)a[1], (float)a[2]) : Vector3.Zero;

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
