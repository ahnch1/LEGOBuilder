using System.Globalization;
using System.Text.RegularExpressions;

namespace LEGOBuilder.Core.Parts;

/// <summary>부품 패널 분류 (칩): 전체 · 기본 브릭 · 플레이트 · 타일 · 특수 · 즐겨찾기</summary>
public enum PartCategory { All, Brick, Plate, Tile, Special, Favorite }

/// <summary>부품 패널 정렬: 크기 작은 것부터 · 큰 것부터 · 자주 쓰는 것부터</summary>
public enum PartSort { SizeAscending, SizeDescending, Usage }

/// <summary>
/// 부품 패널 (새 UI 의 왼쪽 브릭 패널) 로직: 한국어 이름, 검색어 걸러내기, 분류 · 정렬,
/// 즐겨찾기 · 사용 횟수를 한 줄 문자열로 저장/읽기 (앱은 PlayerPrefs 에 넣음).
/// </summary>
public static class PartCatalog
{
    /// <summary>분류 칩 순서 (화면 표시 순)</summary>
    public static IReadOnlyList<PartCategory> Categories { get; } =
        new[] { PartCategory.All, PartCategory.Brick, PartCategory.Plate, PartCategory.Tile, PartCategory.Special, PartCategory.Favorite };

    /// <summary>목록에 나오는 분류 (구역 · 접기 단위)</summary>
    public static IReadOnlyList<PartCategory> Sections { get; } =
        new[] { PartCategory.Brick, PartCategory.Plate, PartCategory.Tile, PartCategory.Special };

    public static string CategoryLabel(PartCategory c) => c switch
    {
        PartCategory.All => "전체",
        PartCategory.Brick => "기본 브릭",
        PartCategory.Plate => "플레이트",
        PartCategory.Tile => "타일",
        PartCategory.Special => "특수",
        _ => "★ 즐겨찾기",
    };

    /// <summary>구역 머리글 이름 ("브릭 (14)" 의 브릭)</summary>
    public static string SectionLabel(PartCategory c) => c == PartCategory.Brick ? "브릭" : CategoryLabel(c);

    public static PartCategory CategoryOf(PartDef p) => p.Type switch
    {
        "brick" => PartCategory.Brick,
        "plate" => PartCategory.Plate,
        "tile" => PartCategory.Tile,
        _ => PartCategory.Special,
    };

    /// <summary>종류 이름: 브릭 · 플레이트 · 타일 · 슬로프45° · 역슬로프 · 힌지 …</summary>
    public static string KindLabel(PartDef p) => p.Type switch
    {
        "brick" => "브릭",
        "plate" => "플레이트",
        "tile" => "타일",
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

    /// <summary>"브릭 2×4"</summary>
    public static string Label(PartDef p) => $"{KindLabel(p)} {p.W}×{p.D}";

    /// <summary>카드에 쓰는 짧은 이름: 기본 블록 "2x4", 특수 "슬로프45° 2x1"</summary>
    public static string CardLabel(PartDef p) =>
        CategoryOf(p) == PartCategory.Special ? $"{KindLabel(p)} {p.W}x{p.D}" : $"{p.W}x{p.D}";

    /// <summary>검색어의 모든 낱말이 부품 id · 영어 이름 · 한국어 이름 · 크기 (2x4) 중 어디엔가 들어 있으면 true. 빈 검색어 = 모두</summary>
    public static bool Matches(PartDef p, string? query)
    {
        var words = Normalize(query).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return true;
        var hay = Normalize($"{p.Id} {p.Name} {Label(p)} {CategoryLabel(CategoryOf(p))} {p.W}x{p.D} {p.Family}");
        var compact = hay.Replace(" ", "");
        return words.All(w => hay.Contains(w) || compact.Contains(w));
    }

    /// <summary>소문자, × · * → x, "2 x 4" → "2x4", 밑줄 → 빈칸</summary>
    public static string Normalize(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var t = s!.ToLowerInvariant().Replace('×', 'x').Replace('*', 'x').Replace('_', ' ');
        return SizePattern.Replace(t, "$1x$2").Trim();
    }

    static readonly Regex SizePattern = new Regex(@"(\d)\s*x\s*(\d)", RegexOptions.CultureInvariant);

    /// <summary>검색어 · 분류 · 정렬로 걸러낸 목록. 같은 분류 안에서 정렬 (특수는 크기순일 때 DB 순서 유지)</summary>
    public static List<PartDef> Filter(IEnumerable<PartDef> parts, string? query, PartCategory category, PartSort sort,
        ICollection<string> favorites, IReadOnlyDictionary<string, int> usage)
    {
        var list = parts
            .Where(p => p.Type != "placeholder")
            .Where(p => category switch
            {
                PartCategory.All => true,
                PartCategory.Favorite => favorites.Contains(p.Id),
                _ => CategoryOf(p) == category,
            })
            .Where(p => Matches(p, query))
            .Select((p, i) => (Part: p, Index: i))
            .ToList();
        int Uses(PartDef p) => usage.TryGetValue(p.Id, out var n) ? n : 0;
        int Size(PartDef p) => CategoryOf(p) == PartCategory.Special ? 0 : p.W * p.D * 100 + Math.Min(p.W, p.D);
        list.Sort((a, b) =>
        {
            var c = Sections.IndexOf(CategoryOf(a.Part)).CompareTo(Sections.IndexOf(CategoryOf(b.Part)));
            if (c != 0) return c;
            c = sort switch
            {
                PartSort.Usage => Uses(b.Part).CompareTo(Uses(a.Part)),
                PartSort.SizeDescending => Size(b.Part).CompareTo(Size(a.Part)),
                _ => Size(a.Part).CompareTo(Size(b.Part)),
            };
            return c != 0 ? c : a.Index.CompareTo(b.Index);
        });
        return list.Select(x => x.Part).ToList();
    }

    static int IndexOf<T>(this IReadOnlyList<T> list, T item)
    {
        for (var i = 0; i < list.Count; i++) if (EqualityComparer<T>.Default.Equals(list[i], item)) return i;
        return -1;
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
