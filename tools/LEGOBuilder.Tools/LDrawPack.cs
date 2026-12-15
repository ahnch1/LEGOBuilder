using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using LEGOBuilder.Core.Geometry;
using LEGOBuilder.Core.LDraw;
using LEGOBuilder.Core.Parts;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

/// <summary>
/// ldraw-pack: 분류 (data/ldraw_taxonomy.json) 에서 쌓기용 · 무늬 없는 · 묶음 아닌 LDraw 부품을 골라
///   parts_ldraw.json (부품 DB 팩 "ldraw", 한 줄에 부품 하나) + LDraw/ldraw_묶음.bytes (메시 묶음) 를 만듦.
/// 이미 DB 에 있는 부품 (ldraw 파일이 같은 기본 · 특수 부품) 은 모양을 두고 분류만 덧씀 ("patch": true).
/// </summary>
static class LDrawPack
{
    public static int Run(string ldrawDir, string taxonomyPath, string outDir, IReadOnlyList<string> existingPacks, int maxTriangles)
    {
        var watch = Stopwatch.StartNew();
        var db = PartDb.FromJson(existingPacks.Select(File.ReadAllText).ToArray());
        var existing = new Dictionary<string, PartDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in db.Parts)
            if (p.LDraw is { Length: > 0 } f && !f.Contains('+') && p.Joints.Count == 0) existing.TryAdd(Path.GetFileNameWithoutExtension(f.Trim()), p);

        var taxonomy = JObject.Parse(File.ReadAllText(taxonomyPath))["parts"]!.OfType<JObject>()
            .Where(t => (bool?)t["build"] == true && t["patternOf"] == null && (bool?)t["shortcut"] != true).ToList();
        Console.WriteLine($"분류에서 고른 부품 {taxonomy.Count}개 (쌓기용 · 무늬 없음 · 묶음 아님), 기존 DB 와 겹침 {taxonomy.Count(t => existing.ContainsKey((string)t["id"]!))}개");

        var cache = new ConcurrentDictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var folder = LDrawPartReader.FolderResolver(ldrawDir);
        string? Resolve(string name) => cache.GetOrAdd(name.Replace('\\', '/'), folder);

        var spec = db.Spec;
        var results = new ConcurrentDictionary<string, (JObject Entry, LDrawConverted? Mesh)>();
        var failed = new ConcurrentBag<string>();
        Parallel.ForEach(taxonomy, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, t =>
        {
            var ldId = (string)t["id"]!;
            if (existing.TryGetValue(ldId, out var old)) { results[ldId] = (Patch(old.Id, t), null); return; }
            try
            {
                var conv = LDrawPartImport.Convert(Resolve, ldId + ".dat", spec.PlateH);
                if (conv == null || conv.Faces.Count == 0) { failed.Add($"{ldId}: 삼각형 없음"); return; }
                if (conv.Faces.Count > maxTriangles) { failed.Add($"{ldId}: 삼각형 {conv.Faces.Count}개 (상한 {maxTriangles})"); return; }
                results[ldId] = (Entry(ldId, t, conv), conv);
            }
            catch (Exception e) { failed.Add($"{ldId}: {e.Message}"); }
        });

        var ordered = results.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        var added = ordered.Where(kv => kv.Value.Mesh != null).ToList();
        Console.WriteLine($"변환 {added.Count}개 · 분류만 덧씀 {ordered.Count - added.Count}개 · 실패/뺌 {failed.Count}개 ({watch.Elapsed.TotalSeconds:F0}초)");

        Directory.CreateDirectory(Path.Combine(outDir, "LDraw"));
        long meshBytes = 0;
        foreach (var group in added.GroupBy(kv => Chunk((string)kv.Value.Entry["group"]!)))
        {
            var bytes = MeshPack.Write(group.Select(kv => (kv.Key, (IReadOnlyList<Vector3>)kv.Value.Mesh!.Vertices, (IReadOnlyList<(int, int, int)>)kv.Value.Mesh!.Faces)));
            File.WriteAllBytes(Path.Combine(outDir, "LDraw", group.Key + ".bytes"), bytes);
            meshBytes += bytes.Length;
            Console.WriteLine($"  {group.Key}.bytes: 부품 {group.Count()} · 삼각형 {group.Sum(kv => kv.Value.Mesh!.Faces.Count):N0} · {bytes.Length / 1024:N0} KB");
        }

