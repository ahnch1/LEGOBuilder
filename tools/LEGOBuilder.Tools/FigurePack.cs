using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using LEGOBuilder.Core.Figures;
using LEGOBuilder.Core.Geometry;
using LEGOBuilder.Core.LDraw;
using Newtonsoft.Json.Linq;

/// <summary>
/// figure-pack: data/figure_options.json (부위 선택지) → Resources/Figures/figure_parts.json + Resources/Parts/LDraw/ldraw_minifig.bytes.
/// LDraw 미니피규어 부품을 표준 조립 자리 (몸통 원점 기준, 973c01 · 3815c01 의 위치) 에 놓고 읽어서 피규어 좌표 메시로 만듦:
///   발바닥 y = 0, x 를 0.5 옮겨 두 다리 = 스터드 (0, 0) · (1, 0). 색 16 인 면 = 부위 색 조각, 무늬 색 (0 검정 …) = 고정 색 조각.
/// </summary>
static class FigurePack
{
    public const string Chunk = "ldraw_minifig";

    /// <summary>조립 자리: LDraw 위치 (LDU) · 3×3 행렬 (행 순서 a b c / d e f / g h i)</summary>
    static readonly Dictionary<string, (Vector3 T, float[] M)> Frames = new()
    {
        ["hair"] = (new Vector3(0, -24, 0), Identity),
        ["head"] = (new Vector3(0, -24, 0), Identity),
        ["torso"] = (Vector3.Zero, Identity),
        ["arm_r"] = (new Vector3(-15.552f, 9, 0), new[] { 0.985f, -0.17f, 0, 0.17f, 0.985f, 0, 0, 0, 1 }),
        ["arm_l"] = (new Vector3(15.552f, 9, 0), new[] { 0.985f, 0.17f, 0, -0.17f, 0.985f, 0, 0, 0, 1 }),
        ["hand_r"] = (new Vector3(-23.6904f, 26.774f, -9.8982f), new[] { 0.985f, -0.1202f, 0.1202f, 0.17f, 0.6964f, -0.6964f, 0, 0.707f, 0.707f }),
        ["hand_l"] = (new Vector3(23.6904f, 26.774f, -9.8982f), new[] { 0.985f, 0.1202f, -0.1202f, -0.17f, 0.6964f, -0.6964f, 0, 0.707f, 0.707f }),
        ["hips"] = (new Vector3(0, 32, 0), Identity),
        ["legs"] = (new Vector3(0, 44, 0), Identity),
    };

    static float[] Identity => new[] { 1f, 0, 0, 0, 1, 0, 0, 0, 1 };

    /// <summary>부위의 기본 자리 (parts 를 안 적은 선택지)</summary>
    static readonly Dictionary<string, (string Role, string Frame)> SlotMain = new()
    {
        ["hair"] = ("hair", "hair"), ["face"] = ("head", "head"), ["torso"] = ("torso", "torso"),
        ["legs"] = ("legs", "legs"), ["left"] = ("left", "hand_l"), ["right"] = ("right", "hand_r"),
    };

    /// <summary>"color" 하나가 칠하는 부위 색</summary>
    static readonly Dictionary<string, string[]> ColorRoles = new()
    {
        ["hair"] = new[] { "hair" }, ["face"] = new[] { "head" }, ["torso"] = new[] { "torso", "arms" },
        ["legs"] = new[] { "hips", "legs" }, ["left"] = new[] { "left" }, ["right"] = new[] { "right" },
    };

    sealed record PartRef(string File, string Role, string Frame, string? Line);

