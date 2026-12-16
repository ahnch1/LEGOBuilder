using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Rules;

namespace LEGOBuilder.Core.Editing;

/// <summary>
/// 여러 블록 한꺼번에 (박스 선택, M8): 지우기 · 칠하기 · 옮기기 · 90° 돌리기 · 복제. 각각 되돌리기 한 번.
/// 옮기기 · 돌리기 · 복제는 먼저 Check… 로 결과를 미리 볼 수 있음 (끌어서 옮기는 중 고스트).
/// </summary>
public sealed partial class ModelEditor
{
    /// <summary>골라 둔 블록 중 아직 모델에 있는 것 (되돌리기 등으로 바뀐 것은 빠짐)</summary>
    public List<BrickInstance> Alive(IEnumerable<BrickInstance> bricks) => bricks.Where(index.Contains).Distinct(BrickIndex.ReferenceComparer.Instance).ToList();

    /// <summary>seed 와 같은 부품 (samePart) · 같은 색 (sameColor) 인 블록 전부 (보이는 것만)</summary>
    public List<BrickInstance> Similar(BrickInstance seed, bool samePart, bool sameColor) =>
        Model.Bricks.Where(b => IsVisible(b) && (!samePart || b.Part == seed.Part) && (!sameColor || b.Color == seed.Color)).ToList();

    /// <summary>한꺼번에 지우기. 반환 = 지운 개수</summary>
    public int RemoveMany(IEnumerable<BrickInstance> bricks)
    {
        // 뒤 자리부터 지워야 앞 자리 번호가 그대로
        var changes = Alive(bricks).Select(b => new Change(IndexOf(b), b, null)).OrderByDescending(c => c.Index).ToArray();
        Do(changes);
        return changes.Length;
    }

    /// <summary>한꺼번에 칠하기 (부위 색은 지움). 반환 = 새 블록들 (색이 같던 것도 포함, 고른 것 유지용)</summary>
    public List<BrickInstance> RecolorMany(IEnumerable<BrickInstance> bricks, LegoColor color)
    {
        var result = new List<BrickInstance>();
        var changes = new List<Change>();
        foreach (var b in Alive(bricks))
        {
            if (b.Color == color && b.Slots == null) { result.Add(b); continue; }
            var nb = b with { Color = color, Slots = null };
            changes.Add(new Change(IndexOf(b), b, nb));
            result.Add(nb);
        }
        Do(changes.ToArray());
        return result;
    }

    /// <summary>옮긴 결과 미리 보기 (모델은 그대로): dx · dz 스터드, dy 플레이트. 못 옮기면 reason (반환은 그래도 옮긴 자리)</summary>
    public List<BrickInstance> CheckMove(IEnumerable<BrickInstance> bricks, float dx, int dy, float dz, out string? reason)
    {
        var olds = Alive(bricks);
        var news = olds.Select(b => Shifted(b, dx, dy, dz)).ToList();
        reason = olds.Count == 0 ? "고른 블록 없음" : Check(olds, news);
        return news;
    }

    /// <summary>
    /// 한꺼번에 옮기기: dx · dz 스터드, dy 플레이트. 하나라도 다른 블록과 겹치거나 바닥 아래로 가면 옮기지 않음 (reason).
    /// 자유 모드가 꺼져 있으면 옮긴 무리 중 하나는 바닥이나 무리 밖 블록에 맞물려야 함. 반환 = 옮긴 블록들 (못 옮기면 null)
    /// </summary>
    public List<BrickInstance>? Move(IEnumerable<BrickInstance> bricks, float dx, int dy, float dz, out string? reason)
    {
        var olds = Alive(bricks);
        if (olds.Count == 0) { reason = "고른 블록 없음"; return null; }
        return Replace(olds, olds.Select(b => Shifted(b, dx, dy, dz)).ToList(), out reason);
    }

    /// <summary>
    /// 무리를 위에서 보아 90° × quarters 만큼 돌림 (양수 = 시계 방향, 블록 회전 r 도 2칸씩).
    /// 중심은 무리 바닥 경계의 가운데를 격자에 맞춘 점 (정수 또는 둘 다 .5) 이라 돌린 뒤에도 스터드가 격자에 맞음
    /// </summary>
    public List<BrickInstance> CheckRotate(IEnumerable<BrickInstance> bricks, int quarters, out string? reason)
    {
        var olds = Alive(bricks);
        var news = Rotated(olds, quarters);
        reason = olds.Count == 0 ? "고른 블록 없음" : Check(olds, news);
        return news;
    }

