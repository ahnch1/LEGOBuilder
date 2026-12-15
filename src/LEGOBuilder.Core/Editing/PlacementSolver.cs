using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.Rules;

namespace LEGOBuilder.Core.Editing;

/// <summary>놓으려는 블록 (고스트). Valid 가 아니면 Blocker 와 부딪히거나 바닥 아래, 또는 Floating (자유 모드를 끄고 받침 없음)</summary>
public sealed record PlacementCandidate(BrickInstance Brick, bool Valid, BrickInstance? Blocker, bool Floating = false);

/// <summary>
/// 레이캐스트 결과 → 놓을 자리 (계획서 4.1 격자 스냅).
///   높이: 윗면을 가리키면 그 블록 위, 아랫면이면 그 아래, 옆면이면 같은 높이 옆, 바닥이면 y = 0
///   피벗: 블록 가운데가 커서 쪽에 오도록 정수 격자에 맞춤. 45도로 놓인 블록의 윗면이면 그 블록의 스터드에 맞춤
/// 기본은 자유 배치 (공중에 떠도 됨), 겹치기만 막음.
/// </summary>
public static class PlacementSolver
{
    /// <summary>닿은 면에서 이만큼 밖으로 나간 점을 기준으로 칸을 고름</summary>
    const float StepOut = 0.05f;

    public static PlacementCandidate Solve(BrickIndex index, Spec spec, PartDef part, int r, LegoColor color, RayHit hit)
    {
        r = Placement.Mod8(r);
        var deg = Placement.AngleDeg(r);
        var target = hit.Point + hit.Normal * StepOut;
        var center = Placement.RotateY(new Vector3((part.W - 1) * 0.5f, 0f, (part.D - 1) * 0.5f), deg);
        var desired = new Vector2(target.X - center.X, target.Z - center.Z);

        var hb = hit.Brick;
        var onTop = hit.Normal.Y > 0.5f;
        var onBottom = hit.Normal.Y < -0.5f;

        Vector2 pivot;
        if (hb != null && onTop && hb.R % 2 == 1 && hb.Part.AllStuds.Any())
            pivot = NearestStud(hb, desired);
        else
            pivot = new Vector2(MathF.Round(desired.X), MathF.Round(desired.Y));

        var y = hb == null ? 0
            : onTop ? hb.Y + hb.Part.HPlates
            : onBottom ? hb.Y - part.HPlates
            : hb.Y;

        var brick = new BrickInstance(part, Round4(pivot.X), y, Round4(pivot.Y), r, color);
        if (y < 0) return new PlacementCandidate(brick, false, hb);
        var blocker = index.FindCollision(Footprint.Of(brick));
        return new PlacementCandidate(brick, blocker == null, blocker);
    }

    /// <summary>블록 b 의 스터드 중 p 에 가장 가까운 것 (월드 xz)</summary>
    public static Vector2 NearestStud(BrickInstance b, Vector2 p)
    {
        var best = new Vector2(b.X, b.Z);
        var bestD = float.PositiveInfinity;
        var pivot = new Vector3(b.X, 0f, b.Z);
        foreach (var (i, j) in b.Part.AllStuds)
        {
            var w = Placement.LocalToWorld(new Vector3(i, 0f, j), pivot, b.AngleDeg);
            var s = new Vector2(w.X, w.Z);
            var d = Vector2.DistanceSquared(s, p);
            if (d < bestD) (best, bestD) = (s, d);
        }
        return best;
    }

    /// <summary>소수 4자리 (계획서 3-2: 45도 계열 좌표)</summary>
    public static float Round4(float v) => MathF.Round(v * 10000f) / 10000f;
}
