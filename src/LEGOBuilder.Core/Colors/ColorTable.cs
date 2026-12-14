using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Colors;

/// <summary>
/// 색상표: 이름 · LDraw 번호로 찾기, 팔레트 분류 (자주 쓰는 색 · 반투명 · 금속/펄 · 기타).
/// 파일 형식 "lego-colors" (colors.json, tools 의 colors 명령이 LDConfig.ldr 에서 만듦).
/// </summary>
public sealed class ColorTable
{
    public const string Format = "lego-colors";

    readonly List<LegoColor> all;
    readonly Dictionary<string, LegoColor> byName = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<int, LegoColor> byCode = new();

    /// <summary>원본 (예: "LDConfig.ldr 2026-05-29")</summary>
    public string Source { get; }
    public IReadOnlyList<LegoColor> All => all;

    /// <summary>팔레트 첫 화면의 자주 쓰는 색 (표에 있는 것만, 적은 순서)</summary>
    public IReadOnlyList<LegoColor> Common { get; }

    public ColorTable(IEnumerable<LegoColor> colors, IEnumerable<int>? commonCodes = null, string source = "")
    {
        all = new List<LegoColor>();
        foreach (var c in colors)
        {
            if (byCode.ContainsKey(c.Code)) continue;
            all.Add(c);
            byCode[c.Code] = c;
            if (!byName.ContainsKey(c.Name)) byName[c.Name] = c;
        }
        Source = source;
        Common = (commonCodes ?? Array.Empty<int>()).Where(byCode.ContainsKey).Select(k => byCode[k]).ToList();
    }

    public bool TryGet(int code, out LegoColor color) => byCode.TryGetValue(code, out color);
    public bool TryGet(string name, out LegoColor color) => byName.TryGetValue(name, out color);

    /// <summary>재질별 색 (팔레트 분류용)</summary>
    public IEnumerable<LegoColor> WithFinish(params ColorFinish[] finishes) => all.Where(c => finishes.Contains(c.Finish));

    public static ColorTable FromJson(string json)
    {
        var root = JObject.Parse(json);
        var colors = new List<LegoColor>();
        foreach (var o in (root["colors"] as JArray ?? new JArray()).OfType<JObject>())
        {
            if (!LegoColor.TryParseHex((string?)o["hex"] ?? "", out var c)) continue;
            var finish = Enum.TryParse<ColorFinish>((string?)o["finish"] ?? "", true, out var f) ? f : ColorFinish.Solid;
            colors.Add(c with { Name = (string?)o["name"] ?? "", Code = (int?)o["code"] ?? -1, A = ((int?)o["alpha"] ?? 255) / 255f, Finish = finish });
        }
        var common = (root["common"] as JArray)?.Select(t => (int)t) ?? Enumerable.Empty<int>();
        return new ColorTable(colors, common, (string?)root["source"] ?? "");
    }

    public string ToJson(string attribution = "")
    {
        var root = new JObject
        {
            ["format"] = Format,
            ["version"] = 1,
            ["source"] = Source,
            ["attribution"] = attribution,
            ["common"] = new JArray(Common.Select(c => c.Code)),
            ["colors"] = new JArray(all.Select(c =>
            {
                var o = new JObject { ["code"] = c.Code, ["name"] = c.Name, ["hex"] = c.ToHex() };
                if (c.IsTransparent) o["alpha"] = (int)Math.Round(c.A * 255);
                if (c.Finish != ColorFinish.Solid) o["finish"] = c.Finish.ToString().ToLowerInvariant();
                return o;
            })),
        };
        return root.ToString(Formatting.Indented);
    }
}
