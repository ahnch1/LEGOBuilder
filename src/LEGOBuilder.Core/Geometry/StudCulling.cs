using System.Numerics;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Rules;

namespace LEGOBuilder.Core.Geometry;

/// <summary>
/// 가려진 면 제거 (계획서 4.2 · M8): 바로 위에 불투명한 기본 블록이 덮은 스터드는 보이지 않으므로 그리지 않음.
/// 기본 부품(브릭 · 플레이트 · 타일)의 스터드만 따짐. 반투명 블록 · 특수 부품(아래가 비거나 비스듬함) 은 덮개로 치지 않음.
/// 결과 = 블록마다 part.Studs 순서의 "가려짐" 표시 (가려진 스터드가 하나도 없는 블록은 빠짐).
/// </summary>
public static class StudCulling
{
    /// <summary>스터드 가운데가 덮개 가장자리에서 이만큼은 안쪽이어야 가려진 것으로 봄 (반지름보다 조금 크게)</summary>
    const float Margin = 0.3f;

    /// <param name="visible">보이는 블록 (레이어 슬라이더로 숨긴 블록은 덮개도 아니고 그리지도 않음)</param>
    public static Dictionary<BrickInstance, bool[]> Covered(IEnumerable<BrickInstance> bricks, Func<BrickInstance, bool>? visible = null)
    {
        var shown = bricks.Where(b => visible == null || visible(b)).ToList();
        var covers = new BrickIndex(shown.Where(IsCover));
        var result = new Dictionary<BrickInstance, bool[]>(BrickIndex.ReferenceComparer.Instance);
        if (covers.Count == 0) return result;
        foreach (var b in shown)
        {
            if (!b.Part.IsBasic || b.Part.Studs.Count == 0) continue;
            var top = b.Y + Math.Max(1, b.Part.HPlates);
            var f = Footprint.Of(b);
            var above = covers.Overlapping2D(f).Where(c => c.Y == top).Select(Footprint.Of).ToList();
            if (above.Count == 0) continue;
            var mask = new bool[b.Part.Studs.Count];
            var any = false;
            var pivot = new Vector3(b.X, 0f, b.Z);
            for (var s = 0; s < mask.Length; s++)
            {
                var (i, j) = b.Part.Studs[s];
                var w = Placement.LocalToWorld(new Vector3(i, 0f, j), pivot, b.AngleDeg);
                var p = new Vector2(w.X, w.Z);
                if (above.Any(c => c.Contains(p, Margin))) mask[s] = any = true;
            }
            if (any) result[b] = mask;
        }
        return result;
    }

    static bool IsCover(BrickInstance b) => b.Part.IsBasic && !b.Color.IsTransparent;
}
