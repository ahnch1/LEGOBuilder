using System.Numerics;
using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Model;

/// <summary>바닥판: W×D 스터드, 윗면이 y = 0</summary>
public sealed record Baseplate(int W, int D, LegoColor Color);

/// <summary>
/// 배치된 블록 하나 (모델 파일의 bricks 항목을 읽은 결과).
/// 저장값: 부품 · 피벗 격자 좌표(x, y, z) · 회전 r · 색. 월드 위치 · 경계는 계산값.
/// </summary>
public sealed record BrickInstance(PartDef Part, float X, int Y, float Z, int R, LegoColor Color)
{
    /// <summary>DB 에 없던 부품 (같은 크기 회색 자리표시)</summary>
    public bool IsPlaceholder { get; init; }

    /// <summary>슬롯별 색 (계획서 6-3 ⑥, 바퀴 = body · tire · hub). null = 모든 슬롯이 Color</summary>
    public IReadOnlyDictionary<string, LegoColor>? Slots { get; init; }

    /// <summary>관절 각도 (도, 관절 id → 각도). null = 기본 자세 (M7)</summary>
    public IReadOnlyDictionary<string, float>? Joints { get; init; }

    /// <summary>슬롯 색: 블록의 슬롯 색 → 부품의 슬롯 기본 색 (피규어) → 블록 색</summary>
    public LegoColor SlotColor(string slot) =>
        Slots != null && Slots.TryGetValue(slot, out var c) ? c
        : Part.SlotDefaults != null && Part.SlotDefaults.TryGetValue(slot, out var d) ? d
        : Color;

    public float JointAngle(JointDef j) => j.Clamp(Joints != null && Joints.TryGetValue(j.Id, out var a) ? a : j.Default);

    public Vector3 Pivot(Spec spec) => Placement.PivotWorld(X, Y, Z, spec);
    public float AngleDeg => Placement.AngleDeg(R);

    /// <summary>스터드 꼭대기까지 포함한 월드 경계</summary>
    public Bounds3 WorldBounds(Spec spec) => Placement.WorldBounds(
        new Vector3(-0.5f, 0f, -0.5f),
        new Vector3(Part.W - 0.5f, Part.TopWithStuds(spec), Part.D - 0.5f),
        Pivot(spec), AngleDeg);
}

/// <summary>읽어 들인 모델 (바닥판 + 블록 목록 + 읽으며 생긴 경고)</summary>
public sealed class BrickModel
{
    public string Name { get; set; } = "";
    public Baseplate? Baseplate { get; init; }
    public List<BrickInstance> Bricks { get; } = new();
    public List<string> Warnings { get; } = new();

    /// <summary>블록 전체의 경계 (블록이 없으면 바닥판, 둘 다 없으면 비어 있음)</summary>
    public Bounds3 Bounds(Spec spec)
    {
        var b = Bounds3.Empty;
        foreach (var brick in Bricks) b = b.Encapsulate(brick.WorldBounds(spec));
        if (b.IsEmpty && Baseplate is { } bp)
            b = new Bounds3(new Vector3(-0.5f, -spec.BaseplateH, -0.5f), new Vector3(bp.W - 0.5f, spec.StudH, bp.D - 0.5f));
        return b;
    }
}
