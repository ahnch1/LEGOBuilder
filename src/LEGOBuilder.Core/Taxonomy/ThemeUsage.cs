using System.Text.RegularExpressions;

namespace LEGOBuilder.Core.Taxonomy;

/// <summary>
/// 공용 vs 테마 전용 (doc/Lego_Category.md 3장): 부품이 나온 세트 수를 대분류 테마 (themes.csv 의 뿌리) 별로 세어 판정.
///   전용 (Exclusive): 한 대분류 비중이 80% 이상 (세트 하나에만 나와도 그 테마 전용)
///   공용 (Common): 2개 이상 대분류에 나오고 전용이 아님
/// </summary>
public sealed record ThemeUsage(int Sets, string? Exclusive, bool Common, IReadOnlyList<(string Theme, double Share)> Top)
{
    public const double ExclusiveShare = 0.8;
    public const int TopCount = 5;

    public static readonly ThemeUsage None = new(0, null, false, Array.Empty<(string, double)>());

    /// <summary>대분류 테마 → 세트 수</summary>
    public static ThemeUsage From(IReadOnlyDictionary<string, int> setsByRoot)
    {
        var total = setsByRoot.Values.Sum();
        if (total == 0) return None;
        var ordered = setsByRoot.Where(kv => kv.Value > 0)
            .OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => (kv.Key, (double)kv.Value / total)).ToList();
        var exclusive = ordered[0].Item2 >= ExclusiveShare ? ordered[0].Key : null;
        return new ThemeUsage(total, exclusive, exclusive == null && ordered.Count >= 2, ordered.Take(TopCount).ToList());
    }
}

/// <summary>LDraw 파일 이름 다루기: 프린트 · 스티커 무늬 접미사를 뗀 기본 몰드 번호</summary>
public static class LDrawIds
{
    // 3001p01 · 3626bpb12 · 3068bpx1 · 973p4a → 3001 · 3626b · 3068b · 973, 3001d01 (스티커 붙인 모양) → 3001
    static readonly Regex Patterned = new(@"^(\d+[a-z]?)(?:p[0-9a-z]+|d\d+[a-z]?)$", RegexOptions.Compiled);

    /// <summary>"3001.dat" · "parts/3001.DAT" → "3001"</summary>
    public static string Normalize(string file)
    {
        var name = file.Replace('\\', '/');
        name = name.Substring(name.LastIndexOf('/') + 1);
        if (name.EndsWith(".dat", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
        return name.ToLowerInvariant();
    }

    /// <summary>무늬 접미사를 뗀 번호 (무늬가 없으면 null)</summary>
    public static string? BaseMold(string id)
    {
        var m = Patterned.Match(id.ToLowerInvariant());
        return m.Success ? m.Groups[1].Value : null;
    }
}
