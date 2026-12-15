using System.Globalization;
using System.Numerics;

namespace LEGOBuilder.Core.LDraw;

/// <summary>LDraw 부품을 펼친 결과: 삼각형 (앱 좌표, 시계 방향 = 앞면) + 빼 둔 스터드 · 튜브 위치</summary>
public sealed class LDrawMesh
{
    public List<Vector3> Vertices { get; } = new();
    public List<(int A, int B, int C)> Faces { get; } = new();

    /// <summary>면마다 LDraw 색 번호 (Faces 와 같은 순서). <see cref="LDrawPartReader.MainColor"/> = 부품 본래 색 (16 상속)</summary>
    public List<int> FaceColors { get; } = new();

    /// <summary>stud*.dat 참조 (이름, 위치, 위 방향인지)</summary>
    public List<(string File, Vector3 At, bool Up)> Studs { get; } = new();

    /// <summary>BFC CERTIFY 가 없는 파일 (면 방향을 믿을 수 없음)</summary>
    public List<string> Uncertified { get; } = new();
    public List<string> Missing { get; } = new();
}

/// <summary>
/// LDraw .dat 읽기 (계획서 6-4: ldraw_import 1~3 단계). 하위 파일(서브파트 · 프리미티브)을 재귀로 펼치고
/// BFC(CERTIFY CCW/CW · INVERTNEXT · 음의 행렬식)를 반영해 삼각형 방향을 맞춤.
/// 좌표: LDU ÷ 20, y 뒤집기 (LDraw 는 −y 가 위), 거울상이 되므로 삼각형 감김도 뒤집음 → 앱의 앞면 규약.
/// stud*.dat 는 메시에서 빼고 위치만 기록 (스터드는 엔진이 그림, 폴리곤 절약).
/// </summary>
public sealed class LDrawPartReader
{
    const float Ldu = 20f;

    /// <summary>LDraw 의 "본래 색" (16): 부품을 놓는 쪽이 정하는 색. 24 (모서리 색) 도 이것으로 봄</summary>
    public const int MainColor = 16;
    readonly Func<string, string?> resolve;
    readonly Dictionary<Vector3, int> vertexIndex = new();

    /// <summary>
    /// stud*.dat 를 빼지 않고 메시에 넣을지 (파일, 앱 좌표 위치, 위 방향인지). null = 모두 뺌 (기본).
    /// 엔진이 다시 그리는 윗면 스터드만 빼고 옆 · 아래 스터드 · 튜브는 모양으로 남길 때 씀.
    /// </summary>
    public Func<string, Vector3, bool, bool>? KeepStud { get; set; }

    /// <param name="resolve">파일 이름("s\3665s01.dat", "stud.dat" …) → 내용 (없으면 null)</param>
    public LDrawPartReader(Func<string, string?> resolve) => this.resolve = resolve;

    public LDrawMesh Read(string file)
    {
        var mesh = new LDrawMesh();
        vertexIndex.Clear();
        Walk(file, Matrix4x4.Identity, false, MainColor, mesh, 0);
        return mesh;
    }

    /// <summary>LDraw 라이브러리 폴더에서 찾기 (parts · p · parts/s · p/48 …, 대소문자 무시)</summary>
    public static Func<string, string?> FolderResolver(string ldrawDir) => name =>
    {
        var rel = name.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        foreach (var dir in new[] { "parts", "p", "" })
        {
            var path = Path.Combine(ldrawDir, dir, rel);
            if (File.Exists(path)) return File.ReadAllText(path);
            var lower = Path.Combine(ldrawDir, dir, rel.ToLowerInvariant());
            if (File.Exists(lower)) return File.ReadAllText(lower);
        }
        return null;
    };

    public static bool IsStud(string file)
    {
        var name = Path.GetFileName(file.Replace('\\', '/')).ToLowerInvariant();
        return name.StartsWith("stud", StringComparison.Ordinal) && name.EndsWith(".dat", StringComparison.Ordinal);
    }

