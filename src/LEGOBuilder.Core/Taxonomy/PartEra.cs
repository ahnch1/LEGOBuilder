using System.Text.RegularExpressions;

namespace LEGOBuilder.Core.Taxonomy;

/// <summary>부품 시대 (doc/Lego_Category.md 2장): 최초 등장 연도 기준</summary>
public enum PartEra
{
    Unknown,
    /// <summary>기본 사각형 블럭 시대: ~1977</summary>
    Basic,
    /// <summary>과도기: 1978~1983 (미니피규어 · 캐슬 · 우주 · 타운 시작)</summary>
    Transition,
    /// <summary>클래식 특수 블럭 시대: 1984~1999</summary>
    Specialized,
    /// <summary>현대 블럭 시대: 2000~</summary>
    Modern,
}

public static class EraRules
{
    public const int BasicLast = 1977, TransitionLast = 1983, SpecializedLast = 1999;

    /// <summary>기본 시대로 치는 Rebrickable 분류 (연도를 모를 때 3000번대 초반 번호와 함께)</summary>
    static readonly HashSet<string> BasicCategories = new(StringComparer.OrdinalIgnoreCase)
        { "Bricks", "Plates", "Tiles", "Bricks Sloped", "Windows and Doors" };

    /// <summary>"3000번대 초반" = 3000~3499 (2x4 브릭 3001 · 플레이트 3020 · 슬로프 3039 · 타일 3068 …)</summary>
    public const int EarlyFirst = 3000, EarlyLast = 3499;

    static readonly Regex LeadingNumber = new(@"^(\d+)", RegexOptions.Compiled);

    public static PartEra FromYear(int year) => year switch
    {
        <= 0 => PartEra.Unknown,
        <= BasicLast => PartEra.Basic,
        <= TransitionLast => PartEra.Transition,
        <= SpecializedLast => PartEra.Specialized,
        _ => PartEra.Modern,
    };

    /// <summary>시대: min_year ≤ 1977 이거나, 기본 분류 + 3000번대 초반 번호면 기본 시대. 그 밖은 연도대로 (연도 없으면 Unknown)</summary>
    public static PartEra Classify(int? minYear, string? category, string ldrawId)
    {
        if (minYear is { } y && y > 0 && y <= BasicLast) return PartEra.Basic;
        if (category != null && BasicCategories.Contains(category) && IsEarlyNumber(ldrawId)) return PartEra.Basic;
        return FromYear(minYear ?? 0);
    }

    public static bool IsEarlyNumber(string ldrawId)
    {
        var m = LeadingNumber.Match(ldrawId);
        return m.Success && m.Groups[1].Value.Length == 4 && int.TryParse(m.Groups[1].Value, out var n) && n is >= EarlyFirst and <= EarlyLast;
    }

    public static string Name(PartEra era) => era switch
    {
        PartEra.Basic => "basic",
        PartEra.Transition => "transition",
        PartEra.Specialized => "specialized",
        PartEra.Modern => "modern",
        _ => "unknown",
    };

    public static string Label(PartEra era) => era switch
    {
        PartEra.Basic => "기본 사각형 블럭 시대 (~1977)",
        PartEra.Transition => "과도기 (1978~1983)",
        PartEra.Specialized => "클래식 특수 블럭 시대 (1984~1999)",
        PartEra.Modern => "현대 블럭 시대 (2000~)",
        _ => "연도 모름",
    };
}
