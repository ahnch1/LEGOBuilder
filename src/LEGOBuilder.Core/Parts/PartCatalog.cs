using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using LEGOBuilder.Core.Taxonomy;

namespace LEGOBuilder.Core.Parts;

/// <summary>부품 패널 정렬: 크기 작은 것부터 · 큰 것부터 · 자주 쓰는 것부터</summary>
public enum PartSort { SizeAscending, SizeDescending, Usage }

/// <summary>부품 패널 거르기: 검색어 · 분류 (전체 · 묶음 id · 즐겨찾기) · 시대 · 클래식 시리즈 (빈 값 = 전체)</summary>
public sealed record PartFilter(string? Query = null, string Category = PartCatalog.All, PartSort Sort = PartSort.SizeAscending, string Era = "", string Series = "");

/// <summary>
/// 부품 패널 (왼쪽 브릭 패널) 로직: 한국어 이름, 검색어 걸러내기, 분류 (data/ldraw_taxonomy 의 앱 묶음) · 시대 · 시리즈 · 정렬,
/// 즐겨찾기 · 사용 횟수를 한 줄 문자열로 저장/읽기 (앱은 PlayerPrefs 에 넣음).
/// 분류 = 부품의 Group (LDraw 에서 넣은 부품), 없으면 Type · Family 로 정함 (기본 · 특수 부품).
/// </summary>
public static class PartCatalog
{
    public const string All = "all", Favorite = "favorite";

    /// <summary>목록 구역 순서 (쌓기용 묶음)</summary>
    public static IReadOnlyList<string> Sections { get; } = PartGroups.All.Where(g => g.Build).Select(g => g.Id).ToList();

    /// <summary>시대 거르기 값 (빈 값 = 전체)</summary>
    public static IReadOnlyList<string> Eras { get; } = new[] { "", "basic", "transition", "specialized", "modern" };

    /// <summary>클래식 시리즈 거르기 값 (빈 값 = 전체)</summary>
    public static IReadOnlyList<string> SeriesList { get; } = new[] { "", "Castle", "Pirates", "Space", "Town" };

    public static string CategoryLabel(string c) => c switch
    {
        All => "전체",
        Favorite => "★ 즐겨찾기",
        _ => PartGroups.Find(c)?.Label ?? c,
    };

    public static string EraLabel(string era) => era switch
    {
        "" => "모든 시대",
        "basic" => "~1977 기본",
        "transition" => "1978~83 과도기",
        "specialized" => "1984~99 클래식",
        "modern" => "2000~ 현대",
        _ => "연도 모름",
    };

    public static string SeriesLabel(string series) => series.Length == 0 ? "모든 시리즈" : PartTaxonomy.SeriesLabel(series);

    /// <summary>앱 묶음: 적힌 Group, 없으면 종류 · 계열로 (기본 블록 = brick · plate · tile, 특수 = slope · hinge · wheel · decor)</summary>
    public static string GroupOf(PartDef p) => p.Group.Length > 0 ? p.Group : p.Type switch
    {
        "brick" or "plate" or "tile" => p.Type,
        _ => p.Family switch
        {
            "slope" or "inverted_slope" => "slope",
            "hinge" or "turntable" => "hinge",
            "wheel" => "wheel",
            _ => "decor",
        },
    };

    /// <summary>종류 이름: 브릭 · 플레이트 · 타일 · 슬로프45° · 역슬로프 · 힌지 … (LDraw 부품은 묶음 이름)</summary>
    public static string KindLabel(PartDef p) => p.Type switch
    {
        "brick" => "브릭",
        "plate" => "플레이트",
        "tile" => "타일",
        "ldraw" => CategoryLabel(GroupOf(p)),
        "figure" => "피규어",
        _ => p.Family switch
        {
            "slope" => p.Id.StartsWith("slope33", StringComparison.Ordinal) ? "슬로프33°" : "슬로프45°",
            "inverted_slope" => "역슬로프",
            "pole" => "깃발기둥",
            "hinge" => "힌지",
            "turntable" => "턴테이블",
            "wheel" => "바퀴",
            _ => p.Family.Length > 0 ? p.Family : p.Type,
        },
    };

    /// <summary>이름을 그대로 보여 주는 부품: LDraw 부품 (영어 이름) · 피규어 (갤러리 이름)</summary>
    static bool IsLDraw(PartDef p) => p.Type is "ldraw" or "figure";

    /// <summary>"브릭 2×4", LDraw 부품은 영어 이름 ("Brick 1 x 4 with Studs on Side")</summary>
    public static string Label(PartDef p) => IsLDraw(p) ? p.Name : $"{KindLabel(p)} {p.W}×{p.D}";

    static readonly HashSet<string> KindWords = new(StringComparer.OrdinalIgnoreCase) { "Brick", "Plate", "Tile", "Baseplate", "Slope", "Technic" };