    public static int Run(string ldrawDir, string optionsPath, string resourcesDir)
    {
        var folder = LDrawPartReader.FolderResolver(ldrawDir);
        var config = JObject.Parse(File.ReadAllText(optionsPath));
        var meshes = new Dictionary<string, (List<Vector3> V, List<(int, int, int)> F)>(StringComparer.Ordinal);
        var built = new Dictionary<string, List<(FigurePiece Piece, float Top)>>(StringComparer.Ordinal);

        // 발바닥 높이: 기본 다리 (3816c) 의 가장 낮은 점
        var legs = Read(folder, Line(16, "legs", null, "3816c.dat"));
        var shift = new Vector3(0.5f, -legs.Vertices.Min(v => v.Y), 0f);
        Console.WriteLine($"발바닥 y = {-shift.Y:F3} → 0, x + 0.5");

        var result = new List<(string Slot, FigureOption Option)>();
        var missing = new List<string>();
        foreach (var (slot, _, _) in FigureCatalog.SlotDefs)
        {
            foreach (var o in (config["slots"]?[slot] as JArray ?? new JArray()).OfType<JObject>())
            {
                var id = (string)o["id"]!;
                var refs = Refs(slot, id, o);
                var pieces = new List<FigurePiece>();
                var top = 0f;
                foreach (var r in refs)
                {
                    var key = $"{r.Frame}|{r.File}|{r.Line}";
                    if (!built.TryGetValue(key, out var list))
                    {
                        var line = r.Line ?? Line(16, r.Frame, null, r.File + ".dat");
                        var mesh = Read(folder, line);
                        if (mesh.Missing.Count > 0) missing.AddRange(mesh.Missing.Select(m => $"{slot}/{id}: {m}"));
                        built[key] = list = Split(mesh, shift, Name(r), r.Role, meshes);
                    }
                    pieces.AddRange(list.Select(x => x.Piece));
                    top = Math.Max(top, list.Count > 0 ? list.Max(x => x.Top) : 0f);
                }
                var colors = new Dictionary<string, string>(StringComparer.Ordinal);
                if ((string?)o["color"] is { } c) foreach (var role in ColorRoles[slot]) colors[role] = c;
                if (o["colors"] is JObject cs) foreach (var p in cs.Properties()) colors[p.Name] = p.Value.ToString();
                var option = new FigureOption(id, (string?)o["name"] ?? id, top, pieces, colors);
                result.Add((slot, option));
                Console.WriteLine($"  {slot,-6} {id,-10} {option.Name,-10} 조각 {pieces.Count} · 높이 {top:F2}");
            }
        }
        if (missing.Count > 0) { Console.Error.WriteLine("없는 LDraw 파일:\n  " + string.Join("\n  ", missing.Distinct())); return 1; }

        var packDir = Path.Combine(resourcesDir, "Parts", "LDraw");
        Directory.CreateDirectory(packDir);
        var bytes = MeshPack.Write(meshes.Select(kv => (kv.Key, (IReadOnlyList<Vector3>)kv.Value.V, (IReadOnlyList<(int, int, int)>)kv.Value.F)));
        File.WriteAllBytes(Path.Combine(packDir, Chunk + ".bytes"), bytes);
        var figDir = Path.Combine(resourcesDir, "Figures");
        Directory.CreateDirectory(figDir);
        var catalogPath = Path.Combine(figDir, "figure_parts.json");
        File.WriteAllText(catalogPath, FigureCatalog.ToJson(result,
            "Minifig part geometry converted from the LDraw Parts Library (www.ldraw.org), CC BY 4.0."));
        Console.WriteLine($"→ {catalogPath} (선택지 {result.Count}개) · {Chunk}.bytes (메시 {meshes.Count}개 · 삼각형 {meshes.Values.Sum(m => m.F.Count):N0} · {bytes.Length / 1024:N0} KB)");
        return 0;
    }

