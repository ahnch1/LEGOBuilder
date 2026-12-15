using System.Globalization;
using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.LDraw;
using LEGOBuilder.Core.Taxonomy;
using Newtonsoft.Json.Linq;

// LEGOBuilder 개발 도구. 명령:
//   colors <LDConfig.ldr> <colors.json>   LDraw 색상표 → 앱 색상표 (Resources/Colors/colors.json)
//   ldraw-import <ldraw폴더> <부품.dat> <메시이름> [meshes.json] [dx,dy,dz]
//       LDraw 부품 → 메시 (스터드 빼고) + DB 초안. meshes.json 을 주면 그 파일에 넣거나 바꿈.
//       위치: 기본은 바닥(y 최소) = 0, x · z 는 위쪽 스터드 중 가장 작은 것 = (0, 0) (스터드가 없으면 경계 최소 = −0.5). dx,dy,dz 로 더 옮김
//   categorize <ldraw폴더> <rebrickable폴더> <taxonomy.json> [missing.csv]
//       LDraw 부품 (parts/*.dat) 을 Rebrickable 자료로 분류 (doc/Lego_Category.md): 앱 묶음 · 시대 · 공용/테마 전용 · 클래식 시리즈
//   ldraw-pack <ldraw폴더> <taxonomy.json> <Resources/Parts 폴더> [최대삼각형]
//       분류에서 쌓기용 부품을 골라 parts_ldraw.json + LDraw/ldraw_묶음.bytes (기존 parts_basic · parts_special 과 겹치면 분류만 덧씀)
//   figure-pack <ldraw폴더> <figure_options.json> <Resources 폴더>
//       피규어 갤러리 부위 선택지 (data/figure_options.json) → Figures/figure_parts.json + Parts/LDraw/ldraw_minifig.bytes
return args switch
{
    ["ldraw-pack", var dir, var taxonomy, var outDir] => LDrawPack.Run(dir, taxonomy, outDir, ExistingPacks(outDir), 40000),
    ["ldraw-pack", var dir, var taxonomy, var outDir, var maxTris] => LDrawPack.Run(dir, taxonomy, outDir, ExistingPacks(outDir), int.Parse(maxTris, CultureInfo.InvariantCulture)),
    ["figure-pack", var dir, var options, var resources] => FigurePack.Run(dir, options, resources),
    ["colors", var input, var output] => Colors(input, output),
    ["categorize", var ldraw, var rebrickable, var output] => Categorize(ldraw, rebrickable, output, null),
    ["categorize", var ldraw, var rebrickable, var output, var missing] => Categorize(ldraw, rebrickable, output, missing),
    ["ldraw-import", var dir, var part, var name] => LDrawImport(dir, part, name, null, null),
    ["ldraw-import", var dir, var part, var name, var into] => LDrawImport(dir, part, name, into, null),
    ["ldraw-import", var dir, var part, var name, var into, var offset] => LDrawImport(dir, part, name, into, offset),
    _ => Usage(),
};

static int Colors(string input, string output)
{
    var text = File.ReadAllText(input);
    var update = text.Split('\n').FirstOrDefault(l => l.Contains("!LDRAW_ORG"))?.Trim().Split(' ').LastOrDefault() ?? "";
    var table = new ColorTable(LDConfigReader.Read(text), Palette.CommonCodes, $"LDConfig.ldr {update}".Trim());
    var missing = Palette.CommonCodes.Where(c => !table.TryGet(c, out _)).ToList();
    if (missing.Count > 0) Console.Error.WriteLine($"경고: 자주 쓰는 색 중 없는 번호 {string.Join(", ", missing)}");
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
    File.WriteAllText(output, table.ToJson(
        "Colour definitions from the LDraw Parts Library LDConfig.ldr (ldraw.org), CC BY 4.0. " +
        "LEGO is a trademark of the LEGO Group, which does not sponsor or endorse this project."));
    Console.WriteLine($"{output}: {table.All.Count}색 ({table.Source})");
    return 0;
}

