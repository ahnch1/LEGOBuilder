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

    static Baseplate? ReadBaseplate(JToken? token, List<string> warnings)
    {
        if (token is not JObject o) return null;
        var w = (int?)o["w"] ?? 0;
        var d = (int?)o["d"] ?? 0;
        if (w <= 0 || d <= 0) { warnings.Add("baseplate 크기가 0"); return null; }
        return new Baseplate(w, d, ReadColor(o["c"], 1f, "baseplate", warnings));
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
        var color = placeholder ? Palette.Fallback : ReadColor(o["c"], alpha, where, warnings);

        return new BrickInstance(part,
            (float?)o["x"] ?? 0f, (int?)o["y"] ?? 0, (float?)o["z"] ?? 0f, (int?)o["r"] ?? 0, color)
        { IsPlaceholder = placeholder };
    }

    /// <summary>"c": 색 이름 · 번호 · hex. 슬롯별 색 {"body":"red",…} 은 아직 첫 색만 씀 (M6)</summary>
    static LegoColor ReadColor(JToken? token, float alpha, string where, List<string> warnings)
    {
        string? text = token switch
        {
            JValue v => v.ToString(),
            JObject slots => slots.Properties().Select(p => p.Value.ToString()).FirstOrDefault(),
            _ => null,
        };
        if (token is JObject) warnings.Add($"{where}: 슬롯별 색은 아직 첫 색만 사용");
        if (!Palette.TryResolve(text, out var color) && text != null) warnings.Add($"{where}: 모르는 색 '{text}'");
        return alpha < 1f ? color.WithAlpha(alpha) : color;
    }
}