    /// <summary>선택지 → 놓을 LDraw 부품들 (상체는 팔 · 손을 붙임)</summary>
    static List<PartRef> Refs(string slot, string id, JObject o)
    {
        var list = new List<PartRef>();
        if (id == "none") return list;
        var (mainRole, mainFrame) = SlotMain[slot];
        if (o["parts"] is JArray parts)
            foreach (var p in parts.Select(t => (string)t!))
            {
                var m = Regex.Match(p, @"^([^:@]+):([a-z]+)(?:@([a-z_]+))?$");
                if (!m.Success) throw new InvalidDataException($"{slot}/{id}: parts 항목 '{p}' (형식 파일:부위색[@자리])");
                var role = m.Groups[2].Value;
                list.Add(new PartRef(m.Groups[1].Value, role, m.Groups[3].Success ? m.Groups[3].Value : role, null));
            }
        else if (o["m"] is JArray m)
        {
            // 자리 안에서 돌림 (방패를 세우는 등): m = 3×3 행렬 9개, at = 위치 (LDU)
            var rot = m.Select(t => (float)t).ToArray();
            var at = o["at"] is JArray a ? new Vector3((float)a[0], (float)a[1], (float)a[2]) : Vector3.Zero;
            list.Add(new PartRef(id, mainRole, mainFrame, Line(16, mainFrame, (at, rot), id + ".dat")));
        }
        else list.Add(new PartRef(id, mainRole, mainFrame, null));

        var frame = list.Count > 0 ? list[0].Frame : mainFrame;
        foreach (var (e, i) in (o["extra"] as JArray ?? new JArray()).Select((t, i) => ((string)t!, i)))
        {
            var t = e.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length < 14) throw new InvalidDataException($"{slot}/{id}: extra '{e}' (색 x y z a b c d e f g h i 파일)");
            var f = t.Skip(1).Take(12).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            list.Add(new PartRef($"{Path.GetFileNameWithoutExtension(t[13])}x{i}", mainRole, frame,
                Line(int.Parse(t[0], CultureInfo.InvariantCulture), frame, (new Vector3(f[0], f[1], f[2]), f.Skip(3).ToArray()), t[13])));
        }
        if (slot == "torso")
        {
            list.Add(new PartRef("3818", "arms", "arm_r", null));
            list.Add(new PartRef("3819", "arms", "arm_l", null));
            list.Add(new PartRef("3820", "hands", "hand_r", null));
            list.Add(new PartRef("3820", "hands", "hand_l", null));
        }
        return list;
    }

    /// <summary>자리 × (부품 안 위치) → LDraw 줄 하나</summary>
    static string Line(int color, string frame, (Vector3 T, float[] M)? local, string file)
    {
        var (t, m) = Frames[frame];
        if (local is { } l)
        {
            var mm = new float[9];
            for (var r = 0; r < 3; r++)
                for (var c = 0; c < 3; c++)
                    mm[r * 3 + c] = m[r * 3] * l.M[c] + m[r * 3 + 1] * l.M[3 + c] + m[r * 3 + 2] * l.M[6 + c];
            t = new Vector3(
                m[0] * l.T.X + m[1] * l.T.Y + m[2] * l.T.Z + t.X,
                m[3] * l.T.X + m[4] * l.T.Y + m[5] * l.T.Z + t.Y,
                m[6] * l.T.X + m[7] * l.T.Y + m[8] * l.T.Z + t.Z);
            m = mm;
        }
        string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
        return $"1 {color} {F(t.X)} {F(t.Y)} {F(t.Z)} {string.Join(" ", m.Select(F))} {file}";
    }

    static LDrawMesh Read(Func<string, string?> folder, string line)
    {
        const string root = "__figure__.dat";
        var reader = new LDrawPartReader(n => n == root ? "0 BFC CERTIFY CCW\n" + line + "\n" : folder(n)) { KeepStud = (_, _, _) => true };
        return reader.Read(root);
    }

    static string Name(PartRef r) => $"{r.Frame}_{Regex.Replace(r.File.ToLowerInvariant(), "[^a-z0-9]", "_")}";

    /// <summary>색마다 메시 하나로 나눔: 16 = 부위 색 조각, 나머지 = 고정 색 조각 (이름 뒤에 _c번호)</summary>
    static List<(FigurePiece Piece, float Top)> Split(LDrawMesh mesh, Vector3 shift, string name, string role,
        Dictionary<string, (List<Vector3> V, List<(int, int, int)> F)> meshes)
    {
        var result = new List<(FigurePiece, float)>();
        foreach (var group in Enumerable.Range(0, mesh.Faces.Count).GroupBy(i => mesh.FaceColors[i]).OrderBy(g => g.Key == LDrawPartReader.MainColor ? -1 : g.Key))
        {
            var main = group.Key == LDrawPartReader.MainColor;
            var meshName = main ? name : $"{name}_c{group.Key}";
            var map = new Dictionary<int, int>();
            var v = new List<Vector3>();
            var f = new List<(int, int, int)>();
            int Map(int i)
            {
                if (!map.TryGetValue(i, out var j)) { map[i] = j = v.Count; v.Add(mesh.Vertices[i] + shift); }
                return j;
            }
            foreach (var i in group)
            {
                var (a, b, c) = mesh.Faces[i];
                f.Add((Map(a), Map(b), Map(c)));
            }
            meshes[meshName] = (v, f);
            result.Add((new FigurePiece($"{Chunk}/{meshName}", main ? role : null, group.Key), v.Max(p => p.Y)));
        }
        return result;
    }
}
