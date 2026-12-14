using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.Rules;

namespace LEGOBuilder.Core.Editing;

/// <summary>
/// 편집 중인 모델: 블록 목록과 점유 격자를 함께 고침 (놓기 · 지우기 · 색 바꾸기).
/// 바뀔 때마다 Version 이 오르고 Changed 가 불림 → 화면은 다시 그림.
/// Undo/Redo 는 M4 (이 메서드들을 명령으로 감쌀 예정).
/// </summary>
public sealed class ModelEditor
{
    BrickIndex index = new();

    public BrickModel Model { get; private set; }
    public Spec Spec { get; }
    public int Version { get; private set; }
    public BrickIndex Index => index;
    public event Action? Changed;

    public ModelEditor(BrickModel model, Spec spec)
    {
        Spec = spec;
        Model = model;
        Load(model);
    }

    /// <summary>다른 모델로 바꿔 끼움 (새로 만들기 · 샘플 열기)</summary>
    public void Load(BrickModel model)
    {
        Model = model;
        index = new BrickIndex(model.Bricks);
        Touch();
    }

    /// <summary>바닥판 범위 (바닥을 가리킬 때 이 안만): 칸 [−0.5, W−0.5]</summary>
    public (Vector2 Min, Vector2 Max)? Ground =>
        Model.Baseplate is { } bp ? (new Vector2(-0.5f, -0.5f), new Vector2(bp.W - 0.5f, bp.D - 0.5f)) : null;

    public bool Raycast(Vector3 origin, Vector3 dir, out RayHit hit) => index.Raycast(origin, dir, Spec, Ground, out hit);

    public PlacementCandidate Preview(PartDef part, int r, LegoColor color, RayHit hit) =>
        PlacementSolver.Solve(index, Spec, part, r, color, hit);

    /// <summary>후보를 놓음. 그 사이 모델이 바뀌어 겹치게 됐으면 놓지 않음</summary>
    public bool Place(PlacementCandidate c)
    {
        if (!c.Valid || c.Brick.Y < 0 || index.FindCollision(Footprint.Of(c.Brick)) != null) return false;
        Model.Bricks.Add(c.Brick);
        index.Add(c.Brick);
        Touch();
        return true;
    }

    public bool Remove(BrickInstance b)
    {
        var i = IndexOf(b);
        if (i < 0) return false;
        Model.Bricks.RemoveAt(i);
        index.Remove(b);
        Touch();
        return true;
    }

    /// <summary>색 바꾸기: 같은 자리에 색만 다른 블록으로 갈아 끼움 (반환 = 새 블록)</summary>
    public BrickInstance? Recolor(BrickInstance b, LegoColor color)
    {
        var i = IndexOf(b);
        if (i < 0 || b.Color == color) return null;
        var nb = b with { Color = color };
        Model.Bricks[i] = nb;
        index.Remove(b);
        index.Add(nb);
        Touch();
        return nb;
    }

    int IndexOf(BrickInstance b)
    {
        for (var i = 0; i < Model.Bricks.Count; i++)
            if (ReferenceEquals(Model.Bricks[i], b)) return i;
        return -1;
    }

    void Touch()
    {
        Version++;
        Changed?.Invoke();
    }
}
