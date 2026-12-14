namespace LEGOBuilder.Core.Parts;

/// <summary>
/// 부품 하나 (parts_*.json 의 parts 항목).
/// 로컬 좌표: 원점 = 기준 스터드 (0,0) 중심, 본체 x∈[−0.5, W−0.5], z∈[−0.5, D−0.5], y∈[0, Height]
/// </summary>
public sealed record PartDef
{
    public string Id { get; init; } = "";
    public string Type { get; init; } = "";       // brick · plate · tile · special
    public string Name { get; init; } = "";
    public int W { get; init; }                     // x 방향 칸 수 (회전 전)
    public int D { get; init; }                     // z 방향 칸 수 (회전 전)
    public int HPlates { get; init; }               // 높이 (플레이트 단위)
    public float Height { get; init; }              // 높이 (월드 단위)
    public IReadOnlyList<(int I, int J)> Studs { get; init; } = Array.Empty<(int, int)>();
    public string? LDraw { get; init; }

    /// <summary>스터드 꼭대기까지 포함한 높이</summary>
    public float TopWithStuds(Spec spec) => Studs.Count > 0 ? Height + spec.StudH : Height;
}
