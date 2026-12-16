using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using LEGOBuilder.Core.Rules;

namespace LEGOBuilder.Core.Editing;

/// <summary>
/// 편집 중인 모델: 블록 목록과 점유 격자를 함께 고침 (놓기 · 지우기 · 색 바꾸기).
/// 바뀔 때마다 Version 이 오르고 Changed 가 불림 → 화면은 다시 그림.
/// 모든 변경은 "자리 i 의 블록 Old → New" 기록으로 남아 Undo/Redo 됨 (M4, 최근 <see cref="HistoryLimit"/> 개까지, 넘으면 가장 오래된 것부터 버림).
/// 여러 블록을 한 번에 바꾸는 동작 (박스 선택, M8) 은 기록 묶음 하나 = 되돌리기 한 번.
/// 자유 모드 (<see cref="FreePlacement"/>, 기본 켬): 끄면 받침 없는 (공중에 뜬) 블록은 놓을 수 없음.
/// 레이어 슬라이더 (M4): LayerLimit 이상 높이(플레이트 단위)에서 시작하는 블록은 숨김 (그리기 · 가리키기에서 빠짐, 충돌은 그대로).
/// </summary>
public sealed partial class ModelEditor
{
    /// <summary>되돌리기 기록 수 (최근 10번의 변경)</summary>
    public const int HistoryLimit = 10;

    /// <summary>되돌리기 기록 하나: Index 자리의 Old 를 New 로 (놓기 = Old 없음, 지우기 = New 없음)</summary>
    readonly record struct Change(int Index, BrickInstance? Old, BrickInstance? New);

    BrickIndex index = new();
    readonly List<Change[]> undo = new(), redo = new();
    int savedVersion;
    int? layerLimit;
    string? mergeKey; // 바로 앞 기록에 합칠 수 있는 관절 끌기

    public BrickModel Model { get; private set; }
    public Spec Spec { get; }
    public int Version { get; private set; }
    public BrickIndex Index => index;
    public event Action? Changed;

    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;

    /// <summary>되돌릴 수 있는 횟수 · 다시 할 수 있는 횟수 (화면 표시용, 각각 최대 <see cref="HistoryLimit"/>)</summary>
    public int UndoCount => undo.Count;
    public int RedoCount => redo.Count;

    /// <summary>마지막 저장(또는 열기) 뒤로 바뀌었는지</summary>
    public bool IsDirty => Version != savedVersion;

    public ModelEditor(BrickModel model, Spec spec)
    {
        Spec = spec;
        Model = model;
        Load(model);
    }

    /// <summary>다른 모델로 바꿔 끼움 (새로 만들기 · 열기). 되돌리기 기록 · 레이어 제한은 지움</summary>
    public void Load(BrickModel model)
    {
        Model = model;
        index = new BrickIndex(model.Bricks);
        undo.Clear();
        redo.Clear();
        layerLimit = null;
        Touch();
        savedVersion = Version;
    }

    public void MarkSaved() => savedVersion = Version;

    /// <summary>보이는 높이 상한 (플레이트 단위, 이 높이 이상에서 시작하는 블록은 숨김). null = 전부</summary>
    public int? LayerLimit
    {
        get => layerLimit;
        set
        {
            var v = value is { } l ? Math.Max(0, l) : (int?)null;
            if (v == layerLimit) return;
            layerLimit = v;
            Changed?.Invoke(); // 모델은 그대로라 Version 은 그대로
        }
    }

    /// <summary>모델에서 가장 높은 블록 꼭대기 (플레이트 단위, 레이어 슬라이더 범위)</summary>
    public int TopLayer => Model.Bricks.Count == 0 ? 0 : Model.Bricks.Max(b => b.Y + Math.Max(1, b.Part.HPlates));

    public bool IsVisible(BrickInstance b) => layerLimit is not { } l || b.Y < l;

    /// <summary>바닥판 범위 (바닥을 가리킬 때 이 안만): 칸 [−0.5, W−0.5]</summary>
    public (Vector2 Min, Vector2 Max)? Ground =>
        Model.Baseplate is { } bp ? (new Vector2(-0.5f, -0.5f), new Vector2(bp.W - 0.5f, bp.D - 0.5f)) : null;

    public bool Raycast(Vector3 origin, Vector3 dir, out RayHit hit) =>
        index.Raycast(origin, dir, Spec, Ground, out hit, layerLimit == null ? null : IsVisible);

    /// <summary>자유 모드: 공중에 뜬 블록도 놓을 수 있음 (끄면 바닥 · 아래 블록 · 위 블록에 맞물려야 함)</summary>
    public bool FreePlacement { get; set; } = true;

    public PlacementCandidate Preview(PartDef part, int r, LegoColor color, RayHit hit) => CheckSupport(PlacementSolver.Solve(index, Spec, part, r, color, hit));

    /// <summary>자유 모드가 꺼져 있으면 받침 없는 후보를 Floating 으로 (놓을 수 없음)</summary>
    public PlacementCandidate CheckSupport(PlacementCandidate c) =>
        FreePlacement || !c.Valid || Support.IsSupported(index, c.Brick) ? c : c with { Valid = false, Floating = true };