    /// <summary>카드에 쓰는 짧은 이름: 기본 블록 "2x4", 특수 "슬로프45° 2x1", LDraw "1x4 with Studs on Side" (앞의 종류 낱말 빼고 크기 붙여서)</summary>
    public static string CardLabel(PartDef p)
    {
        if (p.Type == "figure") return p.Name;
        if (IsLDraw(p))
        {
            var name = SizePattern.Replace(p.Name, "x"); // "1 x 1 x 3" → "1x1x3"
            var space = name.IndexOf(' ');
            return space > 0 && KindWords.Contains(name.Substring(0, space)) ? name.Substring(space + 1) : name;
        }
        return GroupOf(p) is "brick" or "plate" or "tile" && p.IsBasic ? $"{p.W}x{p.D}" : $"{KindLabel(p)} {p.W}x{p.D}";
    }

    static readonly ConditionalWeakTable<PartDef, string> haystacks = new();

    /// <summary>검색어의 모든 낱말이 부품 id · 영어 이름 · 한국어 이름 · 묶음 · 크기 (2x4) 중 어디엔가 들어 있으면 true. 빈 검색어 = 모두</summary>
    public static bool Matches(PartDef p, string? query)
    {
        var words = Normalize(query).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return true;
        var hay = haystacks.GetValue(p, x =>
        {
            var h = Normalize($"{x.Id} {x.Name} {Label(x)} {KindLabel(x)} {CategoryLabel(GroupOf(x))} {x.W}x{x.D} {x.Family} {x.LDraw}");
            return h + "\n" + h.Replace(" ", "");
        });
        return words.All(w => hay.Contains(w));
    }

    /// <summary>소문자, × · * → x, "2 x 4" → "2x4", 밑줄 → 빈칸</summary>
    public static string Normalize(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var t = s!.ToLowerInvariant().Replace('×', 'x').Replace('*', 'x').Replace('_', ' ');
        return SizePattern.Replace(t, "x").Trim();
    }

    static readonly Regex SizePattern = new Regex(@"(?<=\d)\s*x\s*(?=\d)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    static string EraOf(PartDef p) => p.Era.Length > 0 ? p.Era : "unknown";

    /// <summary>분류 · 검색어 · 시대 · 시리즈로 걸러낸 목록. 구역 (묶음) 순서대로, 같은 구역 안에서 정렬 (특수 부품은 크기순일 때 DB 순서 유지)</summary>
    public static List<PartDef> Filter(IEnumerable<PartDef> parts, PartFilter f, ICollection<string> favorites, IReadOnlyDictionary<string, int> usage)
    {
        var list = parts
            .Where(p => p.Type != "placeholder" && p.Status != PartDef.Unlisted && Sections.Contains(GroupOf(p)))
            .Where(p => f.Category switch
            {
                All => true,
                Favorite => favorites.Contains(p.Id),
                _ => GroupOf(p) == f.Category,
            })
            .Where(p => f.Era.Length == 0 || EraOf(p) == f.Era)
            .Where(p => f.Series.Length == 0 || p.Series.Contains(f.Series))
            .Where(p => Matches(p, f.Query))
            .Select((p, i) => (Part: p, Index: i, Section: SectionIndex(GroupOf(p))))
            .ToList();
        int Uses(PartDef p) => usage.TryGetValue(p.Id, out var n) ? n : 0;
        int Size(PartDef p) => p.Type == "special" ? 0 : p.W * p.D * 100 + Math.Min(p.W, p.D);
        list.Sort((a, b) =>
        {
            var c = a.Section.CompareTo(b.Section);
            if (c != 0) return c;
            c = f.Sort switch
            {
                PartSort.Usage => Uses(b.Part).CompareTo(Uses(a.Part)),
                PartSort.SizeDescending => Size(b.Part).CompareTo(Size(a.Part)),
                _ => Size(a.Part).CompareTo(Size(b.Part)),
            };
            return c != 0 ? c : a.Index.CompareTo(b.Index);
        });
        return list.Select(x => x.Part).ToList();
    }

    static int SectionIndex(string group)
    {
        for (var i = 0; i < Sections.Count; i++) if (Sections[i] == group) return i;
        return Sections.Count;
    }

    /// <summary>즐겨찾기 id 목록 → "a;b;c"</summary>
    public static string FormatIds(IEnumerable<string> ids) => string.Join(";", ids.Where(i => i.Length > 0));

    public static HashSet<string> ParseIds(string? s) =>
        new HashSet<string>((s ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0));

    /// <summary>사용 횟수 → "brick_2x4:12;plate_1x2:3"</summary>
    public static string FormatUsage(IReadOnlyDictionary<string, int> usage) =>
        string.Join(";", usage.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => $"{kv.Key}:{kv.Value.ToString(CultureInfo.InvariantCulture)}"));

    /// <summary>잘못된 항목은 건너뜀</summary>
    public static Dictionary<string, int> ParseUsage(string? s)
    {
        var result = new Dictionary<string, int>();
        foreach (var item in (s ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var k = item.LastIndexOf(':');
            if (k <= 0 || !int.TryParse(item.Substring(k + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) || n <= 0) continue;
            result[item.Substring(0, k).Trim()] = n;
        }
        return result;
    }
}
