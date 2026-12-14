namespace LEGOBuilder.Core.Colors;

/// <summary>
/// 레고 표준 색 (LDraw LDConfig.ldr, 2026-05-29판의 값). 이름은 소문자 · 밑줄 (예: "light_bluish_grey").
/// 모델 파일의 색: 이 이름, LDraw 번호, 또는 "#RRGGBB".
/// M3 에서 LDConfig 전체를 변환한 colors.json 으로 바꿀 예정.
/// </summary>
public static class Palette
{
    static readonly (int Code, string Name, string Hex, float Alpha)[] Table =
    {
        (15, "white", "#F4F4F4", 1f), (71, "light_bluish_grey", "#969696", 1f), (72, "dark_bluish_grey", "#646464", 1f),
        (0, "black", "#1B2A34", 1f), (4, "red", "#B40000", 1f), (320, "dark_red", "#720012", 1f),
        (25, "orange", "#D67923", 1f), (191, "bright_light_orange", "#FCAC00", 1f), (14, "yellow", "#FAC80A", 1f),
        (27, "lime", "#A5CA18", 1f), (10, "bright_green", "#58AB41", 1f), (2, "green", "#00852B", 1f),
        (288, "dark_green", "#00451A", 1f), (378, "sand_green", "#708E7C", 1f), (3, "dark_turquoise", "#069D9F", 1f),
        (322, "medium_azure", "#68C3E2", 1f), (73, "medium_blue", "#7396C8", 1f), (1, "blue", "#1E5AA8", 1f),
        (272, "dark_blue", "#19325A", 1f), (26, "magenta", "#901F76", 1f), (5, "dark_pink", "#D3359D", 1f),
        (29, "bright_pink", "#FF9ECD", 1f), (19, "tan", "#D7BA8C", 1f), (28, "dark_tan", "#897D62", 1f),
        (70, "reddish_brown", "#5F3109", 1f), (6, "brown", "#543324", 1f), (7, "light_grey", "#8A928D", 1f),
        (8, "dark_grey", "#545955", 1f),
        (47, "trans_clear", "#FCFCFC", 128 / 255f), (36, "trans_red", "#C91A09", 128 / 255f),
        (46, "trans_yellow", "#F5CD2F", 128 / 255f), (34, "trans_green", "#237841", 128 / 255f),
        (43, "trans_light_blue", "#AEE9EF", 128 / 255f),
    };

    static readonly Dictionary<string, LegoColor> ByName = new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<int, LegoColor> ByCode = new();

    static Palette()
    {
        foreach (var (code, name, hex, alpha) in Table)
        {
            LegoColor.TryParseHex(hex, out var c);
            var color = c with { Name = name, Code = code, A = alpha };
            ByName[name] = color;
            ByCode[code] = color;
        }
    }

    /// <summary>표준 색 목록 (표에 적은 순서)</summary>
    public static IEnumerable<LegoColor> All => Table.Select(t => ByCode[t.Code]);

    /// <summary>색을 찾지 못했을 때 쓰는 색</summary>
    public static LegoColor Fallback => ByName["light_bluish_grey"];

    /// <summary>이름("Light Bluish Grey" · "light-bluish-grey" 도 됨), LDraw 번호, "#RRGGBB[AA]"</summary>
    public static bool TryResolve(string? text, out LegoColor color)
    {
        color = Fallback;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text!.Trim();
        if (LegoColor.TryParseHex(s, out color)) return true;
        if (int.TryParse(s, out var code) && ByCode.TryGetValue(code, out color)) return true;
        var key = s.Replace(' ', '_').Replace('-', '_');
        if (ByName.TryGetValue(key, out color)) return true;
        color = Fallback;
        return false;
    }
}