    public List<BrickInstance>? RotateMany(IEnumerable<BrickInstance> bricks, int quarters, out string? reason)
    {
        var olds = Alive(bricks);
        if (olds.Count == 0) { reason = "고른 블록 없음"; return null; }
        return Replace(olds, Rotated(olds, quarters), out reason);
    }

    /// <summary>복제: 무리를 (dx, dy, dz) 떨어진 곳에 하나 더 놓음 (원본은 그대로). 반환 = 새 블록들 (못 놓으면 null)</summary>
    public List<BrickInstance>? DuplicateMany(IEnumerable<BrickInstance> bricks, float dx, int dy, float dz, out string? reason)
    {
        var olds = Alive(bricks);
        if (olds.Count == 0) { reason = "고른 블록 없음"; return null; }
        var news = olds.Select(b => Shifted(b, dx, dy, dz)).ToList();
        reason = Check(Array.Empty<BrickInstance>(), news);
        if (reason != null) return null;
        var start = Model.Bricks.Count;
        Do(news.Select((n, k) => new Change(start + k, null, n)).ToArray());
        return news;
    }

    /// <summary>격자 값 (소수 4자리, −0 은 0 으로: JSON 에 "-0" 이 안 나오게)</summary>
    static float Snap(float v) => PlacementSolver.Round4(v) + 0f;

    static BrickInstance Shifted(BrickInstance b, float dx, int dy, float dz) =>
        b with { X = Snap(b.X + dx), Y = b.Y + dy, Z = Snap(b.Z + dz) };

    List<BrickInstance> Rotated(List<BrickInstance> olds, int quarters)
    {
        if (olds.Count == 0) return olds;
        var bounds = Bounds3.Empty;
        foreach (var b in olds)
            bounds = bounds.Encapsulate(Placement.WorldBounds(new Vector3(-0.5f, 0f, -0.5f), new Vector3(b.Part.W - 0.5f, 0f, b.Part.D - 0.5f), new Vector3(b.X, 0f, b.Z), b.AngleDeg));
        var c = GridCenter(bounds.Center.X, bounds.Center.Z);
        var deg = quarters * 90f;
        return olds.Select(b =>
        {
            var p = Placement.RotateY(new Vector3(b.X - c.X, 0f, b.Z - c.Y), deg);
            return b with { X = Snap(c.X + p.X), Z = Snap(c.Y + p.Z), R = Placement.Mod8(b.R + quarters * 2) };
        }).ToList();
    }

    /// <summary>돌림 중심: 둘 다 정수이거나 둘 다 .5 인 점 중 가까운 것 (그래야 정수 스터드가 정수로 감)</summary>
    static Vector2 GridCenter(float x, float z)
    {
        var whole = new Vector2(MathF.Round(x), MathF.Round(z));
        var half = new Vector2(MathF.Floor(x) + 0.5f, MathF.Floor(z) + 0.5f);
        var p = new Vector2(x, z);
        return Vector2.DistanceSquared(p, whole) <= Vector2.DistanceSquared(p, half) ? whole : half;
    }

    /// <summary>olds 를 빼고 news 를 넣을 수 있는지. 못 하면 까닭</summary>
    string? Check(IReadOnlyList<BrickInstance> olds, List<BrickInstance> news)
    {
        foreach (var b in olds) index.Remove(b); // 무리끼리는 부딪히지 않음
        try
        {
            if (news.Any(n => n.Y < 0)) return "바닥 아래로는 옮길 수 없음";
            if (news.Select(n => index.FindCollision(Footprint.Of(n))).FirstOrDefault(c => c != null) is { } blocker)
                return $"겹쳐서 옮길 수 없음 ({blocker.Part.Id})";
            if (!FreePlacement && !news.Any(n => Support.IsSupported(index, n)))
                return "받침이 없어 옮길 수 없음 (자유 모드 꺼짐)";
            return null;
        }
        finally { foreach (var b in olds) index.Add(b); }
    }

    List<BrickInstance>? Replace(List<BrickInstance> olds, List<BrickInstance> news, out string? reason)
    {
        reason = Check(olds, news);
        if (reason != null) return null;
        Do(olds.Select((b, k) => new Change(IndexOf(b), b, news[k])).ToArray());
        return news;
    }
}
