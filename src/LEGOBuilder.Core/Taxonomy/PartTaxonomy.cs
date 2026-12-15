using LEGOBuilder.Core.LDraw;

namespace LEGOBuilder.Core.Taxonomy;

/// <summary>LDraw 부품 하나의 분류 결과</summary>
public sealed record TaxonomyEntry
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public bool Shortcut { get; init; }
    /// <summary>무늬 (프린트 · 스티커) 판: 기본 몰드 번호, 무늬가 없으면 null</summary>
    public string? PatternOf { get; init; }
    public string? Rebrickable { get; init; }
    /// <summary>찾은 방법: mapping · same · keyword · base (무늬 뗀 번호) · none</summary>
    public required string Match { get; init; }
    public required string Category { get; init; }
    /// <summary>분류 출처: rebrickable · ldraw</summary>
    public required string CategorySource { get; init; }
    public required PartGroups.Group Group { get; init; }
    public int? Year { get; init; }
    public PartEra Era { get; init; }
    public ThemeUsage Themes { get; init; } = ThemeUsage.None;
    /// <summary>나온 클래식 시리즈 (1999년까지 세트): Castle · Pirates · Space · Town</summary>
    public IReadOnlyList<string> Series { get; init; } = Array.Empty<string>();
}

/// <summary>
/// LDraw 부품 목록 + Rebrickable 색인 → 분류 (doc/Lego_Category.md).
/// Rebrickable 번호 찾기 순서: part_mappings 의 LD 대응 → 같은 번호 → .dat 의 "Rebrickable" 키워드 → 무늬를 뗀 기본 몰드로 다시.
/// 연도 · 테마는 기본 몰드 + 그 프린트들이 나온 세트 전체로 셈 (모양 기준 분류).
/// </summary>
public static class PartTaxonomy
{
    /// <summary>클래식 시리즈: 대분류 테마 번호 (themes.csv) → 이름. 1999년까지 세트만 침</summary>
    public static readonly IReadOnlyDictionary<int, string> ClassicSeries = new Dictionary<int, string>
    {
        [186] = "Castle", [147] = "Pirates", [126] = "Space", [50] = "Town",
    };

    public const int ClassicLastYear = 1999;

    public static string SeriesLabel(string series) => series switch
    {
        "Castle" => "캐슬", "Pirates" => "해적", "Space" => "우주", "Town" => "타운", _ => series,
    };

    public static List<TaxonomyEntry> Build(IEnumerable<LDrawHeader> ldraw, RebrickableIndex rb) =>
        ldraw.Where(h => h.Usable).Select(h => Classify(h, rb)).OrderBy(e => e.Id, StringComparer.Ordinal).ToList();

    public static TaxonomyEntry Classify(LDrawHeader h, RebrickableIndex rb)
    {
        var id = LDrawIds.Normalize(h.Id);
        var baseMold = LDrawIds.BaseMold(id);
        var (num, match) = FindRebrickable(id, h, rb);
        if (num == null && baseMold != null)
        {
            var (b, _) = FindRebrickable(baseMold, null, rb);
            if (b != null) (num, match) = (b, "base");
        }

        var part = num != null ? rb.Part(num) : null;
        var category = part?.Category ?? PartGroups.RebrickableForLDraw(h.CategoryOrFirstWord);
        var setIds = num != null ? rb.MoldSets(num) : new HashSet<int>();
        int? year = null;
        var byRoot = new Dictionary<string, int>(StringComparer.Ordinal);
        var series = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var s in setIds)
        {
            var set = rb.Sets[s];
            if (set.Year > 0 && (year == null || set.Year < year)) year = set.Year;
            var root = rb.ThemeName(set.RootTheme);
            byRoot[root] = byRoot.TryGetValue(root, out var n) ? n + 1 : 1;
            if (set.Year > 0 && set.Year <= ClassicLastYear && ClassicSeries.TryGetValue(set.RootTheme, out var classic)) series.Add(classic);
        }

        return new TaxonomyEntry
        {
            Id = id,
            Name = h.Description,
            Shortcut = h.IsShortcut,
            PatternOf = baseMold,
            Rebrickable = num,
            Match = num == null ? "none" : match,
            Category = category,
            CategorySource = part != null ? "rebrickable" : "ldraw",
            Group = PartGroups.For(category, h.Description),
            Year = year,
            Era = EraRules.Classify(year, category, baseMold ?? id),
            Themes = ThemeUsage.From(byRoot),
            Series = series.ToList(),
        };
    }

    static (string? Num, string Match) FindRebrickable(string id, LDrawHeader? h, RebrickableIndex rb)
    {
        if (rb.ForLDraw(id) is { } mapped && rb.Part(mapped) != null) return (mapped, "mapping");
        if (rb.Part(id) != null) return (rb.Part(id)!.Num, "same");
        if (h != null)
            foreach (var k in h.RebrickableIds)
                if (rb.Part(k) != null) return (rb.Part(k)!.Num, "keyword");
        return (null, "none");
    }
}
