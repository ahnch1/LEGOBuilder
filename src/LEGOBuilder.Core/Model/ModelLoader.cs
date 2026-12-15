using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Parts;
using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Model;

/// <summary>
/// 모델 파일 (format "lego-model", 계획서 6-1) 읽기.
/// 모르는 부품 · 색 · 값은 멈추지 않고 경고 후 계속 (모르는 부품 = 1×1 브릭 크기 회색 자리표시).
/// </summary>
public static class ModelLoader
{
    public const string Format = "lego-model";
    public const int Version = 1;

    public static BrickModel Parse(string json, PartDb db)
    {
        var root = JObject.Parse(json);
        var warnings = new List<string>();

        var format = (string?)root["format"];
        if (format != Format) warnings.Add($"format 이 '{format}' (기대: {Format})");
        var version = (int?)root["version"] ?? 0;
        if (version > Version) warnings.Add($"version {version} 은 이 프로그램({Version})보다 새 형식");

        foreach (var pack in (root["packs"] as JArray ?? new JArray()).Select(t => (string?)t))
            if (pack != null && !db.Packs.Contains(pack)) warnings.Add($"팩 '{pack}' 이 없음 (그 팩의 부품은 자리표시)");

        ReadFigures(root["figures"], db, warnings);
        var model = new BrickModel { Name = (string?)root["name"] ?? "", Baseplate = ReadBaseplate(root["baseplate"], warnings) };
        model.Warnings.AddRange(warnings);

        if (root["bricks"] is JArray bricks)
        {
            var index = 0;
            foreach (var token in bricks)
            {
                if (token is JObject o) model.Bricks.Add(ReadBrick(o, index, db, model.Warnings));
                index++;
            }
        }
        return model;
    }

    /// <summary>"figures": { 부품id: 피규어 정의 } → DB 에 없는 피규어만 부품으로 넣음 (부품 패널에는 내놓지 않음)</summary>
    static void ReadFigures(JToken? token, PartDb db, List<string> warnings)
    {
        if (token is not JObject figures) return;
        foreach (var p in figures.Properties())
        {
            if (db.TryGet(p.Name, out _) || p.Value is not JObject def) continue;
            var part = db.FigureFactory?.Invoke(def.ToString(Newtonsoft.Json.Formatting.None));
            if (part == null) { warnings.Add($"피규어 '{p.Name}' 을 만들 수 없음 → 자리표시"); continue; }
            db.AddPart(part with { Id = p.Name, Status = PartDef.Unlisted });
        }
    }

    static Baseplate? ReadBaseplate(JToken? token, List<string> warnings)
    {
        if (token is not JObject o) return null;
        var w = (int?)o["w"] ?? 0;
        var d = (int?)o["d"] ?? 0;
        if (w <= 0 || d <= 0) { warnings.Add("baseplate 크기가 0"); return null; }
        return new Baseplate(w, d, ReadColor(o["c"], 1f, "baseplate", warnings).Main);
    }

    static BrickInstance ReadBrick(JObject o, int index, PartDb db, List<string> warnings)
    {
        var where = $"bricks[{index}]";
        var id = (string?)o["p"] ?? "";
        var placeholder = !db.TryGet(id, out var part);
        if (placeholder)
        {
            warnings.Add($"{where}: 모르는 부품 '{id}' → 자리표시");
            part = new PartDef { Id = id, Type = "placeholder", W = 1, D = 1, HPlates = 3, Height = db.Spec.BrickH };
        }

        var alpha = (float?)o["a"] ?? 1f;
        if (alpha <= 0f || alpha > 1f) { warnings.Add($"{where}: a={alpha} → 1"); alpha = 1f; }
        var (color, slots) = placeholder ? (Palette.Fallback, null) : ReadColor(o["c"], alpha, where, warnings);
        if (slots != null)
            foreach (var slot in slots.Keys.Where(k => !part.ColorSlots.Contains(k)))
                warnings.Add($"{where}: '{id}' 에 없는 색 슬롯 '{slot}'");

        Dictionary<string, float>? joints = null;
        if (o["j"] is JObject j)
        {
            joints = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (var p in j.Properties())
            {
                if (part.Joints.FirstOrDefault(x => x.Id == p.Name) is not { } def) { warnings.Add($"{where}: 없는 관절 '{p.Name}'"); continue; }
                joints[p.Name] = def.Clamp((float?)p.Value ?? def.Default);
            }
        }

        return new BrickInstance(part,
            (float?)o["x"] ?? 0f, (int?)o["y"] ?? 0, (float?)o["z"] ?? 0f, (int?)o["r"] ?? 0, color)
        { IsPlaceholder = placeholder, Slots = slots, Joints = joints };
    }

    /// <summary>"c": 색 이름 · 번호 · hex, 또는 슬롯별 {"body":"red","tire":"black"} (대표 색 = body, 없으면 첫 슬롯)</summary>
    static (LegoColor Main, Dictionary<string, LegoColor>? Slots) ReadColor(JToken? token, float alpha, string where, List<string> warnings)
    {
        if (token is JObject obj)
        {
            var slots = new Dictionary<string, LegoColor>(StringComparer.Ordinal);
            foreach (var p in obj.Properties()) slots[p.Name] = One(p.Value.ToString(), alpha, $"{where}.{p.Name}", warnings);
            if (slots.Count == 0) return (Palette.Fallback, null);
            return (slots.TryGetValue("body", out var body) ? body : slots.Values.First(), slots);
        }
        return (One(token is JValue v ? v.ToString() : null, alpha, where, warnings), null);
    }

    static LegoColor One(string? text, float alpha, string where, List<string> warnings)
    {
        if (!Palette.TryResolve(text, out var color) && text != null) warnings.Add($"{where}: 모르는 색 '{text}'");
        return alpha < 1f ? color.WithAlpha(alpha) : color;
    }
}
