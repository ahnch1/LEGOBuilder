namespace LEGOBuilder.Core.Colors;

/// <summary>
/// 지금 쓰는 색상표 (앱 전체 하나). 시작은 내장 표(자주 쓰는 33색), 앱이 colors.json (LDConfig 전체) 을 읽으면 <see cref="Install"/> 로 바꿈.
/// 모델 파일의 색: 이름, LDraw 번호, 또는 "#RRGGBB[AA]".
/// </summary>
public static class Palette
{
    /// <summary>자주 쓰는 색 (LDraw 번호, 팔레트 첫 화면 순서)</summary>
    public static readonly int[] CommonCodes =
    {
        15, 71, 72, 0, 4, 320, 25, 191, 14, 27, 10, 2, 288, 378, 3, 322, 73, 1, 272, 26, 5, 29, 19, 28, 70, 6, 7, 8,
        47, 36, 46, 34, 43,
    };

    static readonly (int Code, string Name, string Hex, float Alpha)[] Builtin =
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

    public static ColorTable BuiltinTable { get; } = new(Builtin.Select(t =>
    {
        LegoColor.TryParseHex(t.Hex, out var c);
        return c with { Name = t.Name, Code = t.Code, A = t.Alpha, Finish = t.Alpha < 1f ? ColorFinish.Transparent : ColorFinish.Solid };
    }), CommonCodes, "builtin");

    public static ColorTable Current { get; private set; } = BuiltinTable;

    /// <summary>색상표 바꾸기 (자주 쓰는 색이 없으면 내장 목록을 씀)</summary>
    public static void Install(ColorTable table) =>
        Current = table.Common.Count > 0 ? table : new ColorTable(table.All, CommonCodes, table.Source);

    /// <summary>모든 색 (표 순서)</summary>
    public static IEnumerable<LegoColor> All => Current.All;

    /// <summary>자주 쓰는 색</summary>
    public static IReadOnlyList<LegoColor> Common => Current.Common;

    /// <summary>색을 찾지 못했을 때 쓰는 색</summary>
    public static LegoColor Fallback => Current.TryGet(71, out var c) ? c : BuiltinTable.All[1];

    /// <summary>이름("Light Bluish Grey" · "light-bluish-grey" 도 됨), LDraw 번호, "#RRGGBB[AA]"</summary>
    public static bool TryResolve(string? text, out LegoColor color)
    {
        color = Fallback;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text!.Trim();
        if (LegoColor.TryParseHex(s, out color)) return true;
        if (int.TryParse(s, out var code) && Current.TryGet(code, out color)) return true;
        if (Current.TryGet(s.Replace(' ', '_').Replace('-', '_'), out color)) return true;
        color = Fallback;
        return false;
    }
}
