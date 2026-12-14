using LEGOBuilder.Core.Colors;
using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Model;

/// <summary>
/// 성능 확인용 모델: 바닥판 위에 블록 count 개를 겹치지 않게 층층이 쌓음 (부품 · 색 · 회전을 섞어 인스턴싱 묶음이 여러 개 생기게).
/// 계획서 목표: PC 5,000 블록 60fps, 모바일 2,000 블록 30fps.
/// </summary>
public static class StressModel
{
    static readonly string[] PartIds = { "brick_2x4", "brick_2x2", "plate_2x4", "brick_1x2", "plate_2x2", "tile_2x2" };
    static readonly string[] ColorNames = { "red", "blue", "yellow", "white", "green", "orange", "light_bluish_grey", "black" };

    /// <summary>한 층은 size×size 스터드 바닥에 4×4 칸마다 블록 하나 (2×4 도 들어가게)</summary>
    public static BrickModel Create(PartDb db, int count, int size = 64)
    {
        var model = new BrickModel { Name = $"Stress {count}", Baseplate = new Baseplate(size, size, Palette.Fallback) };
        var cells = size / 4;
        var y = 0;
        for (var n = 0; n < count; y += 3)
        {
            for (var cx = 0; cx < cells && n < count; cx++)
                for (var cz = 0; cz < cells && n < count; cz++, n++)
                {
                    if (!db.TryGet(PartIds[n % PartIds.Length], out var part)) continue;
                    Palette.TryResolve(ColorNames[(n / PartIds.Length) % ColorNames.Length], out var color);
                    var rotate = (n / 7) % 2 == 0 ? 0 : 6; // 0° 또는 270°: 4×4 칸 안에 들어감
                    // 270° 는 로컬 (i, j) → (−j, i) 라 x 쪽으로 뒤로 뻗음 → 피벗을 칸 오른쪽 끝에
                    var (x, z) = (cx * 4 + (rotate == 6 ? 3 : 1), cz * 4);
                    model.Bricks.Add(new BrickInstance(part, x, y, z, rotate, color));
                }
        }
        return model;
    }
}
