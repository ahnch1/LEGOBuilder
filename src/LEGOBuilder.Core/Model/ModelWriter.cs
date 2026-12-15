using LEGOBuilder.Core.Colors;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Model;

/// <summary>
/// 모델 파일 (format "lego-model", 계획서 6-1) 쓰기. <see cref="ModelLoader"/> 의 반대.
/// 저장값만 씀: p · x · y · z · r · c (색 이름 또는 hex) · a (색 본래 투명도와 다를 때만). x · z 는 정수면 정수, 아니면 소수 4자리.
/// </summary>
public static class ModelWriter
{
    public static string ToJson(BrickModel model)
    {
        var root = new JObject
        {
            ["format"] = ModelLoader.Format,
            ["version"] = ModelLoader.Version,
            ["name"] = model.Name,
        };
        var packs = model.Bricks.Where(b => !b.IsPlaceholder && b.Part.Pack.Length > 0).Select(b => b.Part.Pack).Distinct().ToList();
        if (packs.Count > 0) root["packs"] = new JArray(packs);
        if (model.Baseplate is { } bp)
            root["baseplate"] = new JObject { ["w"] = bp.W, ["d"] = bp.D, ["c"] = bp.Color.FileName };
        // 피규어: 정의를 함께 저장 (갤러리에 없는 컴퓨터에서도 열림)
        var figures = model.Bricks.Where(b => !b.IsPlaceholder && b.Part.Figure != null).GroupBy(b => b.Part.Id).ToList();
        if (figures.Count > 0)
            root["figures"] = new JObject(figures.Select(g => new JProperty(g.Key, JObject.Parse(g.First().Part.Figure!))));
        root["bricks"] = new JArray(model.Bricks.Select(Brick));
        return Compact(root);
    }

    static JObject Brick(BrickInstance b)
    {
        var o = new JObject
        {
            ["p"] = b.Part.Id,
            ["x"] = Coord(b.X),
            ["y"] = b.Y,
            ["z"] = Coord(b.Z),
            ["r"] = Placement.Mod8(b.R),
            ["c"] = b.Slots is { Count: > 0 } slots
                ? new JObject(slots.Select(s => new JProperty(s.Key, s.Value.FileName)))
                : b.Color.FileName,
        };
        // a: 표준 색 본래의 투명도 (trans_* = 128/255) 와 같으면 생략
        var own = b.Color.Code >= 0 && Palette.Current.TryGet(b.Color.Code, out var std) ? std.A : 1f;
        if (Math.Abs(b.Color.A - own) > 0.002f) o["a"] = Math.Round(b.Color.A, 3);
        if (b.Joints is { Count: > 0 } joints)
            o["j"] = new JObject(joints.Select(j => new JProperty(j.Key, Math.Round(j.Value, 2))));
        return o;
    }

    static JToken Coord(float v)
    {
        var rounded = Math.Round(v);
        return Math.Abs(v - rounded) < 1e-4 ? new JValue((long)rounded) : new JValue(Math.Round((double)v, 4));
    }

    /// <summary>블록 한 개 = 한 줄 (사람이 읽고 diff 하기 쉽게)</summary>
    static string Compact(JObject root)
    {
        var bricks = (JArray)root["bricks"]!;
        root.Remove("bricks");
        var head = root.ToString(Formatting.Indented);
        var lines = bricks.OfType<JObject>().Select(b => "    { " + string.Join(", ",
            b.Properties().Select(p => $"{JsonConvert.ToString(p.Name)}: {p.Value.ToString(Formatting.None)}")) + " }");
        var body = bricks.Count == 0 ? "[]" : "[\n" + string.Join(",\n", lines) + "\n  ]";
        return head.Substring(0, head.Length - 1).TrimEnd() + ",\n  \"bricks\": " + body + "\n}\n";
    }
}
