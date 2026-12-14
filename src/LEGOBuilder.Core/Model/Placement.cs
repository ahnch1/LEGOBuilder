using System.Numerics;

namespace LEGOBuilder.Core.Model;

/// <summary>
/// 격자 좌표 → 월드 좌표. 회전은 y 축, Unity 의 Quaternion.Euler(0, θ, 0) 과 같은 방향:
///   x' = x·cosθ + z·sinθ,  z' = −x·sinθ + z·cosθ  (위에서 보면 시계 방향)
/// </summary>
public static class Placement
{
    /// <summary>피벗(기준 스터드 중심)의 월드 위치: (x, y × 플레이트 높이, z)</summary>
    public static Vector3 PivotWorld(float x, int y, float z, Spec spec) => new(x, y * spec.PlateH, z);

    /// <summary>회전 r (0~7) → 각도 (도)</summary>
    public static float AngleDeg(int r) => Mod8(r) * Spec.RotationStep;

    public static int Mod8(int r) => ((r % 8) + 8) % 8;

    /// <summary>y 축 회전 (Unity 와 같은 방향)</summary>
    public static Vector3 RotateY(Vector3 v, float deg)
    {
        var a = deg * (MathF.PI / 180f);
        var (s, c) = (MathF.Sin(a), MathF.Cos(a));
        return new Vector3(v.X * c + v.Z * s, v.Y, -v.X * s + v.Z * c);
    }

    /// <summary>로컬 점 → 월드 점</summary>
    public static Vector3 LocalToWorld(Vector3 local, Vector3 pivot, float deg) => pivot + RotateY(local, deg);

    /// <summary>로컬 상자(회전 전)를 회전 · 이동한 뒤의 축 정렬 경계 상자</summary>
    public static Bounds3 WorldBounds(Vector3 localMin, Vector3 localMax, Vector3 pivot, float deg)
    {
        var b = Bounds3.Empty;
        for (var i = 0; i < 8; i++)
        {
            var p = new Vector3((i & 1) == 0 ? localMin.X : localMax.X,
                                (i & 2) == 0 ? localMin.Y : localMax.Y,
                                (i & 4) == 0 ? localMin.Z : localMax.Z);
            b = b.Encapsulate(LocalToWorld(p, pivot, deg));
        }
        return b;
    }
}