    /// <summary>후보를 놓음. 그 사이 모델이 바뀌어 겹치게 됐으면 (또는 받침이 없어졌으면) 놓지 않음</summary>
    public bool Place(PlacementCandidate c)
    {
        if (!c.Valid || c.Brick.Y < 0 || index.FindCollision(Footprint.Of(c.Brick)) != null) return false;
        if (!FreePlacement && !Support.IsSupported(index, c.Brick)) return false;
        Do(new Change(Model.Bricks.Count, null, c.Brick));
        return true;
    }

    public bool Remove(BrickInstance b)
    {
        var i = IndexOf(b);
        if (i < 0) return false;
        Do(new Change(i, b, null));
        return true;
    }

    /// <summary>색 바꾸기: 같은 자리에 색만 다른 블록으로 갈아 끼움 (반환 = 새 블록)</summary>
    public BrickInstance? Recolor(BrickInstance b, LegoColor color)
    {
        var i = IndexOf(b);
        if (i < 0 || (b.Color == color && b.Slots == null)) return null;
        var nb = b with { Color = color, Slots = null };
        Do(new Change(i, b, nb));
        return nb;
    }

    /// <summary>
    /// 관절 각도 바꾸기 (M7, 범위로 자름). merge = 슬라이더 끄는 중: 같은 블록 · 같은 관절의 바로 앞 기록에 합침 (되돌리기 한 번 = 끌기 한 번).
    /// 충돌은 막지 않음 (감상용, 계획서 ⑤). 반환 = 새 블록 (그대로면 null)
    /// </summary>
    public BrickInstance? SetJoint(BrickInstance b, string jointId, float angle, bool merge = false)
    {
        var i = IndexOf(b);
        var joint = b.Part.Joints.FirstOrDefault(j => j.Id == jointId);
        if (i < 0 || joint == null || joint.IsFixed) return null;
        angle = joint.Clamp(angle);
        if (Math.Abs(b.JointAngle(joint) - angle) < 1e-4f) return null;
        var joints = b.Joints != null ? new Dictionary<string, float>(b.Joints) : new Dictionary<string, float>();
        joints[jointId] = angle;
        var nb = b with { Joints = joints };
        var key = $"j:{jointId}";
        if (merge && mergeKey == key && undo.Count > 0 && undo[undo.Count - 1] is { Length: 1 } group && ReferenceEquals(group[0].New, b))
        {
            Apply(i, b, nb);
            undo[undo.Count - 1] = new[] { group[0] with { New = nb } };
            redo.Clear();
            Touch();
        }
        else Do(new Change(i, b, nb));
        mergeKey = key;
        return nb;
    }

    /// <summary>색 슬롯 하나만 칠하기 (M7: 바퀴 = 본체 · 타이어 · 휠). 슬롯이 없는 부품이면 null</summary>
    public BrickInstance? RecolorSlot(BrickInstance b, string slot, LegoColor color)
    {
        var i = IndexOf(b);
        if (i < 0 || !b.Part.ColorSlots.Contains(slot) || b.SlotColor(slot) == color) return null;
        var slots = b.Part.ColorSlots.ToDictionary(s => s, b.SlotColor);
        slots[slot] = color;
        var main = b.Part.ColorSlots[0];
        var nb = b with { Color = slots[main], Slots = slots.Values.All(c => c == slots[main]) ? null : slots };
        Do(new Change(i, b, nb));
        return nb;
    }

    public bool Undo()
    {
        if (undo.Count == 0) return false;
        var g = undo[undo.Count - 1];
        undo.RemoveAt(undo.Count - 1);
        mergeKey = null;
        for (var k = g.Length - 1; k >= 0; k--) Apply(g[k].Index, g[k].New, g[k].Old);
        redo.Add(g);
        Touch();
        return true;
    }

    public bool Redo()
    {
        if (redo.Count == 0) return false;
        var g = redo[redo.Count - 1];
        redo.RemoveAt(redo.Count - 1);
        foreach (var c in g) Apply(c.Index, c.Old, c.New);
        undo.Add(g);
        Touch();
        return true;
    }

    void Do(Change c) => Do(new[] { c });

    /// <summary>기록 묶음: 차례로 적용 (각 Index 는 앞 변경이 적용된 뒤의 자리), 되돌릴 때는 거꾸로</summary>
    void Do(Change[] g)
    {
        if (g.Length == 0) return;
        mergeKey = null;
        foreach (var c in g) Apply(c.Index, c.Old, c.New);
        undo.Add(g);
        if (undo.Count > HistoryLimit) undo.RemoveAt(0);
        redo.Clear();
        Touch();
    }

    /// <summary>자리 i 에서 remove 를 빼고 add 를 넣음 (블록 목록 순서 그대로 되돌아가게)</summary>
    void Apply(int i, BrickInstance? remove, BrickInstance? add)
    {
        if (remove != null)
        {
            Model.Bricks.RemoveAt(i);
            index.Remove(remove);
        }
        if (add != null)
        {
            Model.Bricks.Insert(i, add);
            index.Add(add);
        }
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
