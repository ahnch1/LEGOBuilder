namespace LEGOBuilder.Core;

/// <summary>
/// 치수 상수 (월드 단위 1.0 = 스터드 간격). LDraw 실측: LDU ÷ 20.
/// 부품 DB(parts_basic.json)의 constants 가 있으면 그 값으로 바꿀 수 있다 (<see cref="Parts.PartDb"/>).
/// </summary>
public sealed record Spec
{
    public static Spec Default { get; } = new();

    public float PlateH { get; init; } = 0.4f;      // 플레이트 1장 높이 (8 LDU)
    public float BrickH { get; init; } = 1.2f;      // 브릭 = 플레이트 3장 (24 LDU)
    public float StudR { get; init; } = 0.3f;       // 스터드 반지름 (6 LDU)
    public float StudH { get; init; } = 0.2f;       // 스터드 높이 (4 LDU)
    public float Wall { get; init; } = 0.2f;        // 벽 두께
    public float TopThickness { get; init; } = 0.2f;
    public float RenderInset { get; init; } = 0.005f; // 화면에서 블록 경계선이 보이도록 본체만 살짝 줄임

    /// <summary>바닥판 두께 (LDraw 바닥판 = 4 LDU). 바닥판 윗면이 y = 0</summary>
    public float BaseplateH { get; init; } = 0.2f;

    /// <summary>회전 r 한 칸의 각도 (r × 45°)</summary>
    public const float RotationStep = 45f;
}
