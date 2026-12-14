using System.Globalization;

namespace LEGOBuilder.Core.Colors;

/// <summary>
/// LDraw 색상표 (LDConfig.ldr) 읽기: "0 !COLOUR 이름 CODE n VALUE #RRGGBB EDGE #… [ALPHA a] [LUMINANCE l] [CHROME|PEARLESCENT|METAL|MATTE_METALLIC|RUBBER|MATERIAL …]".
/// 16(Main_Colour) · 24(Edge_Colour) 같은 특수 번호는 뺌. 이름은 소문자로 ("Light_Bluish_Grey" → "light_bluish_grey").
/// </summary>
public static class LDConfigReader
{
    public static List<LegoColor> Read(string text)
    {
        var list = new List<LegoColor>();
        foreach (var raw in text.Split('\n'))
        {
            var t = raw.Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length < 7 || t[0] != "0" || t[1] != "!COLOUR") continue;
            if (ParseLine(t) is { } c) list.Add(c);
        }
        return list;
    }

    static LegoColor? ParseLine(string[] t)
    {
        var name = t[2].ToLowerInvariant();
        int code = -1, alpha = 255;
        string? hex = null;
        var finish = ColorFinish.Solid;
        var glow = false;
        for (var i = 3; i < t.Length; i++)
        {
            var key = t[i].ToUpperInvariant();
            var next = i + 1 < t.Length ? t[i + 1] : "";
            switch (key)
            {
                case "CODE": int.TryParse(next, NumberStyles.Integer, CultureInfo.InvariantCulture, out code); i++; break;
                case "VALUE": hex ??= next; i++; break;
                case "EDGE": i++; break;
                case "ALPHA": int.TryParse(next, NumberStyles.Integer, CultureInfo.InvariantCulture, out alpha); i++; break;
                case "LUMINANCE": glow = true; i++; break;
                case "CHROME": finish = ColorFinish.Chrome; break;
                case "PEARLESCENT": finish = ColorFinish.Pearl; break;
                case "METAL": case "MATTE_METALLIC": finish = ColorFinish.Metal; break;
                case "RUBBER": finish = ColorFinish.Rubber; break;
                case "MATERIAL":
                    finish = next.ToUpperInvariant() switch { "GLITTER" => ColorFinish.Glitter, "SPECKLE" => ColorFinish.Speckle, _ => finish };
                    i = t.Length; // MATERIAL 뒤 값 (VALUE 등) 은 무늬 색이라 읽지 않음
                    break;
            }
        }
        if (code < 0 || code == 16 || code == 24 || hex == null || !LegoColor.TryParseHex(hex, out var c)) return null;
        if (finish == ColorFinish.Solid && glow) finish = ColorFinish.Glow;
        if (finish == ColorFinish.Solid && alpha < 255) finish = ColorFinish.Transparent;
        return c with { Name = name, Code = code, A = alpha / 255f, Finish = finish };
    }
}