    void Walk(string file, Matrix4x4 m, bool inverted, int color, LDrawMesh mesh, int depth)
    {
        if (depth > 32) return;
        var text = resolve(file);
        if (text == null) { mesh.Missing.Add(file); return; }

        var certified = false;
        var ccw = true;
        var invertNext = false;
        foreach (var raw in text.Split('\n'))
        {
            var t = raw.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length == 0) continue;
            switch (t[0])
            {
                case "0":
                    if (t.Length >= 2 && t[1] == "BFC")
                        foreach (var word in t.Skip(2))
                            switch (word)
                            {
                                case "CERTIFY": certified = true; break;
                                case "CW": ccw = false; break;
                                case "CCW": ccw = true; break;
                                case "INVERTNEXT": invertNext = true; break;
                            }
                    break;
                case "1" when t.Length >= 15:
                    var f = t.Skip(2).Take(12).Select(Num).ToArray();
                    // LDraw: p' = [a b c; d e f; g h i]·p + (x y z) → 행 벡터 행렬
                    var local = new Matrix4x4(f[3], f[6], f[9], 0, f[4], f[7], f[10], 0, f[5], f[8], f[11], 0, f[0], f[1], f[2], 1);
                    var world = local * m;
                    var sub = string.Join(" ", t.Skip(14));
                    var inv = inverted ^ invertNext ^ (local.GetDeterminant() < 0);
                    invertNext = false;
                    var stud = false;
                    if (IsStud(sub))
                    {
                        var at = Convert(Vector3.Transform(Vector3.Zero, world));
                        var up = Vector3.TransformNormal(-Vector3.UnitY, world).Y < 0; // LDraw −y = 위
                        stud = KeepStud == null || !KeepStud(sub, at, up);
                        if (stud) mesh.Studs.Add((sub, at, up));
                    }
                    if (!stud) Walk(sub, world, inv, Color(t[1], color), mesh, depth + 1);
                    break;
                case "3" when t.Length >= 11:
                    Face(mesh, m, t, 3, certified, ccw, inverted, Color(t[1], color));
                    invertNext = false;
                    break;
                case "4" when t.Length >= 14:
                    Face(mesh, m, t, 4, certified, ccw, inverted, Color(t[1], color));
                    invertNext = false;
                    break;
            }
        }
        if (!certified) mesh.Uncertified.Add(file);
    }

    /// <summary>줄의 색: 16 · 24 · 읽을 수 없는 값 (직접 색 0x2RRGGBB 등) = 위에서 물려받은 색</summary>
    static int Color(string text, int inherited) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var c) && c != MainColor && c != 24 ? c : inherited;

    void Face(LDrawMesh mesh, Matrix4x4 m, string[] t, int n, bool certified, bool ccw, bool inverted, int color)
    {
        var p = new int[n];
        for (var k = 0; k < n; k++)
        {
            var v = new Vector3(Num(t[2 + 3 * k]), Num(t[3 + 3 * k]), Num(t[4 + 3 * k]));
            p[k] = Vertex(mesh, Convert(Vector3.Transform(v, m)));
        }
        // LDraw 도 좌수계(−y 위, +z 앞)라 y 만 뒤집으면 거울상 → 감김을 한 번 뒤집어야 앱의 앞면 (cross(b−a, c−a) 바깥)
        var flip = !((certified && !ccw) ^ inverted);
        Add(mesh, p[0], p[1], p[2], flip, color);
        if (n == 4) Add(mesh, p[0], p[2], p[3], flip, color);
    }

    static void Add(LDrawMesh mesh, int a, int b, int c, bool flip, int color)
    {
        if (a == b || b == c || a == c) return;
        mesh.Faces.Add(flip ? (a, c, b) : (a, b, c));
        mesh.FaceColors.Add(color);
    }

    int Vertex(LDrawMesh mesh, Vector3 v)
    {
        var key = new Vector3(MathF.Round(v.X, 4), MathF.Round(v.Y, 4), MathF.Round(v.Z, 4));
        if (!vertexIndex.TryGetValue(key, out var i))
        {
            i = mesh.Vertices.Count;
            mesh.Vertices.Add(key);
            vertexIndex[key] = i;
        }
        return i;
    }

    static Vector3 Convert(Vector3 ldu) => new(ldu.X / Ldu, -ldu.Y / Ldu, ldu.Z / Ldu);

    static float Num(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
}
