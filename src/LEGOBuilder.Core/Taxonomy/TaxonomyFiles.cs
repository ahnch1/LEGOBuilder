using System.Globalization;
using System.Text;
using LEGOBuilder.Core.LDraw;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LEGOBuilder.Core.Taxonomy;

/// <summary>
/// 분류 자료 파일: Rebrickable 내려받기 폴더 → RebrickableIndex, LDraw parts 폴더 → 머리말 목록,
/// 결과 → "lego-taxonomy" JSON (부품 한 줄씩, git 비교가 쉽게) · 누락 보고서 CSV.
/// </summary>
public static class TaxonomyFiles
{
    public const string Format = "lego-taxonomy";

    public static RebrickableIndex LoadRebrickable(string dir, Action<string>? log = null)
    {
        var rb = new RebrickableIndex();
        Each(dir, "part_categories.csv", (c, r) => rb.AddCategory(Int(r[c["id"]]), r[c["name"]]));
        Each(dir, "parts.csv", (c, r) => rb.AddPart(r[c["part_num"]], r[c["name"]], Int(r[c["part_cat_id"]])));
        Each(dir, "part_mappings.csv", (c, r) =>
        {
            if (r[c["ext_system"]] == "LD") rb.AddLDrawMapping(r[c["part_num"]], r[c["ext_id"]], r[c["is_import_id"]] == "True");
        });
        Each(dir, "part_relationships.csv", (c, r) => { var t = r[c["rel_type"]]; if (t == "P") rb.AddPrint(r[c["child_part_num"]], r[c["parent_part_num"]]); else if (t == "M") rb.AddMoldVariant(r[c["child_part_num"]], r[c["parent_part_num"]]); });
        Each(dir, "themes.csv", (c, r) => rb.AddTheme(Int(r[c["id"]]), r[c["name"]], r[c["parent_id"]].Length > 0 ? Int(r[c["parent_id"]]) : null));
        Each(dir, "sets.csv", (c, r) => rb.AddSet(r[c["set_num"]], Int(r[c["year"]]), Int(r[c["theme_id"]])));
        Each(dir, "inventories.csv", (c, r) => rb.AddInventory(Int(r[c["id"]]), r[c["set_num"]]));
        Each(dir, "inventory_minifigs.csv", (c, r) => rb.AddInventoryMinifig(Int(r[c["inventory_id"]]), r[c["fig_num"]]));
        var rows = 0;
        Each(dir, "inventory_parts.csv", (c, r) => { rb.AddInventoryPart(Int(r[c["inventory_id"]]), r[c["part_num"]]); rows++; });
        log?.Invoke($"Rebrickable: 부품 {rb.Parts.Count} · 세트 {rb.Sets.Count} · 인벤토리 부품 줄 {rows}");
        return rb;
    }

    static void Each(string dir, string file, Action<Csv, string[]> row)
    {
        using var reader = new StreamReader(Path.Combine(dir, file), Encoding.UTF8);
        foreach (var r in Csv.Read(reader, out var csv)) row(csv, r);
    }

    static int Int(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;

    /// <summary>LDraw 폴더 (parts 가 든 곳) 의 parts/*.dat 머리말 (s/ 하위 부품 · p/ 기본 도형은 빼고)</summary>
    public static List<LDrawHeader> LoadLDraw(string ldrawDir)
    {
        var list = new List<LDrawHeader>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(ldrawDir, "parts"), "*.dat"))
        {
            using var reader = new StreamReader(file, Encoding.UTF8);
            list.Add(LDrawHeader.Read(Path.GetFileName(file), reader));
        }
        return list;
    }

    public static string ToJson(IReadOnlyList<TaxonomyEntry> entries, string source)
    {
        var sb = new StringBuilder();
        var meta = new JObject
        {
            ["format"] = Format,
            ["version"] = 1,
            ["source"] = source,
            ["eras"] = new JObject(Enum.GetValues(typeof(PartEra)).Cast<PartEra>().Select(e => new JProperty(EraRules.Name(e), EraRules.Label(e)))),
            ["groups"] = new JObject(PartGroups.All.Select(g => new JProperty(g.Id, new JObject { ["label"] = g.Label, ["build"] = g.Build }))),
            ["counts"] = new JObject(PartGroups.All.Select(g => new JProperty(g.Id, entries.Count(e => e.Group == g)))),
        };
        var head = meta.ToString(Formatting.Indented);
        sb.Append(head.Substring(0, head.LastIndexOf('}')).TrimEnd());
        sb.Append(",\n  \"parts\": [\n");
        for (var i = 0; i < entries.Count; i++)
        {
            sb.Append("    ").Append(Entry(entries[i]).ToString(Formatting.None));
            sb.Append(i + 1 < entries.Count ? ",\n" : "\n");
        }
        sb.Append("  ]\n}\n");
        return sb.ToString();
    }

    static JObject Entry(TaxonomyEntry e)
    {
        var o = new JObject { ["id"] = e.Id, ["name"] = e.Name };
        if (e.Shortcut) o["shortcut"] = true;
        if (e.PatternOf != null) o["patternOf"] = e.PatternOf;
        if (e.Rebrickable != null) o["rb"] = e.Rebrickable;
        o["match"] = e.Match;
        o["category"] = e.Category;
        if (e.CategorySource != "rebrickable") o["categorySource"] = e.CategorySource;
        o["group"] = e.Group.Id;
        o["build"] = e.Group.Build;
        if (e.Year != null) o["year"] = e.Year;
        o["era"] = EraRules.Name(e.Era);
        if (e.Themes.Sets > 0)
        {
            o["sets"] = e.Themes.Sets;
            o["themes"] = new JObject(e.Themes.Top.Select(t => new JProperty(t.Theme, Math.Round(t.Share, 3))));
            if (e.Themes.Exclusive != null) o["exclusive"] = e.Themes.Exclusive;
            if (e.Themes.Common) o["common"] = true;
        }
        if (e.Series.Count > 0) o["series"] = new JArray(e.Series);
        return o;
    }

    /// <summary>누락 보고서: Rebrickable 을 못 찾은 LDraw 부품 + 세트에 많이 나오는데 LDraw 파일이 없는 Rebrickable 부품 (쌓기용 묶음만)</summary>
    public static string MissingReport(IReadOnlyList<TaxonomyEntry> entries, RebrickableIndex rb, int topMissing = 500)
    {
        var sb = new StringBuilder("kind,id,name,category,sets\n");
        foreach (var e in entries.Where(e => e.Rebrickable == null))
            sb.Append("no_rebrickable,").Append(Q(e.Id)).Append(',').Append(Q(e.Name)).Append(',').Append(Q(e.Category)).Append(",\n");
        var covered = new HashSet<string>(entries.Where(e => e.Rebrickable != null).Select(e => rb.Family(e.Rebrickable!)), StringComparer.OrdinalIgnoreCase);
        var missing = rb.Parts
            .Where(p => PartGroups.ForRebrickable(p.Category).Build && rb.Family(p.Num) == p.Num && !covered.Contains(p.Num))
            .Select(p => (Part: p, Sets: rb.MoldSets(p.Num).Count)).Where(x => x.Sets > 0)
            .OrderByDescending(x => x.Sets).ThenBy(x => x.Part.Num, StringComparer.Ordinal).Take(topMissing);
        foreach (var (p, sets) in missing)
            sb.Append("no_ldraw,").Append(Q(p.Num)).Append(',').Append(Q(p.Name)).Append(',').Append(Q(p.Category)).Append(',').Append(sets).Append('\n');
        return sb.ToString();
    }

    static string Q(string s) => s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
}
