using System.Globalization;
using LEGOBuilder.Core.Colors;

namespace LEGOBuilder.Core.Model;

/// <summary>
/// 새로 만들기: 바닥판 크기 (가로 W × 세로 D 스터드) 범위 · 추천 크기 · "32x16" 글자 읽기 · 빈 모델 만들기.
/// </summary>
public static class NewModel
{
    public const int MinSize = 4;
    public const int MaxSize = 96;
    public const int DefaultSize = 32;
    public const string DefaultName = "새 모델";

    /// <summary>창의 추천 크기 (실제 레고 바닥판 크기 위주)</summary>
    public static IReadOnlyList<(int W, int D)> Presets { get; } = new[]
    {
        (8, 8), (16, 16), (24, 24), (32, 32), (48, 48), (32, 16), (48, 32), (64, 64),
    };

    public static int Clamp(int size) => Math.Max(MinSize, Math.Min(MaxSize, size));

    public static string Label(int w, int d) => $"{w}×{d}";

    /// <summary>"32x16" · "32×16" · "32*16" · "32" (정사각형) → 크기 (범위 밖은 맞춤). 못 읽으면 false</summary>
    public static bool TryParse(string? text, out int w, out int d)
    {
        w = d = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var parts = text!.Trim().ToLowerInvariant().Split('x', '×', '*');
        if (parts.Length is < 1 or > 2) return false;
        if (!int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out w)) return false;
        d = w;
        if (parts.Length == 2 && !int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out d)) return false;
        if (w <= 0 || d <= 0) return false;
        (w, d) = (Clamp(w), Clamp(d));
        return true;
    }

    /// <summary>블록 없는 새 모델 (바닥판 W×D, 기본 색 green)</summary>
    public static BrickModel Create(int w, int d, LegoColor? color = null, string name = DefaultName)
    {
        var c = color ?? (Palette.TryResolve("green", out var green) ? green : Palette.Fallback);
        return new BrickModel { Name = name, Baseplate = new Baseplate(Clamp(w), Clamp(d), c) };
    }
}
