using System.Globalization;

namespace LEGOBuilder.Core.Colors;

/// <summary>색 하나 (0~1 RGBA). Code = LDraw 색 번호 (사용자 지정 색은 -1)</summary>
public readonly record struct LegoColor(string Name, int Code, float R, float G, float B, float A = 1f)
{
    /// <summary>재질 느낌 (기본 Solid, 반투명 색은 Transparent)</summary>
    public ColorFinish Finish { get; init; }

    public bool IsTransparent => A < 0.999f;

    /// <summary>불투명도 바꾸기 (0.05~1). 같은 값이면 그대로</summary>
    public LegoColor WithAlpha(float a) => this with { A = Math.Max(0.05f, Math.Min(1f, a)) };

    /// <summary>"#RRGGBB" 또는 "#RRGGBBAA"</summary>
    public static bool TryParseHex(string text, out LegoColor color)
    {
        color = default;
        var s = text.Trim();
        if (!s.StartsWith("#", StringComparison.Ordinal)) return false;
        s = s.Substring(1);
        if (s.Length != 6 && s.Length != 8) return false;
        if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return false;
        if (s.Length == 6) v = (v << 8) | 0xFF;
        color = new LegoColor(text.Trim(), -1,
            ((v >> 24) & 0xFF) / 255f, ((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f);
        return true;
    }

    public string ToHex() =>
        $"#{(int)Math.Round(R * 255):X2}{(int)Math.Round(G * 255):X2}{(int)Math.Round(B * 255):X2}";

    /// <summary>모델 파일에 쓸 색 이름: 표준 색은 이름, 아니면 hex</summary>
    public string FileName => Code >= 0 && Name.Length > 0 && !Name.StartsWith("#", StringComparison.Ordinal) ? Name : ToHex();
}
