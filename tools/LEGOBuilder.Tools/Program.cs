using System.Globalization;
using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.LDraw;
using Newtonsoft.Json.Linq;

// LEGOBuilder 개발 도구. 명령:
//   colors <LDConfig.ldr> <colors.json>   LDraw 색상표 → 앱 색상표 (Resources/Colors/colors.json)
//   ldraw-import <ldraw폴더> <부품.dat> <메시이름> [meshes.json] [dx,dy,dz]
//       LDraw 부품 → 메시 (스터드 빼고) + DB 초안. meshes.json 을 주면 그 파일에 넣거나 바꿈.
//       위치: 기본은 바닥(y 최소) = 0, x · z 는 위쪽 스터드 중 가장 작은 것 = (0, 0) (스터드가 없으면 경계 최소 = −0.5). dx,dy,dz 로 더 옮김
return args switch
{
    ["colors", var input, var output] => Colors(input, output),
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

static int Usage()
{
    Console.Error.WriteLine("사용법: LEGOBuilder.Tools colors <LDConfig.ldr> <colors.json>");
    Console.Error.WriteLine("        LEGOBuilder.Tools ldraw-import <ldraw폴더> <부품.dat> <메시이름> [meshes.json] [dx,dy,dz]");
    return 1;
}
