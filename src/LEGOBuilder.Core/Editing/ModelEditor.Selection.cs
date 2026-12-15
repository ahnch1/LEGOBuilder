using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Rules;

namespace LEGOBuilder.Core.Editing;

/// <summary>여러 블록 한꺼번에 (박스 선택, M8): 지우기 · 칠하기 · 옮기기. 각각 되돌리기 한 번</summary>
public sealed partial class ModelEditor
{
    /// <summary>골라 둔 블록 중 아직 모델에 있는 것 (되돌리기 등으로 바뀐 것은 빠짐)</summary>
    public List<BrickInstance> Alive(IEnumerable<BrickInstance> bricks) => bricks.Where(index.Contains).Distinct(BrickIndex.ReferenceComparer.Instance).ToList();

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

    /// <summary>
    /// 한꺼번에 옮기기: dx · dz 스터드, dy 플레이트. 하나라도 다른 블록과 겹치거나 바닥 아래로 가면 옮기지 않음 (reason).
    /// 자유 모드가 꺼져 있으면 옮긴 무리 중 하나는 바닥이나 무리 밖 블록에 맞물려야 함. 반환 = 옮긴 블록들 (못 옮기면 null)
    /// </summary>
    public List<BrickInstance>? Move(IEnumerable<BrickInstance> bricks, float dx, int dy, float dz, out string? reason)
    {
        reason = null;
        var olds = Alive(bricks);
        if (olds.Count == 0) { reason = "고른 블록 없음"; return null; }
        var news = olds.Select(b => b with { X = PlacementSolver.Round4(b.X + dx), Y = b.Y + dy, Z = PlacementSolver.Round4(b.Z + dz) }).ToList();
        foreach (var b in olds) index.Remove(b); // 무리끼리는 부딪히지 않음
        try
        {
            if (news.Any(n => n.Y < 0)) reason = "바닥 아래로는 옮길 수 없음";
            else if (news.Select(n => index.FindCollision(Footprint.Of(n))).FirstOrDefault(c => c != null) is { } blocker)
                reason = $"겹쳐서 옮길 수 없음 ({blocker.Part.Id})";
            else if (!FreePlacement && !news.Any(n => Support.IsSupported(index, n)))
                reason = "받침이 없어 옮길 수 없음 (자유 모드 꺼짐)";
        }
        finally { foreach (var b in olds) index.Add(b); }
        if (reason != null) return null;
        Do(olds.Select((b, k) => new Change(IndexOf(b), b, news[k])).ToArray());
        return news;
    }
}