static int LDrawImport(string dir, string part, string name, string? into, string? offsetText)
{
    var mesh = new LDrawPartReader(LDrawPartReader.FolderResolver(dir)).Read(part);
    if (mesh.Missing.Count > 0) Console.Error.WriteLine($"경고: 없는 파일 {string.Join(", ", mesh.Missing.Distinct())}");
    if (mesh.Uncertified.Count > 0) Console.Error.WriteLine($"경고: BFC 인증 없는 파일 (면 방향 불확실) {string.Join(", ", mesh.Uncertified.Distinct())}");
    if (mesh.Vertices.Count == 0) { Console.Error.WriteLine("삼각형 없음"); return 1; }

    var min = mesh.Vertices.Aggregate(Vector3.Min);
    var upStuds = mesh.Studs.Where(s => s.Up && Path.GetFileName(s.File).ToLowerInvariant() is "stud.dat" or "stud2.dat" or "stud2a.dat").ToList();
    var shift = new Vector3(0f, -min.Y, 0f);
    if (upStuds.Count > 0)
    {
        shift.X = -upStuds.Min(s => s.At.X);
        shift.Z = -upStuds.Min(s => s.At.Z);
    }
    else
    {
        shift.X = -0.5f - min.X;
        shift.Z = -0.5f - min.Z;
    }
    if (offsetText != null)
    {
        var o = offsetText.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        shift += new Vector3(o[0], o[1], o[2]);
    }

    var v = mesh.Vertices.Select(p => p + shift).ToList();
    var (lo, hi) = (v.Aggregate(Vector3.Min), v.Aggregate(Vector3.Max));
    var vol = mesh.Faces.Sum(f => Vector3.Dot(v[f.A], Vector3.Cross(v[f.B], v[f.C]))) / 6f;
    var entry = new JObject
    {
        ["v"] = new JArray(v.Select(p => new JArray(R(p.X), R(p.Y), R(p.Z)))),
        ["f"] = new JArray(mesh.Faces.Select(f => new JArray(f.A, f.B, f.C))),
    };

    Console.WriteLine($"{name}: 정점 {v.Count} · 삼각형 {mesh.Faces.Count} · 부피 {vol:F3}{(vol < 0 ? " (음수: 면 방향 뒤집힘?)" : "")}");
    Console.WriteLine($"경계 x[{lo.X:F2}, {hi.X:F2}] y[{lo.Y:F2}, {hi.Y:F2}] z[{lo.Z:F2}, {hi.Z:F2}]");
    var studs = upStuds.Select(s => s.At + shift).Select(p => (I: (int)MathF.Round(p.X), J: (int)MathF.Round(p.Z))).Distinct().ToList();
    var draft = new JObject
    {
        ["id"] = name,
        ["type"] = "special",
        ["w"] = (int)MathF.Round(hi.X - lo.X),
        ["d"] = (int)MathF.Round(hi.Z - lo.Z),
        ["hPlates"] = (int)MathF.Round(hi.Y / 0.4f),
        ["height"] = R(hi.Y),
        ["geom"] = new JObject { ["gen"] = "mesh", ["mesh"] = name },
        ["studs"] = new JArray(studs.Select(s => new JArray(s.I, s.J))),
        ["ldraw"] = Path.GetFileName(part),
    };
    Console.WriteLine("DB 초안 (관절 · 색 슬롯 · 소켓은 손으로):");
    Console.WriteLine(draft.ToString(Newtonsoft.Json.Formatting.None));
    var other = mesh.Studs.Count - upStuds.Count;
    if (other > 0) Console.WriteLine($"그 밖의 stud*.dat {other}개 (아랫면 튜브 등): {string.Join(", ", mesh.Studs.Except(upStuds).Select(s => Path.GetFileName(s.File)).Distinct())}");

    if (into != null)
    {
        var root = File.Exists(into) ? JObject.Parse(File.ReadAllText(into)) : new JObject { ["format"] = "lego-meshes", ["version"] = 1, ["meshes"] = new JObject() };
        ((JObject)root["meshes"]!)[name] = entry;
        File.WriteAllText(into, root.ToString(Newtonsoft.Json.Formatting.None));
        Console.WriteLine($"→ {into} 에 '{name}' 넣음");
    }
    else Console.WriteLine(entry.ToString(Newtonsoft.Json.Formatting.None));
    return 0;
}

static double R(float x) => Math.Round(x, 4);