        var json = new StringBuilder();
        json.Append("{\n  \"dbVersion\": 2,\n  \"pack\": \"ldraw\",\n  \"requires\": [\"basic\"],\n");
        json.Append("  \"attribution\": \"Part geometry converted from the LDraw Parts Library (www.ldraw.org), CC BY 4.0. Categories from Rebrickable (rebrickable.com) downloads.\",\n");
        json.Append("  \"note\": \"LEGOBuilder.Tools ldraw-pack 로 만든 파일 (손으로 고치지 않음). 메시 = Resources/Parts/LDraw/<묶음>.bytes\",\n");
        json.Append("  \"parts\": [\n");
        for (var i = 0; i < ordered.Count; i++)
            json.Append("    ").Append(ordered[i].Value.Entry.ToString(Formatting.None)).Append(i + 1 < ordered.Count ? ",\n" : "\n");
        json.Append("  ]\n}\n");
        var partsPath = Path.Combine(outDir, "parts_ldraw.json");
        File.WriteAllText(partsPath, json.ToString());
        Console.WriteLine($"→ {partsPath} ({new FileInfo(partsPath).Length / 1024:N0} KB), 메시 묶음 {meshBytes / 1024 / 1024.0:F1} MB");
        var failPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(taxonomyPath))!, "ldraw_pack_skipped.txt");
        File.WriteAllLines(failPath, failed.OrderBy(x => x, StringComparer.Ordinal));
        Console.WriteLine($"→ {failPath} (뺀 부품 {failed.Count}개) · 끝 ({watch.Elapsed.TotalSeconds:F0}초)");
        return 0;
    }

    public static string Chunk(string group) => "ldraw_" + group;

    static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);
    static readonly Regex Unsafe = new(@"[^a-z0-9]", RegexOptions.Compiled);

    public static string PartId(string ldrawId) => "ld_" + Unsafe.Replace(ldrawId.ToLowerInvariant(), "_");

    static JObject Patch(string id, JObject t)
    {
        var o = new JObject { ["id"] = id, ["patch"] = true, ["group"] = t["group"] };
        CopyTaxonomy(t, o);
        return o;
    }

    static JObject Entry(string ldId, JObject t, LDrawConverted c)
    {
        var o = new JObject
        {
            ["id"] = PartId(ldId),
            ["type"] = "ldraw",
            ["name"] = Spaces.Replace(((string?)t["name"] ?? ldId).Trim(), " "),
            ["group"] = t["group"],
            ["w"] = c.W,
            ["d"] = c.D,
            ["hPlates"] = c.HPlates,
            ["height"] = c.Height,
            ["studs"] = c.Studs.Count == c.W * c.D && c.Studs.Count > 0 ? "all" : new JArray(c.Studs.Select(s => new JArray(s.I, s.J))),
            ["geom"] = new JObject { ["gen"] = "mesh", ["mesh"] = $"{Chunk((string)t["group"]!)}/{ldId}" },
            ["ldraw"] = ldId + ".dat",
            ["ldrawOrigin"] = new JArray(R(c.Origin.X), R(c.Origin.Y), R(c.Origin.Z)),
        };
        if (t["rb"] != null) o["rb"] = t["rb"];
        CopyTaxonomy(t, o);
        return o;
    }

    static void CopyTaxonomy(JObject t, JObject o)
    {
        o["era"] = t["era"];
        if (t["year"] != null) o["year"] = t["year"];
        if (t["series"] != null) o["series"] = t["series"];
        if (t["exclusive"] != null) o["exclusive"] = t["exclusive"];
    }

    static double R(float x) => Math.Round(x, 4);
}
