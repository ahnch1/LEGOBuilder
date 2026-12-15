namespace LEGOBuilder.Core.LDraw;

/// <summary>
/// LDraw .dat 머리말: 첫 줄 설명 · !LDRAW_ORG 종류 (Part · Shortcut …) · !CATEGORY · !KEYWORDS (그중 "Rebrickable 번호").
/// 설명이 ~ (숨은 부분 · 옮겨짐) · = (별칭) · _ (색 고정판) 으로 시작하거나 "Moved to" 면 쓰지 않는 파일.
/// </summary>
public sealed record LDrawHeader(string Id, string Description, string Type, string? Category, IReadOnlyList<string> Keywords)
{
    /// <summary>분류: !CATEGORY, 없으면 설명 첫 낱말 (LDraw 규칙)</summary>
    public string CategoryOrFirstWord => Category ?? Description.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";

    public bool IsShortcut => Type.EndsWith("Shortcut", StringComparison.OrdinalIgnoreCase);

    /// <summary>쓸 수 있는 부품 (Part · Shortcut, 옮겨짐 · 별칭 · 숨은 부분이 아님)</summary>
    public bool Usable =>
        (Type.EndsWith("Part", StringComparison.OrdinalIgnoreCase) || IsShortcut)
        && Description.Length > 0 && Description[0] is not ('~' or '=' or '_')
        && Description.IndexOf("Moved to", StringComparison.OrdinalIgnoreCase) < 0;

    /// <summary>!KEYWORDS 의 "Rebrickable 3001pr0004" 들</summary>
    public IEnumerable<string> RebrickableIds => Keywords
        .Where(k => k.StartsWith("Rebrickable ", StringComparison.OrdinalIgnoreCase))
        .Select(k => k.Substring("Rebrickable ".Length).Trim()).Where(k => k.Length > 0);

    /// <summary>머리말만 읽음 (도형 줄 1~5 가 나오면 멈춤)</summary>
    public static LDrawHeader Read(string id, TextReader reader)
    {
        string? description = null, category = null;
        var type = "";
        var keywords = new List<string>();
        for (var (line, n) = (reader.ReadLine(), 0); line != null && n < 200; line = reader.ReadLine(), n++)
        {
            var t = line.Trim();
            if (t.Length == 0) continue;
            if (t[0] != '0') break;
            var body = t.Length > 1 ? t.Substring(1).Trim() : "";
            if (description == null) { description = body; continue; }
            if (body.StartsWith("!LDRAW_ORG", StringComparison.Ordinal))
            {
                var words = body.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                type = words.Length > 1 ? words[1].Replace("Unofficial_", "") : "";
            }
            else if (body.StartsWith("!CATEGORY", StringComparison.Ordinal)) category = body.Substring("!CATEGORY".Length).Trim();
            else if (body.StartsWith("!KEYWORDS", StringComparison.Ordinal))
                keywords.AddRange(body.Substring("!KEYWORDS".Length).Split(',').Select(k => k.Trim()).Where(k => k.Length > 0));
        }
        return new LDrawHeader(id, description ?? "", type, string.IsNullOrEmpty(category) ? null : category, keywords);
    }
}
