using System.Numerics;

namespace LEGOBuilder.Core.LDraw;

/// <summary>LDraw 부품 하나를 앱 부품으로 바꾼 결과: 메시 (앱 로컬 좌표) + 칸 크기 · 높이 · 윗면 스터드 + LDraw 원점 위치</summary>
public sealed record LDrawConverted(
    List<Vector3> Vertices, List<(int A, int B, int C)> Faces,
    int W, int D, int HPlates, float Height, List<(int I, int J)> Studs, Vector3 Origin);

/// <summary>
/// LDraw .dat → 앱 부품 (도구 ldraw-pack, LDraw 부품 수천 개를 DB 에 넣을 때).
///   1) 스터드를 다 빼고 읽어 본체 경계 · 윗면 높이를 잼
///   2) 윗면 높이에 있는 위쪽 스터드 (stud · stud2 · stud2a · stud6 …) = 엔진이 다시 그리는 스터드 → 그 격자에 칸을 맞춤
///      (스터드가 없으면 본체 경계 최소 = −0.5 가 되게)
///   3) 그 스터드만 빼고 다시 읽음 → 옆 · 아래 스터드와 튜브는 모양으로 남음 (SNOT 브릭)
/// 로컬 좌표: 본체 x∈[−0.5, W−0.5] · z∈[−0.5, D−0.5], 바닥 y = 0, 스터드 (i, j) 는 정수 칸.
/// </summary>
public static class LDrawPartImport
{
    static readonly HashSet<string> TopStudFiles = new(StringComparer.OrdinalIgnoreCase)
        { "stud.dat", "stud2.dat", "stud2a.dat", "stud6.dat", "stud6a.dat" };

    const float Eps = 0.03f;

    public static LDrawConverted? Convert(Func<string, string?> resolve, string file, float plateH)
    {
        var first = new LDrawPartReader(resolve).Read(file);
        if (first.Vertices.Count == 0) return null;
        var lo = first.Vertices.Aggregate(Vector3.Min);
        var hi = first.Vertices.Aggregate(Vector3.Max);
        var top = hi.Y;

        bool IsEngineStud(string f, Vector3 at, bool up) =>
            up && TopStudFiles.Contains(Path.GetFileName(f.Replace('\\', '/'))) && MathF.Abs(at.Y - top) < Eps;

        var engine = first.Studs.Where(s => IsEngineStud(s.File, s.At, s.Up)).Select(s => s.At).ToList();
        // 격자 맞춤: 스터드가 있으면 첫 스터드가 정수 칸에, 없으면 경계 최소 + 0.5 가 정수에
        var lattice = engine.Count > 0
            ? new Vector2(Frac(engine[0].X), Frac(engine[0].Z))
            : new Vector2(Frac(lo.X + 0.5f), Frac(lo.Z + 0.5f));
        var kx = MathF.Round(lo.X - lattice.X + 0.5f);
        var kz = MathF.Round(lo.Z - lattice.Y + 0.5f);
        var shift = new Vector3(-lattice.X - kx, -lo.Y, -lattice.Y - kz);

        bool OnGrid(Vector3 at) =>
            MathF.Abs(Frac(at.X + shift.X)) < Eps && MathF.Abs(Frac(at.Z + shift.Z)) < Eps;

        var w = Math.Max(1, (int)MathF.Ceiling(hi.X + shift.X + 0.5f - 0.1f));
        var d = Math.Max(1, (int)MathF.Ceiling(hi.Z + shift.Z + 0.5f - 0.1f));
        var height = MathF.Round(top - lo.Y, 4);
        var studs = engine.Where(OnGrid)
            .Select(a => (I: (int)MathF.Round(a.X + shift.X), J: (int)MathF.Round(a.Z + shift.Z)))
            .Where(s => s.I >= 0 && s.I < w && s.J >= 0 && s.J < d)
            .Distinct().OrderBy(s => s.I).ThenBy(s => s.J).ToList();

        // 2번째 읽기: 엔진 스터드 (윗면 · 격자 위) 만 빼고 나머지 스터드는 모양으로
        var reader = new LDrawPartReader(resolve) { KeepStud = (f, at, up) => !(IsEngineStud(f, at, up) && OnGrid(at)) };
        var mesh = reader.Read(file);
        var vertices = mesh.Vertices.Select(v => v + shift).ToList();
        return new LDrawConverted(vertices, mesh.Faces.ToList(), w, d,
            Math.Max(1, (int)MathF.Round(height / plateH)), height, studs, shift);
    }

    /// <summary>소수 부분을 −0.5 ~ 0.5 로 (0.5 칸 어긋난 격자도 맞춤)</summary>
    static float Frac(float v) => v - MathF.Round(v);
}
