using System.Numerics;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;

namespace LEGOBuilder.Core.Rules;

/// <summary>
/// 블록이 바닥(xz)에서 차지하는 회전된 사각형(OBB) + 높이 구간(플레이트 단위, [Y, Y+H)).
/// 90도 계열이든 45도 계열이든 같은 식으로 판정한다 (계획서 3-2: SAT, 경계 접촉은 ε 로 허용).
/// </summary>
public readonly record struct Footprint(Vector2 Center, Vector2 Half, Vector2 AxisU, Vector2 AxisV, int Y, int H)
{
    /// <summary>경계 접촉 허용치: 이만큼 겹치는 것까지는 "닿음"으로 봄</summary>
    public const float Epsilon = 0.001f;

    public static Footprint Of(BrickInstance b) => Of(b.Part, b.X, b.Y, b.Z, b.R);

    public static Footprint Of(PartDef part, float x, int y, float z, int r)
    {
        var deg = Placement.AngleDeg(r);
        var localCenter = new Vector3((part.W - 1) * 0.5f, 0f, (part.D - 1) * 0.5f);
        var c = new Vector3(x, 0f, z) + Placement.RotateY(localCenter, deg);
        var u = Placement.RotateY(Vector3.UnitX, deg);
        var v = Placement.RotateY(Vector3.UnitZ, deg);
        return new Footprint(new Vector2(c.X, c.Z), new Vector2(part.W * 0.5f, part.D * 0.5f),
            new Vector2(u.X, u.Z), new Vector2(v.X, v.Z), y, Math.Max(1, part.HPlates));
    }

    public int Top => Y + H;

    /// <summary>바닥에서 본 축 정렬 경계 (min, max)</summary>
    public (Vector2 Min, Vector2 Max) Aabb()
    {
        var ext = new Vector2(
            Half.X * MathF.Abs(AxisU.X) + Half.Y * MathF.Abs(AxisV.X),
            Half.X * MathF.Abs(AxisU.Y) + Half.Y * MathF.Abs(AxisV.Y));
        return (Center - ext, Center + ext);
    }

    /// <summary>바닥 점 p 가 사각형 안 (margin 만큼 안쪽까지만)</summary>
    public bool Contains(Vector2 p, float margin = 0f)
    {
        var d = p - Center;
        return MathF.Abs(Vector2.Dot(d, AxisU)) <= Half.X - margin && MathF.Abs(Vector2.Dot(d, AxisV)) <= Half.Y - margin;
    }

    /// <summary>바닥 사각형끼리 겹침 (높이 무시)</summary>
    public bool Overlaps2D(in Footprint o) =>
        !Separated(AxisU, o) && !Separated(AxisV, o) && !Separated(o.AxisU, o) && !Separated(o.AxisV, o);

    /// <summary>부피가 겹침 = 높이 구간도 겹치고 바닥도 겹침 (충돌)</summary>
    public bool Overlaps(in Footprint o) => Y < o.Top && o.Y < Top && Overlaps2D(o);

    bool Separated(Vector2 axis, in Footprint o)
    {
        var dist = MathF.Abs(Vector2.Dot(o.Center - Center, axis));
        return dist >= Radius(axis) + o.Radius(axis) - Epsilon;
    }

    float Radius(Vector2 axis) =>
        Half.X * MathF.Abs(Vector2.Dot(AxisU, axis)) + Half.Y * MathF.Abs(Vector2.Dot(AxisV, axis));
}
