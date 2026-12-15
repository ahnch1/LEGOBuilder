using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Figures;

/// <summary>
/// 피규어 하나 (lego-figures 의 항목): 이름 · 부위마다 고른 선택지 (부위 id → 선택지 id) · 부위 색 (색 이름 → LDraw 색 이름).
/// 모델에서는 부품 "fig_id" (FigureBuilder.ToPart) 로 놓임.
/// </summary>
public sealed record FigureDef
{
    public const string PartPrefix = "fig_";

    public string Id { get; init; } = "";
    public string Name { get; init; } = "";

    /// <summary>앱에 들어 있는 기본 피규어 (지울 수 없음)</summary>
    public bool Preset { get; init; }

    public IReadOnlyDictionary<string, string> Parts { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, string> Colors { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    public string PartId => PartPrefix + Id;

    public string? Part(string slot) => Parts.TryGetValue(slot, out var p) ? p : null;

    /// <summary>부위 색 (적힌 것이 없으면 기본색)</summary>
    public string Color(string role) => Colors.TryGetValue(role, out var c) ? c : FigureCatalog.DefaultColor(role);

    public FigureDef WithPart(string slot, string option)
    {
        var d = new Dictionary<string, string>(Parts, StringComparer.Ordinal) { [slot] = option };
        return this with { Parts = d };
    }

    public FigureDef WithColor(string role, string color)
    {
        var d = new Dictionary<string, string>(Colors, StringComparer.Ordinal) { [role] = color };
        return this with { Colors = d };
    }

    /// <summary>선택지를 고르고 그 선택지의 기본 색을 부위 색에 씀 (경찰 모자 = 검정 …)</summary>
    public FigureDef Choose(FigureSlot slot, FigureOption option)
    {
        var f = WithPart(slot.Id, option.Id);
        foreach (var c in option.Colors) f = f.WithColor(c.Key, c.Value);
        return f;
    }

    public JObject ToJson()
    {
        var o = new JObject
        {
            ["id"] = Id,
            ["name"] = Name,
            ["parts"] = new JObject(Parts.OrderBy(p => SlotOrder(p.Key)).Select(p => new JProperty(p.Key, p.Value))),
            ["colors"] = new JObject(Colors.OrderBy(c => RoleOrder(c.Key)).Select(c => new JProperty(c.Key, c.Value))),
        };
        return o;
    }

    public static FigureDef FromJson(JObject o, bool preset = false) => new()
    {
        Id = (string?)o["id"] ?? "",
        Name = (string?)o["name"] ?? "",
        Preset = preset,
        Parts = (o["parts"] as JObject)?.Properties().ToDictionary(p => p.Name, p => p.Value.ToString(), StringComparer.Ordinal)
            ?? new Dictionary<string, string>(StringComparer.Ordinal),
        Colors = (o["colors"] as JObject)?.Properties().ToDictionary(p => p.Name, p => p.Value.ToString(), StringComparer.Ordinal)
            ?? new Dictionary<string, string>(StringComparer.Ordinal),
    };

    static int SlotOrder(string slot)
    {
        for (var i = 0; i < FigureCatalog.SlotDefs.Count; i++) if (FigureCatalog.SlotDefs[i].Id == slot) return i;
        return 99;
    }

    static int RoleOrder(string role)
    {
        var i = 0;
        foreach (var r in FigureCatalog.AllRoles) { if (r == role) return i; i++; }
        return 99;
    }
}