static string[] ExistingPacks(string partsDir) =>
    new[] { "parts_basic.json", "parts_special.json" }.Select(f => Path.Combine(partsDir, f)).Where(File.Exists).ToArray();

static int Categorize(string ldrawDir, string rebrickableDir, string output, string? missingPath)
{
    var watch = System.Diagnostics.Stopwatch.StartNew();
    var headers = TaxonomyFiles.LoadLDraw(ldrawDir);
    Console.WriteLine($"LDraw: parts/*.dat {headers.Count}개, 쓸 수 있는 것 {headers.Count(h => h.Usable)}개 ({watch.Elapsed.TotalSeconds:F0}초)");
    var rb = TaxonomyFiles.LoadRebrickable(rebrickableDir, Console.WriteLine);
    Console.WriteLine($"Rebrickable 읽음 ({watch.Elapsed.TotalSeconds:F0}초)");
    var entries = PartTaxonomy.Build(headers, rb);

    var parts = entries.Where(e => !e.Shortcut).ToList();
    Console.WriteLine($"분류 {entries.Count}개 (부품 {parts.Count} · 묶음 {entries.Count - parts.Count})");
    Console.WriteLine("찾은 방법: " + string.Join(", ", entries.GroupBy(e => e.Match).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
    Console.WriteLine("앱 묶음 (무늬 없는 부품 / 전체):");
    foreach (var g in PartGroups.All)
        Console.WriteLine($"  {g.Label,-10} {(g.Build ? "쌓기" : "제외")}  {parts.Count(e => e.Group == g && e.PatternOf == null),5} / {entries.Count(e => e.Group == g),5}");
    var build = parts.Where(e => e.Group.Build && e.PatternOf == null).ToList();
    Console.WriteLine($"쌓기용 · 무늬 없는 부품: {build.Count}개");
    Console.WriteLine("  시대: " + string.Join(", ", build.GroupBy(e => e.Era).OrderBy(g => g.Key).Select(g => $"{EraRules.Name(g.Key)} {g.Count()}")));
    Console.WriteLine($"  공용 {build.Count(e => e.Themes.Common)} · 테마 전용 {build.Count(e => e.Themes.Exclusive != null)} · 세트 기록 없음 {build.Count(e => e.Themes.Sets == 0)}");
    Console.WriteLine("  클래식 시리즈: " + string.Join(", ", PartTaxonomy.ClassicSeries.Values.Select(s =>
        $"{PartTaxonomy.SeriesLabel(s)} {build.Count(e => e.Series.Contains(s))} (전용 {build.Count(e => e.Themes.Exclusive == s)})")));

    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
    File.WriteAllText(output, TaxonomyFiles.ToJson(entries,
        "LDraw Parts Library (ldraw.org, CC BY 4.0) + Rebrickable downloads (rebrickable.com/downloads). Generated by LEGOBuilder.Tools categorize."));
    Console.WriteLine($"→ {output} ({new FileInfo(output).Length / 1024} KB)");
    if (missingPath != null)
    {
        File.WriteAllText(missingPath, TaxonomyFiles.MissingReport(entries, rb));
        Console.WriteLine($"→ {missingPath} (Rebrickable 못 찾음 {entries.Count(e => e.Rebrickable == null)} + LDraw 없는 Rebrickable 부품 상위)");
    }
    Console.WriteLine($"끝 ({watch.Elapsed.TotalSeconds:F0}초)");
    return 0;
}

static int Usage()
{
    Console.Error.WriteLine("사용법: LEGOBuilder.Tools colors <LDConfig.ldr> <colors.json>");
    Console.Error.WriteLine("        LEGOBuilder.Tools ldraw-import <ldraw폴더> <부품.dat> <메시이름> [meshes.json] [dx,dy,dz]");
    Console.Error.WriteLine("        LEGOBuilder.Tools categorize <ldraw폴더> <rebrickable폴더> <taxonomy.json> [missing.csv]");
    Console.Error.WriteLine("        LEGOBuilder.Tools ldraw-pack <ldraw폴더> <taxonomy.json> <Resources/Parts 폴더> [최대삼각형]");
    Console.Error.WriteLine("        LEGOBuilder.Tools figure-pack <ldraw폴더> <figure_options.json> <Resources 폴더>");
    return 1;
}
